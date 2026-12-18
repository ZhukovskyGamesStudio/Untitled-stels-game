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

        /// <summary>Every ceiling lamp that stands in the world (the room fill sums them: RoomFillField).</summary>
        public static readonly System.Collections.Generic.List<RoomLight> All = new();
        /// <summary>
        /// Lamps of a room with the same value burn alike in every state — as the house starts, switched, under the alarm:
        /// the room's bounce is solved once for them together (<see cref="RoomFillField"/>).
        /// </summary>
        public int Alike => System.HashCode.Combine(m_BaseColor, m_BaseIntensity, m_LitColor, m_LitIntensity, m_Dark, m_FillScale, m_Room);

        bool m_Panel, m_Carried;
        float m_AlarmShare = 1f;

        /// <summary>A small panel of a ceiling grid (<see cref="CeilingGrid"/>), not the big lamp.</summary>
        public bool IsPanel => m_Panel;
        /// <summary>
        /// A panel never drawn as a light: its Light stays off, robots count it through its <see cref="LightSource"/>, and
        /// the picture gets its light from the room's solved light (RoomFillField: straight onto the probes, behind the
        /// room's walls and furniture, without a shadow map).
        /// </summary>
        public bool Carried => m_Carried;
        /// <summary>
        /// The room's solved light carries the panel now: one that always is, or one with shadows of its own that the light
        /// budget has put out for the moment (it would be dark otherwise — or light the next room through the wall).
        /// </summary>
        public bool CarriedNow => m_Carried || (m_Panel && m_Light != null && m_Light.enabled && m_Light.cullingMask == 0);

        /// <summary>
        /// Makes the lamp a ceiling grid's panel (before <see cref="Init(Color, float, bool, float, int, bool, Color, float)"/>):
        /// <paramref name="carried"/> — never drawn as a light; its reach; <paramref name="share"/> — its light against the
        /// big lamp's (what of the alarm's light it gives).
        /// </summary>
        public void Panel(bool carried, float range, float share, float radiusShare = CeilingGrid.PanelShare, bool dead = false, float area = 0f)
        {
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
        public Color Output { get; private set; }

        void OnEnable()
        {
            All.Add(this);
            m_Steady = false; // (whatever was done to its Light meanwhile — a scenario's hand: it applies its state again)
        }
        void OnDisable() => All.Remove(this);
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
            // the fixture is a lit rectangle 1.2 m across, not a point: its shadows widen with the distance from what casts
            // them (the pipeline's size-aware shadows; a table's edge 0.75 m over the floor: a penumbra of a hand's width)
            if (m_Light != null) m_Light.shapeRadius = PanelRadius * (m_Panel ? m_RadiusShare : 1f);
            Shape();
            // the static shadows come from the cache (ShadowCache): the lamp draws only what moves into its own
            if (m_Light != null && ShadowCache.Enabled) m_Light.cullingMask &= ~(1 << ShadowCache.Layer);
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
            m_Steady = false;
        }

        /// <summary>The room of the plan the lamp hangs in and the house it was looked up for (<see cref="RoomFillField.Sum"/>).</summary>
        [System.NonSerialized] internal int FillRoom;
        [System.NonSerialized] internal LevelLayout FillOf;

        bool m_Forced;
        /// <summary>
        /// Development (the scenario "grid"): the lamp burns as its switch would light it, whatever its room's state and
        /// switch; false — as the game has it again.
        /// </summary>
        public void Force(bool on)
        {
            m_Forced = on;
            m_Steady = false;
        }

        /// <summary>The lamp looks at its cookies and the style again on its next frame (dev tooling changed them).</summary>
        public void Refresh() => m_Steady = false;

        /// <summary>What of the lamp's light the room's fill counts: 1 / its boost in a tall room (the floor gets what a low room's does).</summary>
        float m_FillScale = 1f;
        /// <summary>What of the lamp's light the fill counts (<see cref="Output"/> = the drawn light × this).</summary>
        public float FillScale => m_FillScale;

        /// <summary>
        /// A lamp under the top ceiling of a room several storeys high (<see cref="RoomLighting.TallRoom"/>): it reaches
        /// <paramref name="extraRange"/> further down; its intensity is already <paramref name="boost"/> times a low room's, which
        /// the fill (<see cref="Output"/>) does not count; <paramref name="cone"/> — its full angle; <paramref name="fillShare"/> —
        /// what of a low room's lamp the fill counts it as (a hall hung with more lamps than one per 70 m²).
        /// </summary>
        public void Tall(float extraRange, float boost, float cone = RoomLighting.AtriumCone, float fillShare = 1f)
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
                m_Light.cullingMask |= 1 << ShadowCache.Layer;
            }
            m_FillScale = Mathf.Clamp01(fillShare) / Mathf.Max(1f, boost);
            Output *= m_FillScale;
        }

        /// <summary>
        /// A lamp of a room hung with more lamps than one per 70 m² (<see cref="RoomLighting.LampShare"/>): the even fill
        /// (<see cref="Output"/>) counts it as <paramref name="fillShare"/> of what it is drawn with.
        /// </summary>
        public void Share(float fillShare)
        {
            m_FillScale = Mathf.Clamp01(fillShare);
            Output *= m_FillScale;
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

        /// <summary>How long a steady lamp goes without applying its look again.</summary>
        const float SteadyRecheck = 1f;
        bool m_Steady;
        (bool, float, float, float) m_SteadyKey;
        float m_SteadyUntil;

        /// <summary>
        /// Every lamp's frame, from one place (the end of <see cref="LightBudget"/>'s Update: wherever a house stands, and
        /// every fixture is a house's — the budget's root is there before its lamps, so the engine called it first and them
        /// after, as here). The engine called each lamp's own Update — 682 in a hospital, nearly all steady with nothing to
        /// do (2026-12-18: 0.35 ms a frame in them and about as much in the calling). What all lamps ask alike — the time,
        /// the alarm, the style's look — is asked once. A lamp that throws costs itself only, as before.
        /// </summary>
        internal static void StepAll(float now)
        {
            bool alarm = InRun && View.AlarmActive;
            var look = (LightSource.VisualScale * LightMath.PoolGain(LightSource.LampPool), LightSource.CeilingGlow, LightSource.LampPool); // (what a lamp's face and cookie follow)
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var lamp = All[i];
                try { lamp.Step(now, alarm, look); }
                catch (System.Exception e) { Debug.LogException(e, lamp); }
            }
        }

        void Step(float now, bool alarmNow, (float scale, float glow, float pool) look)
        {
            if (m_Light == null) return;
            float k = Flicker ? LightMath.Flicker(now + Seed) : 1f;
            bool alarm = alarmNow && View.AlarmOnFloor(Floor); // (red only on the alarm's floor)
            bool switched = m_Room >= 0 && World.IsOpened(OpenKeys.Lights(m_Room));
            // A steady lamp (no flicker, no alarm) whose switch and style look are as last frame has nothing to change
            // (2026-12-02: ~300 lamps rewrote their light every frame). Once in a while it applies anyway, in case the style
            // dressed its panels in another material since.
            if (!Flicker && !alarm)
            {
                var key = (switched, look.scale, look.glow, look.pool);
                if (m_Steady && key == m_SteadyKey && now < m_SteadyUntil) return;
                m_Steady = true;
                m_SteadyKey = key;
                m_SteadyUntil = now + SteadyRecheck * (1f + Mathf.Repeat(Seed, 1f)); // (spread: not all on one frame)
            }
            else m_Steady = false;
            var own = switched || m_Forced ? m_LitColor : m_BaseColor;
            float ownIntensity = m_Forced ? m_LitIntensity : !switched ? m_BaseIntensity : LightMath.SwitchedOn(m_Dark, true) ? m_LitIntensity : 0f;
            var color = alarm ? Color.Lerp(own, AlarmColor, 0.8f) : own;
            float baseIntensity = alarm ? Mathf.Max(ownIntensity, LightMath.AlarmIntensity * m_AlarmShare) : ownIntensity; // alarm lights even dark rooms
            Output = color.linear * (baseIntensity * (alarm ? 0.7f : 1f) * m_FillScale);
            Apply(color, baseIntensity * k * (alarm ? 0.7f + 0.3f * Mathf.Sin(now * 6f) : 1f));
        }

        void Apply(Color color, float intensity)
        {
            m_Light.color = color;
            m_Light.intensity = intensity;
            m_Light.enabled = !m_Carried && intensity > 0.001f; // (a carried panel's Light only holds its numbers)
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
            if (m_Source == null) m_Source = m_Light.GetComponent<LightSource>();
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
    }
}
