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
    [Explicit("writes a report: Logs/content_audit.txt")]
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
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            var parts = new List<(string name, IEnumerable<Object> roots)>
            {
                ("style.Building", styles.Building), ("style.Furniture", styles.Furniture), ("style.Robots", styles.Robots),
                ("style.Players", styles.Players), ("style.Loot", styles.Loot), ("style.Kit (plain)", new Object[] { styles.Kit }),
                ("style.StyleModels", styles.StyleModels.SelectMany(v => v.From.Cast<Object>().Concat(v.To))),
                ("style.PlayerHumans", styles.PlayerHumans), ("style.Wardrobe", styles.Wardrobe.Select(w => (Object)w)),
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
    }
}
