using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The shade a body casts where the light is the room's own (Art/Shaders/SurfaceLighting.hlsl, StealthBodyShade): a
    /// ceiling panel that is no light of its own has no shadow map, so a player or a robot under it shaded nothing and
    /// seemed to float over the floor. The bodies nearest the eye, as capsules, in a shader array every frame. A picture
    /// only: robots read the light through <see cref="LightSource"/>.
    /// </summary>
    public static class BodyShades
    {
        /// <summary>How many bodies the shader holds (STEALTH_MAX_BODIES), and how many vectors one takes.</summary>
        public const int Max = 8, Stride = 3;
        /// <summary>Bodies farther than this from the eye shade nothing, metres; they fade in over the last <see cref="FadeOver"/>.</summary>
        public const float Reach = 18f, FadeOver = 4f;
        /// <summary>How fast a body's shade comes and goes, per second: through a doorway it leaves one room and comes up in the next.</summary>
        const float Rate = 8f;

        /// <summary>One body: its capsule's axis, its radius, the room it stands in (x, z).</summary>
        public struct Body
        {
            internal Component Who;
            public Vector3 Low, High;
            public float Radius;
            public Rect Room;
        }

        struct Shown { public Body Body; public Rect Room; public float Share, Near; public int Frame; }

        static readonly int BodiesId = Shader.PropertyToID("_StealthBodies"), CountId = Shader.PropertyToID("_StealthBodyCount");
        static readonly Vector4[] s_Data = new Vector4[Max * Stride];
        static readonly List<(float distance, Body body)> s_Near = new();
        static readonly Dictionary<Component, Shown> s_Shown = new();
        static readonly List<Component> s_Gone = new();
        static int s_Frame;

        /// <summary>How many bodies the shader was last given (development).</summary>
        public static int Count { get; private set; }

        /// <summary>Writes the bodies nearest the eye to the shader (every frame: they move).</summary>
        public static void Tick(Vector3 eye, float dt)
        {
            s_Near.Clear();
            var layout = ActiveLevel.Layout;
            if (layout?.Plan != null)
            {
                foreach (var p in PlayerController.All)
                {
                    if (p == null || !p.IsSpawned || p.InHatch || p.Invisible || p.InCar || p.SeatIndex >= 0) continue;
                    var t = p.transform;
                    const float r = PlayerController.BodyRadius;
                    // (knocked out: on the floor, along the way he faced)
                    if (p.Downed) Add(layout, eye, p, t.position + Vector3.up * r - t.forward * 0.6f, t.position + Vector3.up * r + t.forward * 0.6f, r, t.position);
                    else Add(layout, eye, p, t.position + Vector3.up * r, t.position + Vector3.up * (p.Height - r), r, t.position);
                }
                foreach (var d in RobotController.Robots)
                {
                    // (what moves over the floor: a camera, a spider on the wall, a vacuum under the ceiling have no shade there worth a place)
                    // (its capsule as its animator found it once, not a component search each frame)
                    if ((d.transform.position - eye).sqrMagnitude > Reach * Reach || !CapsuleOf(d, out var c)) continue;
                    var t = d.transform;
                    float half = Mathf.Max(c.height * 0.5f - c.radius, 0f);
                    var middle = t.TransformPoint(c.center);
                    Add(layout, eye, d, middle - t.up * half, middle + t.up * half, c.radius, t.position);
                }
            }
            s_Near.Sort((a, b) => a.distance.CompareTo(b.distance));
            s_Frame++;
            int n = Mathf.Min(s_Near.Count, Max);
            for (int k = 0; k < n; k++)
            {
                var (distance, body) = s_Near[k];
                bool known = s_Shown.TryGetValue(body.Who, out var shown);
                if (!known && s_Shown.Count >= Max) continue; // (one on its way out has the place: a few frames)
                (shown.Room, shown.Share) = Follow(known, shown.Room, shown.Share, body.Room, dt);
                shown.Body = body;
                shown.Near = Mathf.Clamp01((Reach - distance) / FadeOver);
                shown.Frame = s_Frame;
                s_Shown[body.Who] = shown;
            }
            // (one that is no longer among them — in a hatch, in a doorway of no room, a nearer body came — fades out where it was)
            s_Gone.Clear();
            foreach (var pair in s_Shown) if (pair.Value.Frame != s_Frame) s_Gone.Add(pair.Key);
            foreach (var who in s_Gone)
            {
                var shown = s_Shown[who];
                shown.Share -= Rate * dt;
                if (shown.Share > 0f) s_Shown[who] = shown;
                else s_Shown.Remove(who);
            }
            n = 0;
            foreach (var pair in s_Shown) Pack(s_Data, n++, pair.Value.Body, pair.Value.Room, pair.Value.Share * pair.Value.Near);
            Count = n;
            if (n > 0) Shader.SetGlobalVectorArray(BodiesId, s_Data);
            Shader.SetGlobalFloat(CountId, n);
        }

        /// <summary>The capsule on a robot's root: its animator's (the same component), searched for only on one without an animator.</summary>
        static bool CapsuleOf(RobotController robot, out CapsuleCollider capsule)
        {
            var animator = robot.BodyAnimator;
            if (animator == null) return robot.TryGetComponent(out capsule);
            capsule = animator.Capsule;
            return capsule != null;
        }

        static void Add(LevelLayout layout, Vector3 eye, Component who, Vector3 low, Vector3 high, float radius, Vector3 feet)
        {
            float distance = Vector3.Distance(feet, eye);
            // (the plan's floor of a point under the house is its ground floor: the basement has no carried light)
            if (distance > Reach || feet.y < -0.5f) return;
            var room = layout.RoomAt(feet + Vector3.up * 0.3f);
            if (room == null) return;
            s_Near.Add((distance, new Body { Who = who, Low = low, High = high, Radius = radius, Room = room.Bounds }));
        }

        /// <summary>
        /// The room a body's shade is drawn in and how strong, one frame on (pure): a shade belongs to one room — nothing
        /// shades through a wall —, so a body that has crossed into another fades out of the first and up in the next.
        /// </summary>
        public static (Rect room, float share) Follow(bool known, Rect shownIn, float share, Rect standsIn, float dt)
        {
            if (!known) return (standsIn, 0f);
            if (shownIn == standsIn) return (shownIn, Mathf.Min(1f, share + Rate * dt));
            share -= Rate * dt;
            return share > 0f ? (shownIn, share) : (standsIn, 0f);
        }

        /// <summary>Body k of the array: its axis's lower end (w: the radius), its upper end (w: how much it shades), its room's rectangle (x, z from – to; to the walls' axes).</summary>
        public static void Pack(Vector4[] into, int k, in Body body, Rect room, float share)
        {
            into[k * Stride] = new Vector4(body.Low.x, body.Low.y, body.Low.z, body.Radius);
            into[k * Stride + 1] = new Vector4(body.High.x, body.High.y, body.High.z, share);
            into[k * Stride + 2] = new Vector4(room.xMin, room.yMin, room.xMax, room.yMax);
        }

        /// <summary>No bodies (the house is gone).</summary>
        public static void Clear()
        {
            s_Near.Clear();
            s_Shown.Clear();
            Count = 0;
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Near.Clear();
            s_Shown.Clear();
            s_Gone.Clear();
            s_Frame = default;
            Count = default;
        }
    }
}
