using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// What each part of the game's content pins in memory (P27 step 4; the content root: what loads at the start, the loadable parts not followed): for every field of the style config and of the
    /// level art, the textures and meshes it reaches (its direct dependencies, not through loadable references), with
    /// their size on the card at full texture size — and what only it reaches. Says which lists are worth loading per house.
    /// Logs/content_audit.txt.
    /// </summary>
    [Explicit("writes a report: Logs/content_audit.txt"), Category("Report")]
    public class ContentAudit
    {
        static long TextureBytes(Texture t)
        {
            if (t is Texture2D t2) return (long)GraphicsFormatUtility.ComputeMipChainSize(t2.width, t2.height, t2.graphicsFormat, t2.mipmapCount);
            if (t is Cubemap c) return 6L * (long)GraphicsFormatUtility.ComputeMipChainSize(c.width, c.height, c.graphicsFormat, c.mipmapCount);
            return 0;
        }

        static long MeshBytes(Mesh m)
        {
            long v = 0;
            for (int s = 0; s < m.vertexBufferCount; s++) v += (long)m.GetVertexBufferStride(s) * m.vertexCount;
            long i = (long)(m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2) * m.triangles.Length;
            return (v + i) * (m.isReadable ? 2 : 1); // (readable: a copy in system memory too)
        }

        /// <summary>Every asset path reached from these objects by direct links (a loadable reference is not followed).</summary>
        static HashSet<string> Reach(IEnumerable<Object> roots)
        {
            var paths = roots.Where(o => o != null).Select(AssetDatabase.GetAssetPath).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToArray();
            return new HashSet<string>(AssetDatabase.GetDependencies(paths, true));
        }

        static (long tex, long mesh, int ntex, int nmesh) Size(IEnumerable<string> paths)
        {
            long tex = 0, mesh = 0; int nt = 0, nm = 0;
            foreach (var p in paths)
            {
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                {
                    if (o is Texture t) { long b = TextureBytes(t); if (b > 0) { tex += b; nt++; } }
                    else if (o is Mesh m) { mesh += MeshBytes(m); nm++; }
                }
            }
            return (tex, mesh, nt, nm);
        }

        [Test]
        public void WriteReport()
        {
            var config = GameConfig.Load();
            var styles = config.Styles;
            var art = TestAssets.LevelArt;
            var parts = new List<(string name, IEnumerable<Object> roots)>
            {
                ("style.Building", styles.Building), ("style.Furniture", styles.Furniture), ("style.Robots", styles.Robots),
                ("style.Players", styles.Players), ("style.Loot", styles.Loot), ("style.Kit (plain)", new Object[] { styles.Kit }),
                ("style.StyleModels", styles.StyleModels.SelectMany(v => v.From.Cast<Object>().Concat(v.To))),
                ("style.PlayerHumans", styles.PlayerHumans), ("style.Wardrobe (linked)", styles.Wardrobe.Where(w => w.Linked != null).Select(w => (Object)w.Linked)),
                ("style.Wardrobe hair (loadable)", styles.Wardrobe.Where(w => w.Linked == null).Select(w => (Object)w.Piece)),
                ("style.Styles", styles.Styles),
            };
            // loadable, P27 step 4: each house kind's look, each family (its versions, wear, kit) and its replacements
            foreach (var look in styles.AllLooks()) parts.Add(($"style.Houses/{look.name}", new Object[] { look }));
            foreach (var family in styles.AllFamilies())
            {
                parts.Add(($"style.Families/{family.Family}", new Object[] { family }));
                parts.Add(($"style.Families/{family.Family} replacements", family.Props.Select(p => (Object)styles.PrefabOf(p))));
            }
            // the level art: every direct field (the themed room props are loadable: not reached)
            var so = new SerializedObject(art);
            var it = so.GetIterator();
            var direct = new List<Object>();
            while (it.NextVisible(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null && it.name != "m_Script") direct.Add(it.objectReferenceValue);
            parts.Add(("art (direct fields)", direct));
            var root = AssetDatabase.LoadAssetAtPath<Stealth.Game.GameRoot>("Assets/_Game/Data/Content/Game.asset");

            var reached = parts.Select(p => (p.name, set: Reach(p.roots))).ToList();
            var all = new HashSet<string>(Reach(new Object[] { root }));
            var sb = new StringBuilder();
            var total = Size(all);
            sb.Append($"content root reaches: textures {total.tex / 1048576} MB ({total.ntex}), meshes {total.mesh / 1048576} MB ({total.nmesh}) — at full texture size\n\n");
            sb.Append("part: reaches (textures MB / meshes MB) | only it reaches\n");
            foreach (var (name, set) in reached.OrderByDescending(r => Size(r.set).tex))
            {
                var others = new HashSet<string>(reached.Where(r => r.name != name).SelectMany(r => r.set));
                var own = set.Where(p => !others.Contains(p)).ToList();
                var s = Size(set); var o = Size(own);
                sb.Append($"{name,-40} {s.tex / 1048576,6} / {s.mesh / 1048576,5} MB ({s.ntex} tex, {s.nmesh} meshes) | own {o.tex / 1048576,6} / {o.mesh / 1048576,5} MB ({o.ntex} tex)\n");
            }
            // the biggest texture folders reached
            sb.Append("\ntexture folders (MB at full size):\n");
            foreach (var g in all.Where(p => AssetDatabase.GetMainAssetTypeAtPath(p) == typeof(Texture2D)).GroupBy(p => Path.GetDirectoryName(Path.GetDirectoryName(p))?.Replace('\\', '/'))
                         .Select(g => (g.Key, bytes: Size(g).tex)).OrderByDescending(g => g.bytes).Take(25))
                sb.Append($"{g.bytes / 1048576,6} MB  {g.Key}\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/content_audit.txt", sb.ToString());
            Debug.Log("[ContentAudit]\n" + sb);
        }
        /// <summary>
        /// The rooms' finishes (walls, lower bands, ceilings, floors of the style and of every house kind's look): what all
        /// of them reach, what one house of each kind uses (the room types it has), and how much of that the always-loaded
        /// content reaches anyway (the content root without the finishes) — what loading them per house would save.
        /// Logs/finishes_audit.txt.
        /// </summary>
        [Test]
        public void WriteFinishesReport()
        {
            var styles = GameConfig.Load().Styles;
            var style = styles.Default;
            static IEnumerable<Material> Finishes(StyleGeometry g, System.Func<RoomType, bool> has)
            {
                foreach (var r in g.RoomLooks) if (has(r.Room)) { yield return r.Wall; yield return r.Lower; yield return r.Ceiling; }
                foreach (var f in g.RoomFloors) if (has(f.Room)) yield return f.Material;
            }
            static IEnumerable<Material> Base(StyleGeometry g) => new[] { g.Floor, g.Wall, g.CeilingFinish, g.Trim, g.Panel, g.Column, g.Beam, g.Pipe };
            var looks = styles.AllLooks().ToList();
            var every = Finishes(style.Geometry, _ => true).Concat(looks.SelectMany(l => Finishes(l.Dress(style.Geometry), _ => true))).Where(m => m != null).Distinct().ToList();
            var allFinishes = Reach(every.Cast<Object>());
            // the always-loaded rest: the config's palette lists, the realistic family, the level art's direct fields, humans
            var art = TestAssets.LevelArt;
            var so = new SerializedObject(art);
            var it = so.GetIterator();
            var direct = new List<Object>();
            while (it.NextVisible(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null && it.name != "m_Script") direct.Add(it.objectReferenceValue);
            var rest = Reach(direct.Concat(styles.Building).Concat(styles.Furniture).Concat(styles.Players).Concat(styles.Loot)
                .Append(styles.FamilyOf(style.Geometry.Family)).Append(styles.Kit).Concat(styles.PlayerHumans).Concat(styles.Wardrobe.Where(w => w.Linked != null).Select(w => (Object)w.Linked)));
            var sb = new StringBuilder();
            var a = Size(allFinishes); var onlyF = Size(allFinishes.Where(x => !rest.Contains(x)));
            sb.Append($"every finish ({every.Count} materials): textures {a.tex / 1048576} MB ({a.ntex}); not reached by the always-loaded rest: {onlyF.tex / 1048576} MB ({onlyF.ntex})\n\n");
            sb.Append("house kind: its finishes reach | of them not in the rest\n");
            foreach (var (kind, _, layout) in TestHouses.Kinds(3))
            {
                var g = (styles.LookOf(kind) != null ? styles.LookOf(kind).Dress(style.Geometry) : style.Geometry);
                var types = layout.Rooms.Select(r => r.Type).ToHashSet();
                var used = Finishes(g, types.Contains).Concat(Base(g)).Where(m => m != null).Distinct().Cast<Object>();
                var set = Reach(used);
                var s1 = Size(set); var s2 = Size(set.Where(x => !rest.Contains(x)));
                sb.Append($"{kind,-14} {s1.tex / 1048576,5} MB ({s1.ntex}) | {s2.tex / 1048576,5} MB ({s2.ntex})\n");
            }
            // the furniture's materials: the style family's versions and the house look's surfaces — all of them, against
            // those of the materials and parts on what one house places (plus the shell, players, loot and robots: always)
            var family = styles.FamilyOf(style.Geometry.Family);
            var surfaces = looks.Select(l => l.SurfacesFor(style.Geometry.Family)).Where(x => x != null).Distinct().ToList();
            var allMats = family.Materials.To.Cast<Object>().Concat(family.Wear.SelectMany(w => w.To))
                .Concat(surfaces.SelectMany(x => x.Materials.Select(m => (Object)m.To).Concat(x.Parts.Select(p => (Object)p.To))));
            var allSet = Reach(allMats.Where(o => o != null));
            var am = Size(allSet);
            sb.Append($"\nfurniture materials (family versions + every look's surfaces): {am.tex / 1048576} MB ({am.ntex})\nhouse kind: what its placed things and the shell use\n");
            var always = new HashSet<Material>(styles.Building.Concat(styles.Players).Concat(styles.Loot).Concat(styles.Robots));
            foreach (var (kind, _, layout) in TestHouses.Kinds(3))
            {
                var look = styles.LookOf(kind);
                var set = look != null ? look.SurfacesFor(style.Geometry.Family) : null;
                var parts = new HashSet<(Mesh, Material)>();
                foreach (var k in Stealth.Level.HouseManifest.PropKinds(layout))
                {
                    var prefab = art.Prop(k);
                    if (prefab == null) continue;
                    foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mesh = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                        foreach (var m in r.sharedMaterials) if (m != null) parts.Add((mesh, m));
                    }
                }
                var mats = new HashSet<Material>(always);
                foreach (var (_, m) in parts) mats.Add(m);
                var used = new List<Object>();
                for (int i = 0; i < family.Materials.From.Length; i++)
                    if (mats.Contains(family.Materials.From[i])) used.Add(family.Materials.To[i]);
                if (set != null)
                {
                    foreach (var (mesh, m) in parts) if (set.TryGet(mesh, m, out var sf)) used.Add(sf);
                    foreach (var m in always) if (set.TryGet(null, m, out var sf)) used.Add(sf);
                }
                var u = Size(Reach(used.Where(o => o != null)));
                sb.Append($"{kind,-14} {u.tex / 1048576,5} MB ({u.ntex})\n");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/finishes_audit.txt", sb.ToString());
            Debug.Log("[FinishesAudit]\n" + sb);
        }
    }
}
