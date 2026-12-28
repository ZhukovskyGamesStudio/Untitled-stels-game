using Stealth.Configs;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Ceiling lights of a room: two glowing panels and one point light between them with soft shadows (walls and slabs
    /// keep the light inside the room). Where the style asks (<see cref="LightSource.CeilingGlow"/>) the lamp looks soft:
    /// a hot middle on each diffuser fading to its edges (<see cref="Cores"/>) and a pool of light on the ceiling round
    /// the fixture (<see cref="Halo"/>) — glow drawn over the picture, no light cast. In a dark room it is off
    /// (the panel too); a broken one flickers; during an alarm every lamp pulses red, even in dark rooms. Purely visual,
    /// runs on every peer; robots read the result through its <see cref="LightSource"/>.
    /// </summary>
    public class RoomLight : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        [Tooltip("The light of the room (a child under the ceiling).")]
        [SerializeField] internal Light Lamp;
        [SerializeField] internal bool Flicker;
        [SerializeField] internal float Seed;
        [Tooltip("The glowing diffusers of the panels: their emission follows the light.")]
        [SerializeField] internal Renderer[] Panels;
        [Tooltip("A louvred fixture's blades: lit by its tubes, they glow with a share of the diffusers' light.")]
        [SerializeField] internal Renderer[] Louvres;
        [Tooltip("The hot middle of each diffuser (additive, soft): shown where the style has soft ceiling lamps.")]
        [SerializeField] internal Renderer[] Cores;
        [Tooltip("The pool of light on the ceiling round the fixture (additive, soft).")]
        [SerializeField] internal Renderer Halo;
        [Tooltip("The lamp's cookies: none of its light goes up (a recessed panel), and — where the style has soft lamps — a share of it does: the lamp lights its own ceiling and the tops of its walls, with shadows, so nothing of it reaches the next room.")]
        [SerializeField] internal Texture Cookie, SoftCookie;
        [Tooltip("The soft cookie with the light gathered under the lamp (the style's LampPool): less of it goes sideways.")]
        [SerializeField] internal Texture PoolCookie;
        [Tooltip("The speck that keeps the lamp's own shadow map (ShadowCache): put away with a panel that is never drawn as a light.")]
        [SerializeField] internal GameObject ShadowAnchor;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color AlarmColor = new(1f, 0.15f, 0.1f);


        Light m_Light;
        LightSource m_Source;
        Color m_BaseColor, m_LitColor;
        float m_BaseIntensity, m_LitIntensity;
        int m_Room = -1;
        int m_Floor = -1;

        /// <summary>The floor it lights: its room's (a tall room's lamps hang a floor up), else the one at its height.</summary>
        int Floor
        {
            get
            {
                if (m_Floor >= 0) return m_Floor;
                var plan = ActiveLevel.Layout?.Plan;
                m_Floor = plan != null && m_Room >= 0 && m_Room < plan.Rooms.Count ? plan.Rooms[m_Room].Floor : LevelLayout.FloorOf(transform.position.y);
                return m_Floor;
            }
        }
        /// <summary>The room it lights (its id in the plan; −1: none).</summary>
        public int Room => m_Room;
        bool m_Dark;

        /// <summary>Every ceiling lamp that stands in the world (RoomGIField finds the burning rooms by them).</summary>
        public static readonly System.Collections.Generic.List<RoomLight> All = new();
        /// <summary>
        /// Lamps of a room with the same value burn alike in every state — as the house starts, switched, under the alarm:
        /// the room's bounce is solved once for them together (<see cref="RoomGIField"/>).
        /// </summary>
        public int Alike => System.HashCode.Combine(m_BaseColor, m_BaseIntensity, m_LitColor, m_LitIntensity, m_Dark, m_Room);

        bool m_Panel, m_Carried;
        float m_AlarmShare = 1f;

        /// <summary>A small panel of a ceiling grid (<see cref="CeilingGrid"/>), not the big lamp.</summary>
        public bool IsPanel => m_Panel;
        /// <summary>
        /// A panel never drawn as a light: its Light stays off, robots count it through its <see cref="LightSource"/>, and
        /// the picture gets its light from the room's solved light (RoomGIField: straight onto the probes, behind the
        /// room's walls and furniture, without a shadow map).
        /// </summary>
        public bool Carried => m_Carried;
        /// <summary>
        /// The room's solved light carries the panel now: one that always is, or one with shadows of its own that the light
        /// budget has put out for the moment (it would be dark otherwise — or light the next room through the wall). With
        /// the one light path (<see cref="LampBake"/>) any ceiling lamp whose Light is not drawn, the big lamp too:
        /// what reads the room's light and not the fixtures' list (skin, hair, smoke) has every fixture's light from there.
        /// </summary>
        public bool CarriedNow => m_Carried || ((m_Panel || LampBake.Wanted) && m_Light != null && m_Light.enabled && m_Light.cullingMask == 0);

        /// <summary>
        /// Makes the lamp a ceiling grid's panel (before <see cref="Init(Color, float, bool, float, int, bool, Color, float)"/>):
        /// <paramref name="carried"/> — never drawn as a light; its reach; <paramref name="share"/> — its light against the
        /// big lamp's (what of the alarm's light it gives).
        /// </summary>
        public void Panel(bool carried, float range, float share, float radiusShare = CeilingGrid.PanelShare, bool dead = false, float area = 0f)
        {
            StateVersion++; // (what CarriedNow says of it)
            m_Panel = true;
            m_Carried = carried;
            m_AlarmShare = share;
            m_RadiusShare = radiusShare;
            m_Dead = dead;
            FaceArea = area > 0f ? area : CeilingGrid.AreaOf(CeilingFixture.Panel);
            var light = Lamp != null ? Lamp : GetComponentInChildren<Light>();
            if (light != null)
            {
                light.range = range;
                if (carried)
                {
                    light.shadows = LightShadows.None; // (the light budget takes up lights with shadows only)
                    light.enabled = false;
                }
                if (light.TryGetComponent<LightSource>(out var source))
                {
                    source.Undrawn = carried;
                    source.Stay(); // (hung where it stays: LevelBuilder places it before this)
                }
            }
            if (carried && ShadowAnchor != null) ShadowAnchor.SetActive(false);
            // (a dead panel: no light for the picture, the budget or the robots — only its unlit diffuser hangs there)
            if (dead && light != null) light.gameObject.SetActive(false);
        }

        float m_RadiusShare = 1f;
        bool m_Dead;
        /// <summary>A dead panel of an abandoned house: it never lights, whatever its room's switch and the alarm.</summary>
        public bool Dead => m_Dead;

        /// <summary>What the lamp gives now, steady (linear colour × intensity; no flicker, no alarm pulse): black when off.</summary>
        public Color Output
        {
            get => m_Output;
            private set
            {
                if (value.Equals(m_Output)) return; // (exact: Color's == forgives a difference under 1e-5)
                m_Output = value;
                StateVersion++;
            }
        }
        Color m_Output;

        /// <summary>
        /// Counts the changes of what the house's lamps show their readers: a lamp's <see cref="Output"/>, one coming or going,
        /// its Light put on or out, its <see cref="CarriedNow"/> (a light budget's culling mask). Who walks every lamp a few
        /// times a second walks them again only when it moved (RoomGIField, ContactShadows, RoomProbeField).
        /// </summary>
        public static int StateVersion; // survives Play: a change counter, only compared for change

        /// <summary>
        /// What the lamp shows now (linear colour × intensity), flicker and alarm pulse in it: what its Light is drawn with
        /// before the look's scale. Black when off.
        /// </summary>
        public Color Shown => m_Shown;
        Color m_Shown;
        /// <summary>Counts the changes of any lamp's <see cref="Shown"/> (LampFixtures writes its list anew when it moved).</summary>
        public static int ShownVersion; // survives Play: a change counter, only compared for change

        void OnEnable()
        {
            StateVersion++;
            All.Add(this);
            FollowSwitch();
            Refresh(); // (whatever was done to its Light meanwhile — a scenario's hand: it applies its state again)
        }

        void OnDisable()
        {
            StateVersion++;
            All.Remove(this);
            m_Watch?.Stop();
            if (m_Live) s_Live.Remove(this);
            if (m_Due) s_Due.Remove(this);
            m_Live = m_Due = false;
        }

        KeyWatch m_Watch;

        /// <summary>The lamp hears of its own room's switch, and of no other.</summary>
        void FollowSwitch()
        {
            if (m_Room >= 0) (m_Watch ??= new KeyWatch(this, Due)).Set(OpenKeys.Lights(m_Room));
            else m_Watch?.Stop();
        }

        float m_LastFace = -1f, m_LastSoft = -1f;
        Color m_LastColor;

        public void Init(Color color, float intensity, bool flicker, float seed) => Init(color, intensity, flicker, seed, -1, false, color, intensity);

        /// <summary>
        /// A lamp of room <paramref name="room"/>: <paramref name="color"/>/<paramref name="intensity"/> as the house starts
        /// (<paramref name="dark"/>: off or dim), the lit look when a switch turns a dark room on, nothing when it turns a lit one off.
        /// </summary>
        public void Init(Color color, float intensity, bool flicker, float seed, int room, bool dark, Color litColor, float litIntensity)
        {
            m_Light = Lamp != null ? Lamp : GetComponentInChildren<Light>();
            StateVersion++; // (its Light and culling mask: what CarriedNow reads)
            // the fixture is a lit rectangle 1.2 m across, not a point: its shadows widen with the distance from what casts
            // them (the pipeline's size-aware shadows; a table's edge 0.75 m over the floor: a penumbra of a hand's width)
            if (m_Light != null) m_Light.shapeRadius = PanelRadius * (m_Panel ? m_RadiusShare : 1f);
            Shape();
            // the static shadows come from the cache (ShadowCache): the lamp draws only what moves into its own
            if (m_Light != null && ShadowCache.Enabled) m_Light.cullingMask &= ~ShadowCache.Layers;
            m_BaseColor = color;
            m_BaseIntensity = intensity;
            m_Room = room;
            m_Floor = -1;
            m_Dark = dark;
            m_LitColor = litColor;
            m_LitIntensity = litIntensity;
            Flicker = flicker;
            Seed = seed;
            Output = color.linear * intensity;
            Apply(color, intensity);
            FollowSwitch();
            Refresh(); // (its room's switch, the alarm: on the next frame)
        }

        /// <summary>
        /// The area the lamp's light leaves through, m² (the picture's only): its face glows as bright as that light needs
        /// (<see cref="LightMath.FaceGlow"/>) — a fixture a quarter of the area, four times as bright for the same light.
        /// The game's own big lamp unless <see cref="Panel"/> says otherwise.
        /// </summary>
        [System.NonSerialized] internal float FaceArea = LightMath.LampArea;

        /// <summary>The lamp's colours as built (as it starts, and lit by its switch).</summary>
        public (Color color, Color lit) Colors => (m_BaseColor, m_LitColor);

        /// <summary>
        /// Other colours for the lamp (development: the scenario "grade" tries lamp colours on a standing house). Both
        /// keep their luminance by the caller's choice; the next frame applies them.
        /// </summary>
        public void Recolor(Color color, Color lit)
        {
            m_BaseColor = color;
            m_LitColor = lit;
            Refresh();
        }

        /// <summary>The room of the plan the lamp hangs in and the house it was looked up for (<see cref="RoomGIField.Burning"/>).</summary>
        [System.NonSerialized] internal int Space;
        [System.NonSerialized] internal LevelLayout SpaceOf;

        bool m_Forced;
        /// <summary>
        /// Development (the scenario "grid"): the lamp burns as its switch would light it, whatever its room's state and
        /// switch; false — as the game has it again.
        /// </summary>
        public void Force(bool on)
        {
            m_Forced = on;
            Refresh();
        }

        /// <summary>The lamp shows its state, its cookies and the style again on its next frame (something of its own changed).</summary>
        public void Refresh()
        {
            m_Steady = false;
            Due();
        }

        /// <summary>The lamp is looked at on the next frame.</summary>
        void Due()
        {
            if (m_Due) return;
            m_Due = true;
            s_Due.Add(this);
        }

        /// <summary>The style has dressed the house's renderers: every lamp shows its glow on the materials its panels wear now.</summary>
        internal static void RefreshAll()
        {
            foreach (var lamp in All) if (lamp != null) lamp.Refresh();
        }

        /// <summary>
        /// A lamp under the top ceiling of a room several storeys high (<see cref="RoomLighting.TallRoom"/>): it reaches
        /// <paramref name="extraRange"/> further down (its intensity is already so much a low room's as its floor needs);
        /// <paramref name="cone"/> — its full angle.
        /// </summary>
        public void Tall(float extraRange, float cone = RoomLighting.AtriumCone)
        {
            if (m_Light != null)
            {
                m_Light.range += extraRange;
                // a spot down, whatever the style's lamps are: its brightened light goes to the floor storeys below, not
                // sideways onto the galleries open to the void (robots read that light) or up the atrium's top walls
                if (!m_Spot)
                {
                    m_Spot = true;
                    m_Light.type = LightType.Spot;
                    m_Light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    m_Light.cookie = null;
                    Bias(SpotBias, SpotNormalBias);
                }
                m_Light.spotAngle = cone;
                m_Light.innerSpotAngle = cone * 0.5f;
                // the prefab's shadow anchor sits above the lamp, outside a spot's cone: with nothing live in the cone the
                // pipeline makes no shadow slice and the cache has nothing to paste into — the brightened lamp lit through
                // the gallery slabs. Such a lamp gets an anchor of its own once it has hung still (StillLamps); until then it draws the static casters live.
                m_Light.cullingMask |= ShadowCache.Layers;
                StateVersion++; // (its culling mask: what CarriedNow reads)
            }
        }

        /// <summary>The size the fixture's shadows take it for (m, as a disc's radius): its two diffusers are 1.16 × 1.2 m together.</summary>
        public const float PanelRadius = 0.45f;

        /// <summary>The shadow bias of a spot (AssetBuilder.ShadowedLight's for spots).</summary>
        const float SpotBias = 0.03f, SpotNormalBias = 0.2f;

        /// <summary>
        /// The pipeline draws every soft spot's and point light's shadows size-aware (PC_RPAsset: the additional lights'
        /// PCSS with soft shadows at High; a test keeps this and the asset together — the pipeline's own flag is internal).
        /// </summary>
        public const bool SizeAwareShadows = true;

        /// <summary>
        /// The pipeline takes a light's bias in texels of its shadow filter: 3.5 for the soft filter the project's numbers
        /// were set under, one for a size-aware light's. Left as they were, a lamp's own diffuser and the ceiling round it
        /// shadowed themselves in rings ("audit" scenario, 2026-12-09); times this, every light's bias is the offset it was
        /// — the prefabs hold theirs scaled (AssetBuilder.ShadowedLight), the spot's set here is scaled here.
        /// </summary>
        public const float SizeAwareBias = 3.5f;

        void Bias(float depth, float normal)
        {
            float k = SizeAwareShadows ? SizeAwareBias : 1f;
            m_Light.shadowBias = depth * k;
            m_Light.shadowNormalBias = normal * k;
        }

        /// <summary>A spot shining down (<see cref="IlluminationSettings.RoomLampCone"/>), not the prefab's point light.</summary>
        bool m_Spot;

        /// <summary>
        /// The lamp's shape (2026-12-01): a spot straight down — one shadow map, where the point light rendered six, the
        /// upward one for nothing (its cookie lets no light up) — unless the cone is 0 or -pointlamps asks for the point light.
        /// </summary>
        void Shape()
        {
            if (m_Light == null) return;
            var s = Stealth.Configs.Tuning.Perception.Illumination;
            m_Spot = s.RoomLampCone > 0f && !DevFlags.PointLamps;
            if (!m_Spot) return;
            m_Light.type = LightType.Spot;
            m_Light.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // (straight down)
            m_Light.spotAngle = s.RoomLampCone;
            m_Light.innerSpotAngle = Mathf.Min(s.RoomLampInner, s.RoomLampCone);
            m_Light.cookie = null; // (the cube cookies are a point light's: a spot down sends nothing up anyway)
            Bias(SpotBias, SpotNormalBias); // (a point light's bias on a spot: shadows float off what casts them)
        }

        bool m_Steady;
        (bool, float, float, float) m_SteadyKey;

        /// <summary>The lamps that change by the clock: the flickering ones and those pulsing on the alarm's floor.</summary>
        static readonly System.Collections.Generic.List<RoomLight> s_Live = new();
        /// <summary>The lamps that have something new to show (<see cref="Due"/>).</summary>
        static readonly System.Collections.Generic.List<RoomLight> s_Due = new();
        bool m_Live, m_Due;
        static (float, float, float) s_Look;
        static int s_Alarm = NoAlarm;
        const int NoAlarm = int.MinValue;
        /// <summary>Whether the lamp is on the floor of an alarm that lasts, as the lamps were last stepped: its <see cref="Output"/> is the alarm's then.</summary>
        internal bool Alarmed => s_Alarm != NoAlarm && Floor == s_Alarm;

        /// <summary>
        /// The lamps' frame, from one place (the end of <see cref="LightBudget"/>'s Update: wherever a house stands, and every
        /// fixture is a house's). A lamp burns as it was told until something happens to it, and then it alone is looked at: its
        /// room's switch, the alarm on its floor, something of its own (<see cref="Refresh"/>); the style's look is every
        /// lamp's. Besides those only the lamps that change by the clock are stepped — a house has hundreds, and nearly all
        /// burn steadily. A lamp that throws costs itself only.
        /// </summary>
        internal static void StepAll(float now)
        {
            int alarm = InRun && View.AlarmActive ? View.AlarmFloor : NoAlarm;
            var look = (scale: LightSource.VisualScale * LightMath.PoolGain(LightSource.LampPool), glow: LightSource.CeilingGlow, pool: LightSource.LampPool); // (what a lamp's face and cookie follow)
            bool restyled = !look.Equals(s_Look), alarmed = alarm != s_Alarm;
            if (restyled || alarmed)
                foreach (var lamp in All)
                    if (lamp != null && (restyled || lamp.Floor == alarm || lamp.Floor == s_Alarm)) lamp.Due(); // (the floor it left, the floor it came to)
            s_Look = look;
            s_Alarm = alarm;
            foreach (var lamp in s_Live)
                if (!lamp.m_Due) lamp.TryStep(now, alarm, look);
            foreach (var lamp in s_Due)
            {
                lamp.m_Due = false;
                bool live = lamp.TryStep(now, alarm, look);
                if (live == lamp.m_Live) continue;
                lamp.m_Live = live;
                if (live) s_Live.Add(lamp); else s_Live.Remove(lamp);
            }
            s_Due.Clear();
        }

        bool TryStep(float now, int alarmFloor, (float scale, float glow, float pool) look)
        {
            try { return Step(now, alarmFloor, look); }
            catch (System.Exception e) { Debug.LogException(e, this); return false; }
        }

        /// <summary>One frame of the lamp; true — it changes by the clock: step it every frame.</summary>
        bool Step(float now, int alarmFloor, (float scale, float glow, float pool) look)
        {
            if (m_Light == null) return false;
            float k = Flicker ? LightMath.Flicker(now + Seed) : 1f;
            bool alarm = alarmFloor != NoAlarm && Floor == alarmFloor; // (red only on the alarm's floor)
            bool switched = m_Room >= 0 && World.IsOpened(OpenKeys.Lights(m_Room));
            // a steady lamp whose own switch and the style's look are as they were has nothing to change
            if (!Flicker && !alarm)
            {
                var key = (switched, look.scale, look.glow, look.pool);
                if (m_Steady && key == m_SteadyKey) return false;
                m_Steady = true;
                m_SteadyKey = key;
            }
            else m_Steady = false;
            var own = switched || m_Forced ? m_LitColor : m_BaseColor;
            float ownIntensity = m_Forced ? m_LitIntensity : !switched ? m_BaseIntensity : LightMath.SwitchedOn(m_Dark, true) ? m_LitIntensity : 0f;
            var color = alarm ? Color.Lerp(own, AlarmColor, 0.8f) : own;
            float baseIntensity = alarm ? Mathf.Max(ownIntensity, LightMath.AlarmIntensity * m_AlarmShare) : ownIntensity; // alarm lights even dark rooms
            Output = color.linear * (baseIntensity * (alarm ? 0.7f : 1f));
            Apply(color, baseIntensity * k * (alarm ? 0.7f + 0.3f * Mathf.Sin(now * 6f) : 1f));
            return Flicker || alarm;
        }

        void Apply(Color color, float intensity)
        {
            // (set only when it differs from what the Light holds: a steady house's hundreds of lamps were told the same
            // colour and state at every look; read off the Light, so a hand that set it meanwhile is still put right)
            if (!m_Light.color.Equals(color)) m_Light.color = color;
            var shown = color.linear * Mathf.Max(0f, intensity);
            if (!shown.Equals(m_Shown)) { m_Shown = shown; ShownVersion++; }
            if (m_Source == null) m_Source = m_Light.GetComponent<LightSource>();
            if (m_Source != null) m_Source.Set(intensity); else m_Light.intensity = intensity;
            bool enabled = !m_Carried && intensity > 0.001f; // (a carried panel's Light only holds its numbers)
            if (m_Light.enabled != enabled)
            {
                m_Light.enabled = enabled;
                StateVersion++; // (what CarriedNow reads)
            }
            if (Panels == null || Panels.Length == 0) return;
            // The panel glows with the lamp: a shared copy of its material per step of glow (GlowMaterials — a property
            // block took every lamp's panels, cores and halo out of the SRP Batcher).
            float lit = Mathf.Clamp01(intensity * LightMath.LampArea / (FaceArea * LightMath.RoomIntensity));
            float soft = lit * LightSource.CeilingGlow;
            bool pooled = !m_Spot && LightSource.LampPool > 0f && PoolCookie != null;
            var cookie = m_Spot ? null : pooled ? PoolCookie : LightSource.CeilingGlow > 0f && SoftCookie != null ? SoftCookie : Cookie;
            if (cookie != null && m_Light.cookie != cookie) m_Light.cookie = cookie;
            // a pooled lamp looks brighter under itself by what its cookie takes from the sides (the eye's only: robots read
            // the lamp as the game set it)
            float share = pooled ? LightMath.PoolGain(LightSource.LampPool) : 1f;
            if (m_Source != null) m_Source.VisualShare = share;
            // its face is as bright as the light it gives straight down needs (the same light the picture draws)
            float face = LightMath.FaceStep(LightMath.FaceGlow(intensity * LightSource.VisualScale * share, FaceArea));
            // (and again when the style has dressed the panels in another material since: that one is the base now)
            bool dressed = Panels[0] == null || GlowMaterials.Shows(Panels[0]);
            if (dressed && Mathf.Abs(face - m_LastFace) < 0.01f * Mathf.Max(1f, face) && Mathf.Abs(soft - m_LastSoft) < 0.02f && color == m_LastColor) return;
            m_LastFace = face;
            m_LastSoft = soft;
            m_LastColor = color;
            // (linear values, as vectors: a colour set on a material is taken as sRGB)
            var linear = color.linear;
            Vector4 panel = LightMath.Glow(linear, face);
            foreach (var p in Panels) GlowMaterials.Show(p, EmissionId, panel, true);
            if (Louvres != null)
                foreach (var p in Louvres) GlowMaterials.Show(p, EmissionId, LightMath.Glow(linear, face * LightMath.LouvreShare), true);
            // the soft look: the diffusers' hot middle and the light on the ceiling round the fixture
            bool show = soft > 0.01f;
            if (Cores != null)
                foreach (var c in Cores)
                {
                    if (c == null) continue;
                    if (c.enabled != show) c.enabled = show;
                    if (!show) continue;
                    GlowMaterials.Show(c, BaseColorId, LightMath.Glow(linear, LightMath.CoreGlow * soft), true);
                }
            if (Halo == null) return;
            if (Halo.enabled != show) Halo.enabled = show;
            if (!show) return;
            GlowMaterials.Show(Halo, BaseColorId, LightMath.Glow(linear, LightMath.HaloGlow * soft), true);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            All.Clear();
            s_Live.Clear();
            s_Due.Clear();
            s_Look = default;
            s_Alarm = NoAlarm;
        }
    }
}
