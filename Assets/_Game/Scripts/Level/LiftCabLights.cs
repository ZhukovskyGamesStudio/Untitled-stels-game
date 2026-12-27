using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The light of the house's lift cabs, handed to the surfaces every frame (ticked by <see cref="LightBudget"/>;
    /// <see cref="LiftCabLight"/>, read in RoomGI.hlsl): a cab rides, so its box and its six lights go with it.
    /// </summary>
    public static class LiftCabLights
    {
        /// <summary>The most cabs at once (RoomGI.hlsl's arrays).</summary>
        public const int Max = LiftRules.Most;
        static readonly int CountId = Shader.PropertyToID("_LiftCabCount"), BoxId = Shader.PropertyToID("_LiftCabBox"), LightId = Shader.PropertyToID("_LiftCabLight");
        static readonly Vector4[] s_Box = new Vector4[Max * 2], s_Light = new Vector4[Max * 6];
        static int s_Count = -1;

        /// <summary>Once a frame.</summary>
        public static void Tick()
        {
            int n = 0;
            foreach (var cab in LiftCab.All)
            {
                if (n >= Max) break;
                if (cab == null || cab.Car == null) continue;
                if (!cab.OwnLight(out var colour, out var light, out var seen)) continue;
                Pack(n++, cab.Middle, cab.Half, cab.Car.rotation, light, seen, colour);
            }
            if (n > 0)
            {
                Shader.SetGlobalVectorArray(BoxId, s_Box);
                Shader.SetGlobalVectorArray(LightId, s_Light);
            }
            if (n == s_Count) return;
            s_Count = n;
            Shader.SetGlobalFloat(CountId, n);
        }

        static void Pack(int n, Vector3 middle, Vector3 half, Quaternion turn, float[] light, float[] seen, Vector3 colour)
        {
            s_Box[n * 2] = middle;
            var across = turn * half;
            s_Box[n * 2 + 1] = new Vector4(Mathf.Abs(across.x), Mathf.Abs(across.y), Mathf.Abs(across.z), 0f);
            for (int way = 0; way < 6; way++)
            {
                var c = colour * light[way];
                s_Light[n * 6 + WayOf(turn * LiftCabLight.Way(way))] = new Vector4(c.x, c.y, c.z, seen[way] / Mathf.Max(light[way], 1e-4f));
            }
        }

        /// <summary>The way (<see cref="LiftCabLight.Way"/>) a direction square to the axes points.</summary>
        internal static int WayOf(Vector3 d)
        {
            int axis = Mathf.Abs(d.x) > 0.7f ? 0 : Mathf.Abs(d.y) > 0.7f ? 1 : 2;
            return axis * 2 + (d[axis] >= 0f ? 0 : 1);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Count = -1;
    }
}
