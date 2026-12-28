using System.Collections.Generic;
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

        /// <summary>The city round the yard (<see cref="CityPlan"/>): one mesh, a submesh per material, and the street lamps' lights.</summary>
        /// <summary>
        /// The city round the house a piece of the frame at a time (<see cref="FrameBudget"/>): its plan, the invisible
        /// blocks, the models' faces into one mesh (the models' vertices are read once per game: <see cref="s_CityMeshData"/>)
        /// — one call was a 0.37 s frame on the drive.
        /// </summary>
        internal IEnumerable<bool> BuildCitySteps(float w, float h)
        {
            var mats = Art.CityMaterials;
            if (Art.CityPiece == null || mats == null || mats.Length == 0) yield break;
            var house = new Rect(0f, 0f, w, h);
            int front = CityPlan.FrontOf(Layout);
            var city = CityPlan.Make(house, front, Layout.Floors, Layout.Seed);
            // the street's height: a floor up over the apartment block's basement (the city's pieces are made at 0 and lifted)
            var lift = Vector3.up * Layout.GroundY;
            // the house's own corners (an L, a courtyard): pavement too
            foreach (var r in LevelGeometry.Rectangles(Plan.NX, Plan.NZ, (x, z) => Plan.KindAt(Layout.Ground, x, z) == CellKind.Outside))
            {
                var box = new CityBox(new Vector3(r.xMin * HousePlan.Res, -0.3f, r.yMin * HousePlan.Res), new Vector3(r.xMax * HousePlan.Res, CityPlan.WalkTop, r.yMax * HousePlan.Res),
                    CitySlot.Sidewalk, CitySlot.Sidewalk);
                city.Boxes.Add(box);
                city.Ground.Add(box.Bounds);
            }
            // the house's own plot: paths from the doors, car parks, lawns, trees, a hedge or a fence, lamps (YardPlan)
            YardPlan.Make(YardSite.Of(Layout, front, city.Lot), city, Stealth.Configs.Tuning.LevelOf(Layout.Kind).Yard);
            // the fire ladders up the facade to the roof terraces: the city's, a storey a piece (the rungs a metre along the model's
            // −x from its origin on the wall's face: its rails centred on the ladder)
            foreach (var l in Plan.FireLadders)
            {
                var n = new Vector3(l.Out.x, 0f, l.Out.y);
                var right = Vector3.Cross(Vector3.up, n);
                var face = new Vector3(l.At.x, 0f, l.At.y) + n * (LevelMetrics.WallThickness / 2f) + right * FireLadderOffset;
                for (int k = 0; k < l.Floor; k++)
                    city.Props.Add(new CityProp(CityPropKind.FireLadder, face + Vector3.up * LevelLayout.FloorY(k), Stealth.Game.FlatMath.Yaw(n),
                        new Vector3(1f, LevelMetrics.FloorHeight / FireLadderHeight, 1f))); // (stretched to the house's storey: no gap between pieces)
            }
            // the shafts (down to the basement, down from the exit hatch) go through the asphalt under the block
            foreach (var hole in Layout.ShaftHoles) CityPlan.CutHole(city, hole);
            // over a basement: nothing of the street under the house (its asphalt would close the stairs down)
            if (Layout.Ground > 0) CityPlan.CutHole(city, house);
            // the roof terraces: paved, with the building's plant on them (drawn with the town; solid to bodies and to the navmesh; after the
            // holes: these go through all heights)
            foreach (var t in Plan.Terraces)
            {
                var r = TerraceDressing.Floor(t);
                float y = LevelLayout.FloorY(t.Floor);
                city.Boxes.Add(new CityBox(new Vector3(r.xMin, y, r.yMin), new Vector3(r.xMax, y + TerraceDressing.Paving, r.yMax), CitySlot.Concrete, CitySlot.Concrete));
            }
            foreach (var p in TerraceDressing.Of(Plan, Layout.Seed))
            {
                city.Props.Add(p.Prop);
                Block(Art.RailingBlock, "TerracePlant", p.Solid.center, p.Solid.size);
            }
            // what players reach (inside the invisible wall and a bit): the pavements to stand on, the buildings, cars, posts to bump into
            var reach = new Bounds(new Vector3(w / 2f, 0f, h / 2f), new Vector3(w + 2f * CityPlan.Yard + 2f, 100f, h + 2f * CityPlan.Yard + 2f));
            if (FrameBudget.Over) yield return true;
            foreach (var b in city.Ground)
                if (b.Intersects(reach)) Block(Art.Fence, "Fence", b.center + lift, b.size);
            foreach (var b in city.Solids)
                if (b.Intersects(reach)) Block(Art.Fence, "Fence", b.center + lift, b.size);
            if (FrameBudget.Over) yield return true;
            // the town in meshes of a sector round the house each: one of ~1.5 M vertices was filled, made and sent to
            // the card in one step of up to 0.14 s on the drive (2026-12-21 play log); a sector is a step of its own
            int slots = System.Enum.GetValues(typeof(CitySlot)).Length;
            var centre = new Vector2(w / 2f, h / 2f);
            var parts = new CityPart[Sectors];
            for (int q = 0; q < Sectors; q++) parts[q] = new CityPart(slots);
            foreach (var b in city.Boxes)
            {
                var p = parts[SectorOf(b.Bounds.center, centre)];
                CityPlan.AddFaces(b, p.Verts, p.Normals, p.Uvs, p.Tris);
            }
            if (FrameBudget.Over) yield return true;
            foreach (var step in AddCityModels(city, parts, centre)) yield return step;
            foreach (var part in parts)
            {
                if (part.Verts.Count == 0) continue;
                if (FrameBudget.Over) yield return true;
                var mesh = new Mesh { name = "City", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(part.Verts);
                mesh.SetNormals(part.Normals);
                mesh.SetUVs(0, part.Uvs);
                var used = new List<Material>();
                var subs = new List<List<int>>();
                for (int i = 0; i < slots; i++)
                    if (part.Tris[i].Count > 0 && i < mats.Length && mats[i] != null) { used.Add(mats[i]); subs.Add(part.Tris[i]); }
                mesh.subMeshCount = subs.Count;
                for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
                mesh.RecalculateBounds();
                Meshes.Add(mesh);
                // (playing: on the card only — nothing reads it back: no collider, the navmesh bakes from colliders; its copy in
                // system memory was ~60 of the 122 MB the town's ~1.5 M vertices take, P27. The tests read it: they keep it)
                mesh.RecalculateUVDistributionMetrics(); // (mipmap streaming picks a texture's level by it: a mesh made here has none)
                if (Application.isPlaying) mesh.UploadMeshData(true);
                var go = Place(Art.CityPiece, "City", lift, Quaternion.identity);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                go.GetComponent<MeshRenderer>().sharedMaterials = used.ToArray();
            }
            if (Art.CityLamp != null)
                foreach (var p in city.Lamps) Place(Art.CityLamp, "CityLamp", p + lift, Quaternion.identity);
        }

        /// <summary>
        /// Every placed city model (<see cref="City.Props"/>: street furniture, cars, trees, the facades' kit) into the city's
        /// vertex lists: each part of its <see cref="CityMesh"/> posed and drawn with its slot (Livery / Pane from the copy).
        /// The models' meshes are read once per build.
        /// </summary>
        /// <summary>The city models' vertices, normals and triangles, read once per game (they are assets: the same every house).</summary>
        static readonly Dictionary<Mesh, (Vector3[] v, Vector3[] n, int[] t)> s_CityMeshData = new();

        IEnumerable<bool> AddCityModels(City city, CityPart[] parts, Vector2 centre)
        {
            if (Art.CityMeshes == null || Art.CityMeshes.Length == 0) yield break;
            var models = new Dictionary<CityPropKind, CityMesh>();
            foreach (var m in Art.CityMeshes)
                if (m != null && m.Meshes != null) models[m.Kind] = m;
            var cache = s_CityMeshData;
            foreach (var p in city.Props)
            {
                if (FrameBudget.Over) yield return true;
                if (!models.TryGetValue(p.Kind, out var model)) continue;
                var pose = p.Pose;
                var part = parts[SectorOf(pose.GetColumn(3), centre)];
                for (int i = 0; i < model.Meshes.Length; i++)
                {
                    var mesh = model.Meshes[i];
                    if (mesh == null) continue;
                    if (!cache.TryGetValue(mesh, out var data))
                        cache[mesh] = data = (mesh.vertices, mesh.normals, mesh.triangles);
                    var slot = CityPlan.Resolve(i < model.Slots.Length ? model.Slots[i] : CitySlot.Metal, p);
                    var local = i < model.Locals.Length ? model.Locals[i] : Matrix4x4.identity;
                    CityPlan.AddModel(data.v, data.n, data.t, pose * local, slot, part.Verts, part.Normals, part.Uvs, part.Tris);
                }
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
