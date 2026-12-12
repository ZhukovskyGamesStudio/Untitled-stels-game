using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What every piece of furniture is made of and how big it is, as an office house dresses it (models of the style, scans)
    /// → Logs/size_audit.csv: its size (width × depth × height, what shows), its footprint in the furnisher, the people's
    /// height, the moving parts it has (Items.Storage) and the parts whose names say they are loose things (keys, books…).
    /// In batch: <c>-executeMethod Stealth.EditorTools.SizeAudit.Batch</c> (no graphics needed).
    /// </summary>
    public static class SizeAudit
    {
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = GameConfig.Load().Styles;
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            var sb = new StringBuilder("kind,prefab,w,d,h,foot_w,foot_d,opens,moving,parts\n");
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab);
                foreach (var v in go.GetComponentsInChildren<PropVariants>(true)) v.Dress(7);
                SurfaceSheet.Dress(go, config, config.Default, config.LookOf(HouseKind.Office), false);
                var b = Bounds(go);
                var foot = PropFootprints.FootprintOf(kind);
                bool opens = go.GetComponentInChildren<Items.Storage>(true) != null;
                var names = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).Select(r => r.name).Distinct().ToArray();
                int moving = names.Count(n => n.StartsWith("BodyDoor") || n.StartsWith("BodyDrawer"));
                sb.Append($"{kind},{prefab.name},{b.size.x:0.00},{b.size.z:0.00},{b.size.y:0.00},{foot.width:0.00},{foot.height:0.00},{(opens ? 1 : 0)},{moving},{string.Join(" ", names)}\n");
                Object.DestroyImmediate(go);
            }
            foreach (var guid in AssetDatabase.FindAssets("HumanRig_ t:Prefab", new[] { "Assets/_Game/Prefabs/Player" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var go = Object.Instantiate(prefab);
                var b = Bounds(go);
                sb.Append($"#human,{prefab.name},{b.size.x:0.00},{b.size.z:0.00},{b.size.y:0.00},,,,,\n");
                Object.DestroyImmediate(go);
            }
            var path = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "size_audit.csv");
            File.WriteAllText(path, sb.ToString());
            Debug.Log("[SizeAudit] " + path);
        }

        static Bounds Bounds(GameObject go)
        {
            Bounds b = default;
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        public static void Batch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
