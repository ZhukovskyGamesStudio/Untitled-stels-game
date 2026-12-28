using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// One plan's solved room light as the shaders take it (Art/Shaders/RoomGI.hlsl): its cells, its probes and the numbers
    /// that place them in the world. Its buffers belong to whoever solved it (<see cref="RoomGIField"/>, <see cref="CampLight"/>).
    /// </summary>
    public sealed class RoomLightMap
    {
        /// <summary><see cref="LightGrid.Cells"/>; the probes' light, twice (the second time without the fixtures' straight part); that straight part.</summary>
        internal GraphicsBuffer Cells, Probes, Direct;
        /// <summary>Cells along x and z, storeys, cells a metre · floor to floor, a room's height, the step off a surface · the plan's corner (x, z), its floor's height · the three probe heights, the brightest value.</summary>
        internal Vector4 Grid, Heights, Origin, Layers;
        /// <summary>
        /// A spot with no shadow map and a range up to <see cref="WallRange"/> is shut in by the plan's walls (0: none is), and
        /// a point light too from <see cref="PointFrom"/> metres of range on (0: none is — the glow at the player's eyes never).
        /// </summary>
        internal float WallRange, PointFrom;
    }

    /// <summary>
    /// Whose solved light the shaders read now: the house's, or — while the eye is down in it — the bunker's. One set of
    /// globals serves both: neither can be seen from the other (the house's reflection pictures wait: RoomProbeField.Prime). The house may be put up and solved while the team is still
    /// below; its light then waits here until the eye has left. Rendering only.
    /// </summary>
    public static class RoomLightView
    {
        static readonly int CellsId = Shader.PropertyToID("_RoomGICells"), GridId = Shader.PropertyToID("_RoomGIGrid"),
            HeightsId = Shader.PropertyToID("_RoomGIHeights"), OriginId = Shader.PropertyToID("_RoomGIOrigin"),
            ProbesId = Shader.PropertyToID("_RoomGIProbes"), DirectId = Shader.PropertyToID("_RoomGIDirect"), LayersId = Shader.PropertyToID("_RoomGILayers"),
            WallRangeId = Shader.PropertyToID("_LampWallRange"), PointFromId = Shader.PropertyToID("_LampWallPoint");

        /// <summary>The standing house's light (null: none).</summary>
        public static RoomLightMap House
        {
            get => s_House;
            set { s_House = value; Show(); }
        }
        static RoomLightMap s_House;

        /// <summary>The light of the rooms under the ground the eye is in (null: it is not in any).</summary>
        public static RoomLightMap Below
        {
            get => s_Below;
            set { s_Below = value; Show(); }
        }
        static RoomLightMap s_Below;

        /// <summary>Hands the shaders the numbers and buffers of the light in view (again, when one of them changed).</summary>
        public static void Show()
        {
            var m = s_Below ?? s_House;
            if (m == null)
            {
                Shader.SetGlobalVector(GridId, Vector4.zero); // (no storeys: nothing is read)
                return;
            }
            Shader.SetGlobalBuffer(CellsId, m.Cells);
            Shader.SetGlobalBuffer(ProbesId, m.Probes);
            Shader.SetGlobalBuffer(DirectId, m.Direct);
            Shader.SetGlobalVector(GridId, m.Grid);
            Shader.SetGlobalVector(HeightsId, m.Heights);
            Shader.SetGlobalVector(OriginId, m.Origin);
            Shader.SetGlobalVector(LayersId, m.Layers);
            Shader.SetGlobalFloat(WallRangeId, m.WallRange);
            Shader.SetGlobalFloat(PointFromId, m.PointFrom);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_House = s_Below = default;
    }
}
