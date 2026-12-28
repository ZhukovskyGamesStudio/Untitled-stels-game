using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Wall crawler without eyes, a sewing machine on needles (<see cref="SpiderBody"/>): its room is strung with wires like a simple maze (<see cref="SpiderWebs"/>, every peer
    /// strings the same). It runs around the room along the walls (above the doors), now and then over the ceiling to the
    /// opposite wall; a web it comes to it walks over as over a wall (<see cref="SpiderPath.Bridge"/>), to the wall behind. A player who touches a wire is found: it scurries along the walls towards them, leaps on them, hits
    /// on landing and crawls back up. Never leaves its room.
    /// </summary>
    public class SpiderBot : SecurityDevice
    {
        static readonly Unity.Profiling.ProfilerMarker s_TickMark = new("SpiderBot.Tick");
        protected override Unity.Profiling.ProfilerMarker TickMark => s_TickMark;

        /// <summary>No eye to glow (blind: it feels its webs).</summary>
        public override bool GlowEyes => false;
        /// <summary>Armed, tripped or hacked shows on its glowing parts (it neither sees nor hears: no light cast).</summary>
        public override float StateLine => 1f;

        [Tooltip("Tuning (SpiderProfile) — a separate asset next to the prefab.")]
        [SerializeField] internal SpiderProfile Profile;
        [Tooltip("A sheet of its web: the unit square along local Z and up Y (stretched to the sheet), in its variants.")]
        [SerializeField] internal GameObject Strand;
        [SerializeField] internal SpiderBody Body;
        protected override DeviceProfile Device => Profile;

        enum Mode { Crawl, Leap, Return, Cross, Rush, Coil, Web }

        readonly List<SpiderWebs.Strand> m_Web = new();
        readonly List<GameObject> m_WebViews = new();
        /// <summary>The wires strung across its room (the same on every peer).</summary>
        public IReadOnlyList<SpiderWebs.Strand> Web => m_Web;
        SpiderWebs.Sheet[] m_Sheets = System.Array.Empty<SpiderWebs.Sheet>();
        /// <summary>Server: the sheets it walks over, by where on its loop they are spun from.</summary>
        readonly List<(float t, SpiderWebs.Sheet sheet)> m_Ways = new();
        /// <summary>The sheet it rushes over to its prey (an index of <see cref="m_Ways"/>, −1 — it keeps to the walls); on it: the path's point nearest to them.</summary>
        int m_Over = -1, m_Until;
        bool m_Hunts;

        Mode m_Mode;
        /// <summary>The room it strings and guards (every spider of one room strings the same web: it is the room's).</summary>
        Rect m_Room;
        Vector3 m_Min, m_Max;
        float m_FloorY, m_T, m_Dir = 1f, m_ModeStart, m_NextLeap, m_PauseUntil;
        System.Random m_Rng = new(1);
        Vector3 m_From, m_To;
        Quaternion m_FromRot;
        IIntruder m_Prey;
        float m_NextCross;
        readonly List<(Vector3 pos, Quaternion rot)> m_Path = new();
        int m_Step;

        /// <summary>How fast the spider turns on its wall (at corners, when it turns back), degrees a second.</summary>
        const float TurnRate = 300f;
        public float Perimeter => 2f * ((m_Max.x - m_Min.x) + (m_Max.z - m_Min.z));

        protected override Color IdleColor => new(0.6f, 1f, 0.3f);

        protected override void OnDeviceSpawned()
        {
            var layout = ActiveLevel.Layout;
            var rect = layout != null ? layout.RoomRectAt(transform.position) : new Rect(transform.position.x - 5f, transform.position.z - 5f, 10f, 10f);
            m_Room = rect;
            StringWeb(layout, rect);
            if (!IsServer) return; // (a client's house is mostly not there yet: OnHouseStands)
            float inset = LevelMetrics.WallThickness / 2f + SpiderPath.Off;
            m_FloorY = layout != null ? LevelLayout.FloorY(LevelLayout.FloorOf(transform.position.y)) : transform.position.y;
            m_Min = new Vector3(rect.xMin + inset, 0, rect.yMin + inset);
            m_Max = new Vector3(rect.xMax - inset, 0, rect.yMax - inset);
            m_Rng = LevelRandom.Next(RandomChannel.Devices);
            m_T = m_Rng.Value() * Perimeter;
            m_NextCross = Time.time + Profile.CeilingEvery * m_Rng.Range(0.3f, 1f);
            m_Ways.Clear();
            foreach (var sheet in m_Sheets)
                if (SpiderPath.Walkable(sheet, m_Min, m_Max, m_FloorY + Profile.CrawlHeight, out float t)) m_Ways.Add((t, sheet));
            var (p, rot) = OnWall(m_T, m_Dir);
            transform.SetPositionAndRotation(p, rot);
        }

        /// <summary>A client's house stands only now: the spider, wherever it is on its walls, is in its room — the web is strung.</summary>
        protected override void OnHouseStands()
        {
            var layout = ActiveLevel.Layout;
            if (IsServer || layout == null) return;
            m_Room = layout.RoomRectAt(transform.position);
            StringWeb(layout, m_Room);
        }

        /// <summary>Every peer: the wires of its room, from the room and the house (not from the spider's moves), drawn from the prefab.</summary>
        void StringWeb(LevelLayout layout, Rect rect)
        {
            foreach (var v in m_WebViews) if (v != null) Destroy(v);
            m_WebViews.Clear();
            m_Web.Clear();
            if (layout == null) return;
            float floorY = LevelLayout.FloorY(LevelLayout.FloorOf(transform.position.y));
            var doors = new List<Vector3>();
            foreach (var d in layout.Doorways) doors.Add(d.Position);
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.SpiderWebs, Mathf.RoundToInt(rect.x * 4f) * 7919 + Mathf.RoundToInt(rect.y * 4f)));
            // the sheets' lean and the webs on the walls and the ceiling: a stream of their own (the maze stays where it was)
            var look = new System.Random(LevelRandom.Mix(layout.Seed, Salt.SpiderWebLook, Mathf.RoundToInt(rect.x * 4f) * 7919 + Mathf.RoundToInt(rect.y * 4f)));
            m_Web.AddRange(SpiderWebs.Plan(rect, floorY, doors, rng, Profile.StrandSpacing, Profile.StrandGap, Profile.MaxStrands, look: look));
            m_Web.AddRange(SpiderWebs.Dressing(rect, floorY, doors, look));
            m_Sheets = m_Web.ConvertAll(w => SpiderWebs.Surface(w)).ToArray();
            if (Body != null) Body.Legs.Webs = m_Sheets;
            if (Strand == null) return;
            var parent = ActiveLevel.Root != null ? ActiveLevel.Root.transform : null;
            foreach (var w in m_Web)
            {
                // one web over the whole sheet (the unit square of the model stretched to it), one of its variants, the same on every peer
                if ((w.B - w.A).magnitude < 0.1f) continue;
                var (at, turn, size) = SpiderWebs.Pose(w);
                var view = Instantiate(Strand, at, turn, parent);
                view.transform.localScale = size;
                var variants = view.GetComponentsInChildren<MeshRenderer>(true);
                int show = SpiderWebs.Variant(w.Kind, rng.Next(SpiderWebs.Sheets));
                for (int v = 0; v < variants.Length; v++) variants[v].enabled = v == show;
                m_WebViews.Add(view);
            }
        }

        void OnDestroy()
        {
            foreach (var v in m_WebViews) if (v != null) Destroy(v);
        }

        /// <summary>The distance along its wall loop nearest to a point (where it goes to leap at someone).</summary>
        float NearestT(Vector3 p) => SpiderPath.Nearest(m_Min, m_Max, p);

        /// <summary>Its place on the room's wall loop at distance <paramref name="t"/>, in the corner of the wall and the ceiling.</summary>
        public (Vector3 pos, Quaternion rot) OnWall(float t, float dir) => SpiderPath.Wall(m_Min, m_Max, m_FloorY + Profile.CrawlHeight, t, dir);

        /// <summary>Over the ceiling to the opposite wall (<see cref="SpiderPath.Crossing"/>).</summary>
        void StartCrossing()
        {
            float t1 = 0f;
            bool clear = false;
            for (int i = 0; i < 6 && !clear; i++)
            {
                t1 = m_T + Perimeter * (0.5f + m_Rng.Range(-0.12f, 0.12f));
                if (!SpiderPath.Crossing(m_Path, OnWall(m_T, m_Dir), OnWall(t1, m_Dir), m_FloorY + LevelMetrics.WallHeight)) return; // a tiny room: nothing to cross
                clear = !Cuts(m_Path[0].pos, m_Path[1].pos);
            }
            if (!clear) return; // (webs on every way: another time, from another place)
            m_Step = 0;
            m_T = t1; // a leap from up there returns to the far wall
            m_Mode = Mode.Cross;
        }

        /// <summary>A web hangs across this way.</summary>
        bool Cuts(Vector3 from, Vector3 to)
        {
            foreach (var (_, sheet) in m_Ways)
                if (sheet.Meets(from, (to - from).normalized, (to - from).magnitude, out _, out _)) return true;
            return false;
        }

        /// <summary>From its wall over a web to the wall behind it; hunting — only as far as the point nearest to its prey.</summary>
        void StartWeb(SpiderWebs.Sheet sheet, bool hunts)
        {
            m_Hunts = hunts;
            (m_BridgeT, m_BridgeDir) = SpiderPath.Bridge(m_Path, sheet, (transform.position, transform.rotation), m_Min, m_Max,
                m_FloorY + Profile.CrawlHeight, m_FloorY + LevelMetrics.WallHeight, m_Rng.Range(0.2f, 1f));
            m_Step = 1;
            m_Mode = Mode.Web;
            if (hunts) AimOnWeb();
        }

        float m_BridgeT, m_BridgeDir;

        void AimOnWeb()
        {
            float best = float.MaxValue;
            for (int i = Mathf.Min(m_Step, m_Path.Count - 1); i < m_Path.Count; i++)
            {
                float d = (m_Path[i].pos - m_Prey.Position).sqrMagnitude;
                if (d < best) (best, m_Until) = (d, i);
            }
        }

        /// <summary>The web that brings it nearer to its prey than any wall does, when no wall is within a leap of them; −1 — none.</summary>
        int WebTowards(IIntruder prey)
        {
            float near = Vector3.Distance(OnWall(NearestT(prey.Position), 1f).pos, prey.Position);
            int over = -1;
            if (near <= Profile.LeapRange) return over;
            near -= 0.5f;
            for (int i = 0; i < m_Ways.Count; i++)
            {
                var s = m_Ways[i].sheet;
                var top = s.Origin + s.Up * (s.Height * 0.8f);
                float along = Mathf.Clamp(Vector3.Dot(prey.Position - top, s.Along), 0f, s.Length), d = Vector3.Distance(top + s.Along * along, prey.Position);
                if (d < near) (near, over) = (d, i);
            }
            return over;
        }

        /// <summary>Crawling it comes to a web spun from its wall: over it, as over a wall (too near it, turned about: away from it). True: it is on it.</summary>
        bool MeetsWeb()
        {
            foreach (var (t, sheet) in m_Ways)
            {
                float ahead = Mathf.Repeat((t - m_T) * m_Dir, Perimeter);
                if (ahead > SpiderPath.TurnOff) continue;
                if (ahead < SpiderPath.TooNear) { m_Dir = -m_Dir; return false; }
                StartWeb(sheet, false);
                return true;
            }
            return false;
        }

        protected override void TickServer()
        {
            switch (m_Mode)
            {
                case Mode.Crawl or Mode.Cross or Mode.Web:
                    Walk(Time.time, Time.deltaTime);
                    break;

                case Mode.Rush:
                {
                    // scurrying along the walls the short way round to the point nearest to them, then a leap
                    if (m_Prey == null || m_Prey.IsDown) { m_Mode = Mode.Crawl; break; }
                    float loop = Perimeter;
                    float Short(float goal) => Mathf.Repeat(goal - m_T + loop / 2f, loop) - loop / 2f;
                    float delta = Short(m_Over >= 0 ? m_Ways[m_Over].t : NearestT(m_Prey.Position));
                    if (m_Over >= 0 && Mathf.Abs(delta) <= SpiderPath.TurnOff) { StartWeb(m_Ways[m_Over].sheet, true); break; }
                    m_Dir = delta >= 0f ? 1f : -1f;
                    m_T += Mathf.Clamp(delta, -Profile.RushSpeed * Time.deltaTime, Profile.RushSpeed * Time.deltaTime);
                    var (rp, rrot) = OnWall(m_T, m_Dir);
                    transform.SetPositionAndRotation(rp, Quaternion.RotateTowards(transform.rotation, rrot, TurnRate * 2f * Time.deltaTime));
                    if (Vector3.Distance(rp, m_Prey.Position) <= Profile.LeapRange || Mathf.Abs(delta) < 0.2f) StartLeap(m_Prey);
                    break;
                }

                case Mode.Coil:
                    // gathered for the leap: it sits still, legs drawn in — the moment to get out of its way
                    if (m_Prey == null || m_Prey.IsDown) { Return(); break; }
                    if (Time.time - m_ModeStart < Profile.CoilTime) break;
                    m_Mode = Mode.Leap;
                    m_ModeStart = Time.time;
                    (m_From, m_FromRot) = (transform.position, transform.rotation);
                    m_To = m_Prey.Position + Vector3.up * 0.2f; // where they are as it lets go
                    break;

                case Mode.Leap:
                {
                    float k = Mathf.Clamp01((Time.time - m_ModeStart) / Profile.LeapTime);
                    // Mild homing: a sidestep at the last moment still works, standing still does not.
                    if (m_Prey != null) m_To = Vector3.MoveTowards(m_To, m_Prey.Position + Vector3.up * 0.2f, Profile.Homing * Time.deltaTime);
                    var (pos, turned) = SpiderPath.Leap((m_From, m_FromRot), m_To, k);
                    transform.SetPositionAndRotation(pos, turned);
                    if (k >= 1f)
                    {
                        if (m_Prey != null && !m_Prey.IsDown && Vector3.Distance(m_Prey.Position, transform.position) < Profile.HitDistance)
                        {
                            m_Prey.HitServer(transform.position, Cause);
                            Cocoon(m_Prey);
                        }
                        Return();
                    }
                    break;
                }

                case Mode.Return:
                {
                    float k = Mathf.Clamp01((Time.time - m_ModeStart) / Profile.ReturnTime);
                    var (back, turn) = SpiderPath.Return((m_From, m_FromRot), OnWall(m_T, m_Dir), k);
                    transform.SetPositionAndRotation(back, turn);
                    if (k >= 1f) m_Mode = Mode.Crawl;
                    break;
                }
            }
        }

        /// <summary>Server: one frame of its rounds, on its feet — along the walls, over the ceiling, over a web (a test walks it by a clock of its own).</summary>
        internal void Walk(float now, float dt)
        {
            switch (m_Mode)
            {
                case Mode.Crawl:
                    if (Profile.CeilingEvery > 0f && now > m_NextCross && now > m_PauseUntil)
                    {
                        m_NextCross = now + Profile.CeilingEvery * m_Rng.Range(0.6f, 1.4f);
                        StartCrossing();
                        if (m_Mode == Mode.Cross) break;
                    }
                    if (now > m_PauseUntil)
                    {
                        if (MeetsWeb()) break;
                        m_T += Profile.CrawlSpeed * m_Dir * dt;
                        if (m_Rng.Value() < 0.002f) { m_Dir = -m_Dir; m_PauseUntil = now + m_Rng.Range(0.5f, 2f); }
                    }
                    var (p, rot) = OnWall(m_T, m_Dir);
                    transform.SetPositionAndRotation(p, Quaternion.RotateTowards(transform.rotation, rot, TurnRate * dt));
                    Feel();
                    break;

                case Mode.Cross:
                {
                    var (target, facing) = m_Path[m_Step];
                    var pos = Vector3.MoveTowards(transform.position, target, Profile.CrawlSpeed * dt);
                    transform.SetPositionAndRotation(pos, Quaternion.RotateTowards(transform.rotation, facing, TurnRate * dt));
                    if ((pos - target).sqrMagnitude < 0.0004f && ++m_Step >= m_Path.Count) m_Mode = Mode.Crawl;
                    Feel();
                    break;
                }

                case Mode.Web:
                {
                    if (m_Hunts && (m_Prey == null || m_Prey.IsDown)) m_Hunts = false;
                    if (m_Hunts)
                    {
                        AimOnWeb();
                        if (m_Step > m_Until || Vector3.Distance(transform.position, m_Prey.Position) <= Profile.LeapRange) { StartLeap(m_Prey); break; }
                    }
                    var (at, facing) = (transform.position, transform.rotation);
                    bool over = SpiderPath.Follow(m_Path, ref m_Step, ref at, ref facing, (m_Hunts ? Profile.RushSpeed : Profile.CrawlSpeed) * dt);
                    transform.SetPositionAndRotation(at, facing);
                    if (over) (m_Mode, m_T, m_Dir) = (Mode.Crawl, m_BridgeT, m_BridgeDir);
                    if (!m_Hunts) Feel();
                    break;
                }
            }
        }

        /// <summary>On a web of its room, off the walls and the ceiling's way.</summary>
        internal bool OnWeb => m_Mode == Mode.Web;

        /// <summary>
        /// A player touching a wire of its web: found at once (the device's alarm), it comes for them. A hacked spider's web
        /// is dead for every spider of its room (two of one room string the very same wires: hacking one of them silenced
        /// only it, and the other still felt the web).
        /// </summary>
        void Feel()
        {
            if (IsHacked || !WebLive(m_Room)) return;
            foreach (var p in PlayerController.All)
            {
                if (p.IsDown) continue;
                foreach (var w in m_Web)
                    if (SpiderWebs.Touches(w, p.Position, p.Height)) { Trip(p); return; }
            }
        }

        /// <summary>
        /// The pure WebLive below over every spider of the house, walked in place: asked every frame a spider crawls, an
        /// iterator of them was a new object each time.
        /// </summary>
        static bool WebLive(Rect room)
        {
            foreach (var d in All)
                if (d is SpiderBot s && s.IsHacked && s.m_Room == room) return false;
            return true;
        }

        /// <summary>A room's web feels a touch while no spider of that room is hacked (pure).</summary>
        public static bool WebLive(Rect room, IEnumerable<(Rect room, bool hacked)> spiders)
        {
            foreach (var (r, hacked) in spiders)
                if (hacked && r == room) return false;
            return true;
        }

        /// <summary>Hacked mid-leap: back on its wall, still (it froze where the hack caught it, in the air); on a wall or the ceiling it stays.</summary>
        protected override void OnHackedServer()
        {
            base.OnHackedServer();
            m_Prey = null;
            if (m_Mode is Mode.Crawl or Mode.Cross or Mode.Web) return;
            m_Mode = Mode.Crawl;
            var (p, rot) = OnWall(m_T, m_Dir);
            transform.SetPositionAndRotation(p, rot);
        }

        protected override void OnDetected(IIntruder p)
        {
            if (Time.time < m_NextLeap || m_Mode is Mode.Leap or Mode.Rush or Mode.Coil) return;
            m_Prey = p;
            // from the ceiling it drops straight on them; on a wall or a web it runs to them first
            if (m_Mode == Mode.Cross) StartLeap(p);
            else if (m_Mode == Mode.Web) m_Hunts = true;
            else if (m_Mode == Mode.Crawl) (m_Mode, m_Over) = (Mode.Rush, WebTowards(p));
        }

        /// <summary>Server: the prey it knocked out is spun into a cocoon and hung under the ceiling where it fell.</summary>
        void Cocoon(IIntruder prey)
        {
            if (prey is not Stealth.Player.PlayerController body || !body.CanBeCarried) return;
            var at = body.transform.position;
            at.y = LevelLayout.FloorY(LevelLayout.FloorOf(at.y)) + Profile.CocoonHeight;
            body.Captivity.ImprisonServer(Stealth.Player.CaptiveKind.Cocoon, at);
        }

        /// <summary>Back up to its wall from wherever it is.</summary>
        void Return()
        {
            (m_Mode, m_ModeStart) = (Mode.Return, Time.time);
            (m_From, m_FromRot) = (transform.position, transform.rotation);
        }

        void StartLeap(IIntruder p)
        {
            m_NextLeap = Time.time + Profile.Cooldown + Profile.CoilTime + Profile.LeapTime + Profile.ReturnTime;
            m_Prey = p;
            m_ModeStart = Time.time;
            (m_From, m_FromRot) = (transform.position, transform.rotation);
            m_To = p.Position + Vector3.up * 0.2f;
            if (Profile.CoilTime <= 0f)
            {
                m_Mode = Mode.Leap;
                return;
            }
            // «ready — act»: it gathers its legs under it before it leaps (every peer sees it)
            m_Mode = Mode.Coil;
            Pulse(PulseCoil);
        }

        // ------------------------------------------------------------------ the coil shown (every peer)

        const byte PulseCoil = 20;

        float m_CoilAt = -1f;

        protected override void OnPulse(byte effect)
        {
            if (effect != PulseCoil) return;
            m_CoilAt = Time.time;
            Audio.Sfx.At(Audio.Sfx.Bank?.SpiderCoil, Position); // the needle drawn up: the spring behind it
        }

        protected override void TickLocal()
        {
            if (Body == null) return;
            float was = m_CoilAt < 0f ? -1f : Time.time - Time.deltaTime - m_CoilAt, since = m_CoilAt < 0f ? -1f : Time.time - m_CoilAt;
            if (IsHacked || since > Profile.CoilTime + Profile.LeapTime) m_CoilAt = since = -1f;
            if (since >= Profile.CoilTime && was < Profile.CoilTime) Audio.Sfx.At(Audio.Sfx.Bank?.SpiderLeap, Position); // its shears
            // its needle is heard as it is seen: a tick a stitch, a chatter as it rushes
            if (Body.Step(since, Profile.CoilTime, Profile.LeapTime, IsHacked, Time.deltaTime) > 0 && Audio.Sfx.Bank != null)
                Audio.Sfx.At(Audio.SoundBank.Any(Audio.Sfx.Bank.SpiderStitch), Position, Audio.AudioRules.StitchVolume(Body.Rate));
        }
    }
}
