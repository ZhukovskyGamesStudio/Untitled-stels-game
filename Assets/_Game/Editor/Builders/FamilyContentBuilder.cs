using Stealth.Configs;
using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using Unity.Loading;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's family content (see <see cref="AssetBuilder"/>): BuildFamilyContents.
    /// </summary>
    public static class FamilyContentBuilder
    {
        /// <summary>A loadable reference to an asset (P27: loaded by the game when it is needed, not linked).</summary>
        internal static Loadable<T> LoadableOf<T>(T obj) where T : Object
        {
            if (obj == null) return null;
            var id = LoadableObjectIdEditorUtility.CreateLoadableObjectId(obj);
            return new Loadable<T>(in id);
        }

        /// <summary>What a loadable reference points at in the project (null: none).</summary>
        static T TargetOf<T>(Loadable<T> l) where T : Object =>
            l != null && l.LoadableObjectId.IsValid ? LoadableObjectIdEditorUtility.LoadableObjectIdToObject(l.LoadableObjectId) as T : null;

        /// <summary>
        /// One bundle per family of models in use (Data/Styles/Families/&lt;family&gt;.asset, P27 step 4): its mesh and
        /// material versions, wear levels, whole-model replacements, architecture kit and the palette's share. The style
        /// config's material lists keep only the originals; the families' versions of them go with their family, so a family
        /// not on screen pins nothing. Index = ModelFamily (None: empty).
        /// </summary>
        internal static Loadable<FamilyContent>[] BuildFamilyContents(StyleKit[] kits, StyleConfig config)
        {
            var meshes = StyleKitBuilder.BuildMeshVariants();
            var materials = FamiliesBuilder.BuildMaterialVariants();
            var wear = FamiliesBuilder.BuildWearVariants(materials);
            var props = FamiliesBuilder.BuildPropReplacements();
            var families = (ModelFamily[])System.Enum.GetValues(typeof(ModelFamily));
            var list = new Loadable<FamilyContent>[families.Length];
            EnsureFolder(FamiliesBuilder.FamilyMaterialsDir);
            foreach (var f in families)
            {
                if (f == ModelFamily.None || !ModelFamilies.InUse(f)) continue;
                var path = $"{FamiliesBuilder.FamilyMaterialsDir}/{f}.asset";
                var c = AssetDatabase.LoadAssetAtPath<FamilyContent>(path);
                if (c == null)
                {
                    c = ScriptableObject.CreateInstance<FamilyContent>();
                    AssetDatabase.CreateAsset(c, path);
                }
                c.Family = f;
                c.Kit = (int)f < kits.Length ? kits[(int)f] : null;
                c.Meshes = meshes.FirstOrDefault(m => m.Family == f) ?? new MeshVariants { Family = f };
                c.Materials = materials.FirstOrDefault(m => m.Family == f) ?? new MaterialVariants { Family = f };
                var versions = new HashSet<Material>(c.Materials.To.Where(m => m != null));
                c.Wear = wear.Where(w => w.From != null && (versions.Contains(w.From) || f == ModelFamily.Derelict && !materials.Any(s => s.To.Contains(w.From)))).ToArray();
                var old = c.Props ?? new PropReplacement[0];
                c.Props = props.Where(p => p.Family == f).ToArray();
                foreach (var p in c.Props) // (the kinds are worked out once the level art is: ScanKinds — kept meanwhile)
                    p.Kinds = old.FirstOrDefault(o => o.Key == p.Key)?.Kinds ?? new PropKind[0];
                // the palette of a style recolours this family's versions of the config's materials, and their wear levels
                Material[] Share(Material[] originals)
                {
                    var set = new HashSet<Material>(originals);
                    var to = new List<Material>();
                    for (int i = 0; i < c.Materials.From.Length && i < c.Materials.To.Length; i++)
                        if (set.Contains(c.Materials.From[i]) && c.Materials.To[i] != null) to.Add(c.Materials.To[i]);
                    var ofThem = new HashSet<Material>(to);
                    to.AddRange(c.Wear.Where(w => ofThem.Contains(w.From)).SelectMany(w => w.To).Where(m => m != null));
                    return to.Distinct().ToArray();
                }
                c.Building = Share(config.Building);
                c.Furniture = Share(config.Furniture);
                c.Robots = Share(config.Robots);
                c.Players = Share(config.Players);
                EditorUtility.SetDirty(c);
                list[(int)f] = LoadableOf(c);
            }
            AssetDatabase.SaveAssets();
            return list;
        }

        /// <summary>
        /// Which furniture kinds carry each replacement's key mesh (after the level art: its themed pieces are known), so a
        /// house loads only the scans of what it places. A key also in a prefab that is always in the game (a common piece,
        /// the sewer, anything not a themed room's) keeps no kinds: its replacement loads with every house.
        /// </summary>
        internal static void ScanKinds(LevelArt art)
        {
            var config = AssetDatabase.LoadAssetAtPath<StyleConfig>(StylesBuilder.StyleConfigPath);
            if (config == null || art == null) return;
            var themed = new Dictionary<string, PropKind>(); // prefab path → kind
            foreach (var p in art.RoomProps ?? new PropPrefab[0])
            {
                var go = TargetOf(p.Prefab);
                if (go != null) themed[AssetDatabase.GetAssetPath(go)] = p.Kind;
            }
            var replacements = new HashSet<string>(); // (the replacements' own prefabs carry no key)
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            // each prefab's dependencies and meshes once (2026-12-06: asked anew for every model × prefab pair, this step
            // took 4 minutes of every asset build)
            var deps = new Dictionary<string, HashSet<string>>();
            var meshes = new Dictionary<string, HashSet<Mesh>>();
            HashSet<string> DepsOf(string path) =>
                deps.TryGetValue(path, out var d) ? d : deps[path] = new HashSet<string>(AssetDatabase.GetDependencies(path, true));
            HashSet<Mesh> MeshesOf(string path)
            {
                if (meshes.TryGetValue(path, out var m)) return m;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                return meshes[path] = go == null ? new HashSet<Mesh>()
                    : new HashSet<Mesh>(go.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).Where(x => x != null));
            }
            foreach (var family in config.Families ?? new Loadable<FamilyContent>[0])
            {
                var c = TargetOf(family);
                if (c == null) continue;
                foreach (var p in c.Props) { var go = TargetOf(p.Prefab); if (go != null) replacements.Add(AssetDatabase.GetAssetPath(go)); }
            }
            foreach (var family in config.Families ?? new Loadable<FamilyContent>[0])
            {
                var c = TargetOf(family);
                if (c == null) continue;
                bool changed = false;
                foreach (var p in c.Props)
                {
                    if (p.Key == null) continue;
                    var model = AssetDatabase.GetAssetPath(p.Key);
                    var kinds = new HashSet<PropKind>();
                    bool always = false;
                    foreach (var path in prefabs)
                    {
                        if (replacements.Contains(path) || !DepsOf(path).Contains(model)) continue;
                        if (!MeshesOf(path).Contains(p.Key)) continue;
                        if (themed.TryGetValue(path, out var kind)) kinds.Add(kind);
                        else always = true;
                    }
                    var list = always ? new PropKind[0] : kinds.OrderBy(k => k).ToArray();
                    if (p.Kinds != null && p.Kinds.SequenceEqual(list)) continue;
                    p.Kinds = list;
                    changed = true;
                }
                if (changed) EditorUtility.SetDirty(c);
            }
        }
    }
}
