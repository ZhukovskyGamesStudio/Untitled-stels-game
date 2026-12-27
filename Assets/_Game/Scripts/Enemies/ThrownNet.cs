using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A drone's net out of its tube (<see cref="NetSheet"/>): it opens as it flies, lies down over the player it caught and holds
    /// to them until they tear it, or falls on the floor and stays there. Only a look, worked out by each peer from the same
    /// throw; who is caught the server decides (<see cref="RobotRoles"/>).
    /// </summary>
    public class ThrownNet : MonoBehaviour
    {
        [SerializeField] internal MeshFilter Filter;

        /// <summary>So many nets lie about at most (the oldest goes first); one this young may be what caught a player this near, seconds, metres.</summary>
        const int MostLying = 6;
        const float Fresh = 1.5f, Near = 4f;
        /// <summary>After it is torn it slides off the shoulders for so long before it no longer feels the body, seconds.</summary>
        const float SlidesOff = 0.9f;
        /// <summary>Walls are looked for this far round where it goes.</summary>
        const float Around = NetPattern.Radius + 0.2f;
        const int WallRays = 10;
        const int HouseMask = LevelMetrics.SolidAndCeilingMask & ~LevelMetrics.MovingMask;

        static readonly List<ThrownNet> s_All = new();
        static readonly List<NetWall> s_Walls = new();

        readonly NetSheet m_Sheet = new();
        readonly NetShape m_Shape = new();
        readonly List<NetLimb> m_Limbs = new();
        Mesh m_Mesh;
        PlayerController m_On;
        float m_TornAt = -1f;
        Vector3 m_PoseSum;

        internal NetSheet Sheet => m_Sheet;
        internal PlayerController On => m_On;

        internal static ThrownNet Make(ThrownNet prefab)
        {
            var net = Instantiate(prefab, ActiveLevel.Root != null ? ActiveLevel.Root.transform : null);
            net.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            s_All.Add(net);
            if (s_All.Count > MostLying)
                foreach (var old in s_All)
                    if (old.m_On == null && !old.m_Sheet.Flying && old != net) { old.Away(); break; }
            return net;
        }

        /// <summary>The net just thrown at a player here, or a new one out of <paramref name="prefab"/> already hanging on them (someone who joined later).</summary>
        internal static ThrownNet Over(PlayerController player, ThrownNet prefab)
        {
            ThrownNet best = null;
            float nearest = Near;
            foreach (var n in s_All)
            {
                if (n == null || n.m_On != null || n.m_Sheet.Torn || n.m_Sheet.Age > Fresh) continue;
                float d = (n.m_Sheet.At[NetPattern.Middle] - player.Position).magnitude;
                if (d < nearest) (nearest, best) = (d, n);
            }
            if (best == null)
            {
                best = Make(prefab);
                best.m_Sheet.Hang(player.Position, player.Height, player.transform.forward);
                best.BindWalls(player.Position + Vector3.up * player.Height, player.Position + Vector3.up);
                best.Show();
            }
            else best.m_Sheet.Catch();
            best.m_On = player;
            return best;
        }

        internal void Throw(Vector3 from, Vector3 aim)
        {
            var to = NetThrow.Middle(from, aim);
            m_Sheet.Throw(from, to, NetThrow.Flight(from, aim));
            BindWalls(from, to);
            Show();
        }

        /// <summary>The player tore out of it.</summary>
        internal void TearOff()
        {
            if (m_On != null) m_Sheet.Tear(m_On.transform.forward);
            m_TornAt = 0f;
        }

        /// <summary>The floor and the walls it can meet, as flat things: a ray down, rays round, one along the throw.</summary>
        void BindWalls(Vector3 from, Vector3 to)
        {
            s_Walls.Clear();
            void Ray(Vector3 at, Vector3 way, float far)
            {
                if (Physics.Raycast(at, way, out var hit, far, HouseMask, QueryTriggerInteraction.Ignore))
                    s_Walls.Add(new NetWall { Point = hit.point, Normal = hit.normal });
            }
            var along = to - from;
            // (thrown at a wall or past one: it goes no farther than there)
            if (Physics.Raycast(from, along.normalized, out var stop, along.magnitude, HouseMask, QueryTriggerInteraction.Ignore)) to = stop.point - along.normalized * 0.1f;
            Ray(from, along.normalized, along.magnitude + Around);
            int floors = s_Walls.Count;
            Ray(to, Vector3.down, 6f);
            if (s_Walls.Count > floors)
            {
                var floor = s_Walls[^1];
                s_Walls[^1] = new NetWall { Point = floor.Point, Normal = Vector3.up };
            }
            Ray(to, Vector3.up, Around);
            for (int i = 0; i < WallRays; i++) Ray(to, Quaternion.Euler(0f, 360f * i / WallRays, 0f) * Vector3.forward, Around);
            m_Sheet.Between(s_Walls);
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("ThrownNet.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            float dt = Time.deltaTime;
            if (m_TornAt >= 0f && (m_TornAt += dt) > SlidesOff) m_On = null;
            if (m_On != null) Tick(dt, m_On.BodyView.Rig, m_On.Position, m_On.Height, m_On.Pose == BodyPose.Struggle && m_TornAt < 0f);
            else Tick(dt, null, Vector3.zero, PlayerController.StandHeight, false);
        }

        /// <summary>One frame, after the bodies are posed (a picture's tool steps it so): on <paramref name="rig"/>'s body, if on one.</summary>
        internal void Tick(float dt, HumanRig rig, Vector3 feet, float height, bool struggles)
        {
            m_Limbs.Clear();
            Feel(rig, struggles);
            if (m_Sheet.Resting) return;
            m_Sheet.Tick(dt, m_Limbs, feet, height);
            Show();
        }

        /// <summary>The body under it: its bones as capsules; when they move the net stirs, a struggling hand has hold of it.</summary>
        void Feel(HumanRig rig, bool struggles)
        {
            if (rig == null || !rig.Captive.Limbs(m_Limbs)) return;
            var sum = Vector3.zero;
            foreach (var l in m_Limbs) sum += l.A + l.B * 1.7f;
            if ((sum - m_PoseSum).sqrMagnitude > 0.02f * 0.02f)
            {
                m_PoseSum = sum;
                m_Sheet.Stir();
            }
            if (!struggles || m_Sheet.Torn || !rig.Captive.Fists(out var left, out var right)) { m_Sheet.LetGo(); return; }
            m_Sheet.Grab(0, left);
            m_Sheet.Grab(1, right);
        }

        void Show()
        {
            if (m_Mesh == null)
            {
                m_Mesh = Instantiate(Filter.sharedMesh);
                m_Mesh.MarkDynamic();
                Filter.sharedMesh = m_Mesh;
            }
            // (about its middle: far from the world's origin the cords would tremble)
            var origin = m_Sheet.At[NetPattern.Middle];
            transform.position = origin;
            var bounds = m_Shape.Write(m_Sheet, origin);
            m_Mesh.SetVertices(m_Shape.Points);
            m_Mesh.SetNormals(m_Shape.Normals);
            m_Mesh.bounds = bounds;
        }

        void Away()
        {
            s_All.Remove(this);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        void OnDestroy()
        {
            s_All.Remove(this);
            if (m_Mesh == null) return;
            if (Application.isPlaying) Destroy(m_Mesh);
            else DestroyImmediate(m_Mesh);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_Walls.Clear();
        }
    }
}
