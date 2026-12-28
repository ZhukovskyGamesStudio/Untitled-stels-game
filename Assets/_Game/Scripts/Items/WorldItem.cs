using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Items
{
    /// <summary>
    /// An item lying in the world. Picked up by dragging it into the inventory grid.
    /// Its look (<see cref="Shape"/>, <see cref="Color"/>) is set by the server before spawning and replicated by the
    /// network twin (WorldItemNet) through <see cref="SetLook"/>.
    /// </summary>
    public class WorldItem : MonoBehaviour
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static readonly List<WorldItem> s_All = new();
        public static readonly Registry<WorldItem> All = new(s_All);
        static readonly List<WorldItem> s_Speaking = new();
        /// <summary>Server: the lure speakers switched on (their music may not have begun yet).</summary>
        public static readonly Registry<WorldItem> Speaking = new(s_Speaking);

        static readonly List<WorldItem> s_Sensors = new();
        /// <summary>The robot sensors lying about (<see cref="Game.GameCrafting.UpdateRoboSensorsServer"/>).</summary>
        internal static readonly Registry<WorldItem> Sensors = new(s_Sensors);

        /// <summary>It is another thing now, or back in the world: among the sensors if it is one.</summary>
        void Enrol()
        {
            s_Sensors.Remove(this);
            if (Shape == ItemCatalog.RoboSensor && isActiveAndEnabled) s_Sensors.Add(this);
        }

        static readonly List<WorldItem> s_About = new();
        static Collider[] s_Met = new Collider[64];

        /// <summary>
        /// The things lying within <paramref name="radius"/> of a point, in no order: asked of the physics, not of every
        /// thing in the house (one being taken is not met). Shared: read it at once; measure by the transform.
        /// </summary>
        internal static List<WorldItem> Around(Vector3 at, float radius)
        {
            s_About.Clear();
            int n;
            while ((n = Physics.OverlapSphereNonAlloc(at, radius, s_Met, Level.LevelMetrics.LooseMask, QueryTriggerInteraction.Collide)) == s_Met.Length)
                s_Met = new Collider[n * 2]; // (as many as it holds: some may be missing)
            for (int i = 0; i < n; i++)
            {
                var item = s_Met[i].GetComponentInParent<WorldItem>();
                if (item != null && !s_About.Contains(item)) s_About.Add(item);
            }
            return s_About;
        }

        /// <summary>A thing of this shape lying in the world (the first found), or null.</summary>
        public static WorldItem FirstOf(byte shape)
        {
            foreach (var x in s_All)
                if (x != null && x.Shape == shape) return x;
            return null;
        }

        public ItemVisuals Visuals;
        public BoxCollider Collider;
        [Tooltip("It falls and tumbles: dynamic on the server, kinematic elsewhere (NetworkTransform moves it).")]
        public Rigidbody Body;
        [Tooltip("The solid box it lies and tumbles on (the grab box above is a larger trigger).")]
        [SerializeField] internal BoxCollider Solid;
        [Tooltip("The lure speaker's music (plays while it is on).")]
        [SerializeField] internal AudioSource Music;

        /// <summary>A lure speaker plays from / until these server times (set by the server, replicated).</summary>
        public double PlayFrom { get; private set; }
        public double PlayUntil { get; private set; }
        public bool IsPlaying => Shape == ItemCatalog.Speaker && Game.Session.ServerTime >= PlayFrom && Game.Session.ServerTime < PlayUntil;

        /// <summary>Server: the speaker starts playing at <paramref name="from"/> for <paramref name="seconds"/>.</summary>
        public void PlayServer(double from, float seconds)
        {
            PlayFrom = from;
            PlayUntil = from + seconds;
            if (!s_Speaking.Contains(this)) s_Speaking.Add(this);
            PlayingChanged?.Invoke();
            Wake();
        }

        /// <summary>Server: a robot switched it off.</summary>
        public void StopPlayingServer()
        {
            PlayUntil = PlayFrom = 0;
            s_Speaking.Remove(this);
            PlayingChanged?.Invoke();
        }

        /// <summary>Server: its music was switched on or off (the network twin sends it on).</summary>
        public event System.Action PlayingChanged;

        public void ApplyPlaying(double from, double until)
        {
            PlayFrom = from;
            PlayUntil = until;
            Wake();
        }

        readonly ItemModel m_Model = new();
        Renderer[] m_Glow;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public byte Shape { get; private set; }
        public byte Color { get; private set; }

        public int Value => ItemCatalog.Value(Shape, Color);

        MaterialPropertyBlock m_Block;
        float m_HiddenUntil = -1f;
        Storage m_RidesIn;          // server: the drawer it comes out in, until that has slid all the way
        int m_RidesPart;
        Vector3 m_RideEnd;
        float m_RideUntil;

        /// <summary>Hidden locally while a pickup request is on its way (see <see cref="HideWhileTaking"/>).</summary>
        public bool Taking => m_HiddenUntil >= 0f;

        void OnEnable()
        {
            s_All.Add(this);
            Enrol();
            Wake();
        }

        void OnDisable()
        {
            s_All.Remove(this);
            s_Speaking.Remove(this);
            s_Sensors.Remove(this);
            m_Busy?.Stop();
        }

        Level.WhileMoving m_Busy;

        void Wake() => (m_Busy ??= new Level.WhileMoving(this, Step)).Wake();

        public void SetLook(byte shape, byte color)
        {
            Shape = shape;
            Color = color;
            Enrol();
            Apply();
        }

        /// <summary>
        /// Local: vanish right away after asking the server to take it, so a click feels instant even with network lag.
        /// The server despawns it; if it refused (no room, too far), the item shows up again after <paramref name="seconds"/>.
        /// </summary>
        public void HideWhileTaking(float now, float seconds = 1f)
        {
            m_HiddenUntil = now + seconds;
            if (Collider != null) Collider.enabled = false;
            if (m_Model.Shown != null) m_Model.Shown.SetActive(false);
            ApplyPhysics(hidden: true);
            Wake();
        }

        /// <summary>
        /// It falls on the server (it lies where it landed, the NetworkTransform shows it on the clients); hidden (being
        /// taken) it freezes.
        /// </summary>
        void ApplyPhysics(bool hidden)
        {
            if (Solid != null) Solid.enabled = !hidden;
            if (Body == null) return;
            bool dynamic = !hidden && m_RidesIn == null && Game.Session.IsServer;
            if (Body.isKinematic == !dynamic) return;
            Body.isKinematic = !dynamic;
            if (dynamic) Body.WakeUp();
        }

        /// <summary>
        /// Server: the item comes out with its drawer — it lies where the drawer carries it and starts to fall only once the
        /// drawer has stopped. Let go at the spot the drawer would slide to, it fell past the floor of a drawer that was not
        /// there yet and ended up under its board.
        /// </summary>
        public void RideServer(Storage drawers, int part)
        {
            if (drawers == null || !drawers.IsDrawer(part)) return;
            m_RidesIn = drawers;
            m_RidesPart = part;
            m_RideEnd = transform.position;
            m_RideUntil = Time.time + StorageMath.OpenSeconds * 3f;
            Ride();
            ApplyPhysics(hidden: Taking);
            Wake();
        }

        /// <summary>
        /// Server: the item is flung out of a piece of furniture that was knocked open. For a moment it does not meet what
        /// it comes out of nor who struck it (<paramref name="past"/>): its parts fly open through the place it starts from,
        /// and the person stands right before them.
        /// </summary>
        internal void FlyServer(Vector3 speed, Vector3 spin, List<Collider> past)
        {
            m_RidesIn = null;
            ApplyPhysics(hidden: Taking);
            if (Body == null || Body.isKinematic) return;
            Body.linearVelocity = speed;
            Body.angularVelocity = spin;
            Meet(all: true); // (flung again out of the same drawer: what it did not meet then it meets now)
            m_Past = new List<Collider>(past);
            foreach (var c in m_Past) Meets(c, false);
            m_PastUntil = Time.time + PastTime;
            Wake();
        }

        List<Collider> m_Past;      // server: what it does not meet, flying out of its furniture, and until when
        float m_PastUntil;

        /// <summary>Flung out, it has left its furniture and who struck it behind within this long, seconds; what it still lies in then (a drawer it did not get clear of) it goes on not meeting, for this much longer it is asked.</summary>
        const float PastTime = 0.6f, PastMost = 3f;

        /// <summary>It meets again what it came out of; <paramref name="all"/>: else only what it is clear of by now — met while it lies in it, it was thrown off.</summary>
        void Meet(bool all)
        {
            if (m_Past == null || Solid == null) return;
            for (int i = m_Past.Count - 1; i >= 0; i--)
            {
                var c = m_Past[i];
                if (!all && c != null && c.enabled && c.bounds.Intersects(Solid.bounds)) continue;
                Meets(c, true);
                m_Past.RemoveAt(i);
            }
            if (m_Past.Count == 0 || Time.time >= m_PastUntil + PastMost) m_Past = null;
        }

        void Meets(Collider c, bool meets)
        {
            if (Solid != null && Solid.enabled && c != null && c.enabled && c.gameObject.activeInHierarchy) Physics.IgnoreCollision(Solid, c, !meets);
        }

        void Ride()
        {
            if (m_RidesIn == null) return;
            float left = m_RidesIn.Travel - m_RidesIn.OutBy(m_RidesPart);
            transform.position = m_RideEnd - m_RidesIn.Front * Mathf.Max(0f, left);
            if (left > 0.002f && Time.time < m_RideUntil) return;
            m_RidesIn = null;
            transform.position = m_RideEnd;
            ApplyPhysics(hidden: Taking);
        }

        /// <summary>One frame of an item something happens to: it plays, comes out with its drawer or waits to be taken. Lying still it has none.</summary>
        bool Step()
        {
            Ride();
            if (m_Past != null && Time.time >= m_PastUntil) Meet(all: false);
            bool back = Taking && Time.time >= m_HiddenUntil;
            if (back)
            {
                m_HiddenUntil = -1f;
                if (Collider != null) Collider.enabled = true;
                if (m_Model.Shown != null) m_Model.Shown.SetActive(true);
                ApplyPhysics(hidden: false);
            }
            UpdateMusic();
            return back || Taking || m_RidesIn != null || m_Past != null || (Shape == ItemCatalog.Speaker && Game.Session.ServerTime < PlayUntil);
        }

        bool m_Playing;

        /// <summary>The speaker's music and its blinking LED, on every peer from the replicated times.</summary>
        void UpdateMusic()
        {
            bool playing = IsPlaying;
            if (playing != m_Playing)
            {
                m_Playing = playing;
                if (Music != null)
                {
                    if (playing)
                    {
                        Music.clip = Audio.Sfx.Bank != null ? Audio.Sfx.Bank.SpeakerMusic : Music.clip;
                        Music.volume = 0.9f;
                        if (Music.clip != null) Music.Play();
                    }
                    else Music.Stop();
                }
            }
            if (Music != null && playing)
                Music.volume = 0.9f * Stealth.Audio.Sfx.Muffle(transform.position);
            ShowGlow();
        }

        /// <summary>Its lamps: a dim light, beating while it plays.</summary>
        void ShowGlow()
        {
            if (m_Glow == null) return;
            m_Block ??= new MaterialPropertyBlock();
            float pulse = m_Playing ? 1.5f + Mathf.Sin(Time.time * 12f) * 1.2f : 0.15f;
            foreach (var r in m_Glow)
            {
                r.GetPropertyBlock(m_Block);
                m_Block.SetColor(EmissionId, new UnityEngine.Color(0.3f, 1f, 0.6f) * pulse);
                r.SetPropertyBlock(m_Block);
            }
        }

        /// <summary>Local-only highlight while the item is under the crosshair / cursor: a soft glow of its value's colour.</summary>
        public void SetHighlighted(bool on)
        {
            if (m_Model.Shown == null) return;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            if (on) m_Block.SetColor(EmissionId, ItemCatalog.UiColor(Shape, Color) * 0.6f);
            foreach (var r in m_Model.Shown.GetComponentsInChildren<Renderer>())
            {
                if (!on) { r.SetPropertyBlock(null); continue; }
                r.material.EnableKeyword("_EMISSION");
                r.SetPropertyBlock(m_Block);
            }
            ShowGlow();
        }

        void Apply()
        {
            if (Visuals == null) return;
            // sized by its model: lying along X, centred, on the floor
            var size = ItemCatalog.ModelSize(Shape);
            var centre = new Vector3(0f, size.y / 2f, 0f);
            Collider.center = centre;
            Collider.size = size + Vector3.one * 0.12f; // a bit larger: easier to grab with the mouse
            if (Solid != null)
            {
                Solid.center = centre;
                Solid.size = Vector3.Max(size, Vector3.one * 0.04f); // not paper-thin: it must not fall through the floor
            }
            if (m_Model.Show(transform, Visuals, Shape, Color))
            {
                var glow = new List<Renderer>();
                if (m_Model.Shown != null)
                    foreach (var r in m_Model.Shown.GetComponentsInChildren<Renderer>())
                        if (r.name.StartsWith("Eye")) glow.Add(r);
                m_Glow = glow.ToArray();
                if (Taking && m_Model.Shown != null) m_Model.Shown.SetActive(false);
            }
            ApplyPhysics(hidden: Taking);
            NoShadows();
            Wake(); // (its lamps; a speaker that plays already)
        }

        static readonly List<Renderer> s_Parts = new();

        /// <summary>
        /// Loot casts no shadows (user, 2026-12-01): small and lying about, its shadow is hardly seen, and every piece in a
        /// lamp's reach was drawn into that lamp's shadow maps each frame.
        /// </summary>
        void NoShadows()
        {
            GetComponentsInChildren(true, s_Parts);
            foreach (var r in s_Parts)
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s_Parts.Clear();
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_Speaking.Clear();
            s_Sensors.Clear();
            s_About.Clear();
            s_Met = new Collider[64];
            s_Parts.Clear();
        }
    }
}
