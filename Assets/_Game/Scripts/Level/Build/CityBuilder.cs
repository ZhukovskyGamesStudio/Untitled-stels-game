using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The city round the house: its pieces built a step at a time and its models merged into meshes of their own.
    /// </summary>
    public sealed class CityBuilder : SiteBuilder
    {
        /// <summary>The city's fire ladder's rails from its origin, metres along its −x (Tools/Blender/street.py: rails at x 0.78–1.22).</summary>
        const float FireLadderOffset = 1f;
        /// <summary>The city's fire ladder's height, metres (its storey and 5 cm over: street.py's ST was 4.1 when it was exported).</summary>
        const float FireLadderHeight = 4.15f;

        public CityBuilder(BuildSite site) : base(site) { }

        /// <summary>
        /// The city round the house (<see cref="CityPlan"/>): its plan and the models' faces worked out on a worker thread, the
        /// invisible blocks and the meshes — one a sector, a submesh a material — put in a piece of the frame at a time
        /// (<see cref="FrameBudget"/>), and the street lamps' lights. One call was a 0.37 s frame on the drive; planned on the
        /// main thread, still one of up to 0.3 s (2026-12-30 play log).
        /// </summary>
        internal IEnumerable<bool> BuildCitySteps(float w, float h)
        {
            var mats = Art.CityMaterials;
            if (Art.CityPiece == null || mats == null || mats.Length == 0) yield break;
            // the street's height: a floor up over the apartment block's basement (the city's pieces are made at 0 and lifted)
            var lift = Vector3.up * Layout.GroundY;
            // (the models' vertices are read here, once per game: the worker cannot ask a mesh)
            foreach (var step in ReadModels()) yield return step;
            var models = Models();
            int slots = System.Enum.GetValues(typeof(CitySlot)).Length;
            var layout = Layout;
            var yard = Stealth.Configs.Tuning.LevelOf(layout.Kind).Yard;
            var has = new bool[slots];
            for (int i = 0; i < slots; i++) has[i] = i < mats.Length && mats[i] != null;
            City city = null;
            var blocks = new List<Bounds>();
            var parts = new (MeshFill mesh, List<int> slots)[Sectors];
            foreach (var step in FrameBudget.Await(Task.Run(() =>
                     {
                         city = PlanCity(layout, yard, w, h, blocks);
                         Fill(city, models, new Vector2(w / 2f, h / 2f), slots, has, parts);
                     }))) yield return step;
            foreach (var b in blocks)
            {
                Block(Art.RailingBlock, "TerracePlant", b.center, b.size);
                if (FrameBudget.Over) yield return true;
            }
            // what players reach (inside the invisible wall and a bit): the pavements to stand on, the buildings, cars, posts to bump into
            var reach = new Bounds(new Vector3(w / 2f, 0f, h / 2f), new Vector3(w + 2f * CityPlan.Yard + 2f, 100f, h + 2f * CityPlan.Yard + 2f));
            foreach (var list in new[] { city.Ground, city.Solids })
                foreach (var b in list)
                {
                    if (!b.Intersects(reach)) continue;
                    Block(Art.Fence, "Fence", b.center + lift, b.size);
                    if (FrameBudget.Over) yield return true;
                }
            // the town in meshes of a sector round the house each: one of ~1.5 M vertices was filled, made and sent to
            // the card in one step of up to 0.14 s on the drive (2026-12-21 play log); a sector is a step of its own
            foreach (var (fill, used) in parts)
            {
                if (fill == null) continue;
                if (FrameBudget.Over) yield return true;
                var mesh = fill.ToMesh("City");
                Meshes.Add(mesh);
                mesh.RecalculateUVDistributionMetrics(); // (mipmap streaming picks a texture's level by it: a mesh made here has none)
                // (playing: on the card only — nothing reads it back: no collider, the navmesh bakes from colliders; its copy in
                // system memory was ~60 of the 122 MB the town's ~1.5 M vertices take, P27. The tests read it: they keep it)
                if (Application.isPlaying) mesh.UploadMeshData(true);
                var go = Place(Art.CityPiece, "City", lift, Quaternion.identity);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = used.ConvertAll(i => mats[i]).ToArray();
            }
            if (Art.CityLamp != null)
                foreach (var p in city.Lamps)
                {
                    if (FrameBudget.Over) yield return true;
                    Place(Art.CityLamp, "CityLamp", p + lift, Quaternion.identity);
                }
        }

        /// <summary>
        /// The city of a house with all that is laid on it (pure; any thread): the house's own corners and plot, the fire
        /// ladders, the terraces and what stands on them — whose solid boxes go to <paramref name="blocks"/> —, the shafts cut out.
        /// </summary>
        static City PlanCity(LevelLayout layout, YardSettings yard, float w, float h, List<Bounds> blocks)
        {
            var plan = layout.Plan;
            var house = new Rect(0f, 0f, w, h);
            int front = CityPlan.FrontOf(layout);
            var city = CityPlan.Make(house, front, layout.Floors, layout.Seed);
            // the house's own corners (an L, a courtyard): pavement too
            foreach (var r in LevelGeometry.Rectangles(plan.NX, plan.NZ, (x, z) => plan.KindAt(layout.Ground, x, z) == CellKind.Outside))
            {
                var box = new CityBox(new Vector3(r.xMin * HousePlan.Res, -0.3f, r.yMin * HousePlan.Res), new Vector3(r.xMax * HousePlan.Res, CityPlan.WalkTop, r.yMax * HousePlan.Res),
                    CitySlot.Sidewalk, CitySlot.Sidewalk);
                city.Boxes.Add(box);
                city.Ground.Add(box.Bounds);
            }
            // the house's own plot: paths from the doors, car parks, lawns, trees, a hedge or a fence, lamps (YardPlan)
            YardPlan.Make(YardSite.Of(layout, front, city.Lot), city, yard);
            // the fire ladders up the facade to the roof terraces: the city's, a storey a piece (the rungs a metre along the model's
            // −x from its origin on the wall's face: its rails centred on the ladder)
            foreach (var l in plan.FireLadders)
            {
                var n = new Vector3(l.Out.x, 0f, l.Out.y);
                var right = Vector3.Cross(Vector3.up, n);
                var face = new Vector3(l.At.x, 0f, l.At.y) + n * (LevelMetrics.WallThickness / 2f) + right * FireLadderOffset;
                for (int k = 0; k < l.Floor; k++)
                    city.Props.Add(new CityProp(CityPropKind.FireLadder, face + Vector3.up * LevelLayout.FloorY(k), Stealth.Game.FlatMath.Yaw(n),
                        new Vector3(1f, LevelMetrics.FloorHeight / FireLadderHeight, 1f))); // (stretched to the house's storey: no gap between pieces)
            }
            // the shafts (down to the basement, down from the exit hatch) go through the asphalt under the block
            foreach (var hole in layout.ShaftHoles) CityPlan.CutHole(city, hole);
            // over a basement: nothing of the street under the house (its asphalt would close the stairs down)
            if (layout.Ground > 0) CityPlan.CutHole(city, house);
            // the roof terraces: paved, with the building's plant on them (drawn with the town; solid to bodies and to the navmesh; after the
            // holes: these go through all heights)
            foreach (var t in plan.Terraces)
            {
                var r = TerraceDressing.Floor(t);
                float y = LevelLayout.FloorY(t.Floor);
                city.Boxes.Add(new CityBox(new Vector3(r.xMin, y, r.yMin), new Vector3(r.xMax, y + TerraceDressing.Paving, r.yMax), CitySlot.Concrete, CitySlot.Concrete));
            }
            foreach (var p in TerraceDressing.Of(plan, layout.Seed))
            {
                city.Props.Add(p.Prop);
                blocks.Add(p.Solid);
            }
            return city;
        }

        /// <summary>A city model's part as the worker reads it: its mesh's arrays, its slot and where it stands in the model.</summary>
        readonly struct ModelPart
        {
            public Vector3[] Vertices { get; init; }
            public Vector3[] Normals { get; init; }
            public int[] Triangles { get; init; }
            public CitySlot Slot { get; init; }
            public Matrix4x4 Local { get; init; }
        }

        /// <summary>The city models' vertices, normals and triangles, read once per game (they are assets: the same every house).</summary>
        static readonly Dictionary<Mesh, (Vector3[] v, Vector3[] n, int[] t)> s_CityMeshData = new();

        IEnumerable<bool> ReadModels()
        {
            if (Art.CityMeshes == null) yield break;
            foreach (var m in Art.CityMeshes)
                if (m != null && m.Meshes != null)
                    foreach (var mesh in m.Meshes)
                    {
                        if (mesh == null || s_CityMeshData.ContainsKey(mesh)) continue;
                        if (FrameBudget.Over) yield return true;
                        s_CityMeshData[mesh] = (mesh.vertices, mesh.normals, mesh.triangles);
                    }
        }

        /// <summary>Every kind of city model with its parts.</summary>
        Dictionary<CityPropKind, ModelPart[]> Models()
        {
            var models = new Dictionary<CityPropKind, ModelPart[]>();
            if (Art.CityMeshes == null) return models;
            foreach (var m in Art.CityMeshes)
            {
                if (m == null || m.Meshes == null) continue;
                var parts = new List<ModelPart>();
                for (int i = 0; i < m.Meshes.Length; i++)
                    if (m.Meshes[i] != null && s_CityMeshData.TryGetValue(m.Meshes[i], out var data))
                        parts.Add(new ModelPart
                        {
                            Vertices = data.v, Normals = data.n, Triangles = data.t,
                            Slot = i < m.Slots.Length ? m.Slots[i] : CitySlot.Metal, Local = i < m.Locals.Length ? m.Locals[i] : Matrix4x4.identity,
                        });
                models[m.Kind] = parts.ToArray();
            }
            return models;
        }

        /// <summary>
        /// The boxes and every placed model (<see cref="City.Props"/>: street furniture, cars, trees, the facades' kit) into a
        /// mesh a sector (any thread): each part posed and drawn with its slot (Livery / Pane from the copy). With each mesh the
        /// slots of its submeshes — those with a material (<paramref name="has"/>).
        /// </summary>
        static void Fill(City city, Dictionary<CityPropKind, ModelPart[]> models, Vector2 centre, int slots, bool[] has, (MeshFill mesh, List<int> slots)[] into)
        {
            var parts = new CityPart[into.Length];
            for (int q = 0; q < parts.Length; q++) parts[q] = new CityPart(slots);
            foreach (var b in city.Boxes)
            {
                var p = parts[SectorOf(b.Bounds.center, centre)];
                CityPlan.AddFaces(b, p.Verts, p.Normals, p.Uvs, p.Tris);
            }
            foreach (var p in city.Props)
            {
                if (!models.TryGetValue(p.Kind, out var model)) continue;
                var pose = p.Pose;
                var part = parts[SectorOf(pose.GetColumn(3), centre)];
                foreach (var m in model)
                    CityPlan.AddModel(m.Vertices, m.Normals, m.Triangles, pose * m.Local, CityPlan.Resolve(m.Slot, p), part.Verts, part.Normals, part.Uvs, part.Tris);
            }
            for (int q = 0; q < parts.Length; q++)
            {
                if (parts[q].Verts.Count == 0) continue;
                var used = new List<int>();
                var tris = new List<List<int>>();
                for (int i = 0; i < slots; i++)
                    if (has[i] && parts[q].Tris[i].Count > 0) { used.Add(i); tris.Add(parts[q].Tris[i]); }
                into[q] = (MeshFill.Of(parts[q].Verts, parts[q].Normals, null, parts[q].Uvs, null, null, tris), used);
                parts[q] = null; // (its lists go before the next one's arrays are made)
            }
        }

        /// <summary>
        /// How many meshes the town is: a sector round the house each. (Four, until 2026-12-27: whichever way one looked two
        /// or three of them were in the view, a million triangles of the town behind one's back with them.)
        /// </summary>
        const int Sectors = 16;

        /// <summary>The sector round the house's middle a point of the town lies in.</summary>
        static int SectorOf(Vector3 at, Vector2 centre) =>
            Mathf.Clamp(Mathf.FloorToInt((Mathf.Atan2(at.z - centre.y, at.x - centre.x) / (2f * Mathf.PI) + 0.5f) * Sectors), 0, Sectors - 1);

        /// <summary>One sector's mesh while it is filled: its vertices and a triangle list per slot (material).</summary>
        internal sealed class CityPart
        {
            public readonly List<Vector3> Verts = new(), Normals = new();
            public readonly List<Vector2> Uvs = new();
            public readonly List<int>[] Tris;

            public CityPart(int slots)
            {
                Tris = new List<int>[slots];
                for (int i = 0; i < slots; i++) Tris[i] = new List<int>();
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_CityMeshData.Clear();
        }
    }
}
