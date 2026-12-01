using System.IO;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Close looks at single furniture prefabs as an office house dresses them (models of the style, scans, surfaces):
    /// front, three quarters from above and behind → Logs/props/&lt;Prefab&gt;_&lt;k&gt;.png. For checking what a model shows
    /// a player (baked-in things, one-sided leaves, doors). In batch with graphics:
    /// <c>-executeMethod Stealth.EditorTools.PropSheet.Batch -props Desk,Plant</c>.
    /// </summary>
    public static class PropSheet
    {
        public static void Render(string[] props)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = GameConfig.Load().Styles;
            var style = config.Default;
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "props");
            Directory.CreateDirectory(dir);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.36f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.6f;
            fill.transform.rotation = Quaternion.Euler(30f, -30f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.12f, 0.13f);
            cam.nearClipPlane = 0.02f;
            const int w = 900, h = 700;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 3f;
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paint.SetColor("_BaseColor", new Color(0.5f, 0.49f, 0.46f));
            floor.GetComponent<Renderer>().sharedMaterial = paint;

            foreach (var p in props)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{p}.prefab");
                if (prefab == null) { Debug.LogWarning($"[PropSheet] no {p}"); continue; }
                var go = Object.Instantiate(prefab);
                foreach (var v in go.GetComponentsInChildren<PropVariants>(true)) v.Dress(7);
                SurfaceSheet.Dress(go, config, style, config.LookOf(HouseKind.Office), true);
                foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
                var b = Bounds(go);
                float r = Mathf.Max(b.extents.magnitude, 0.3f);
                var views = new[] { new Vector3(0.15f, 0.25f, 1f), new Vector3(0.8f, 0.9f, 0.7f), new Vector3(-0.6f, 0.35f, -1f), new Vector3(-0.9f, 0.5f, 0.5f) };
                for (int k = 0; k < views.Length; k++)
                {
                    cam.fieldOfView = 40f;
                    cam.transform.position = b.center + views[k].normalized * r * 2.9f;
                    cam.transform.LookAt(b.center);
                    cam.Render();
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(dir, $"{p}_{k}.png"), tex.EncodeToPNG());
                }
                Object.DestroyImmediate(go);
            }
            Debug.Log("[PropSheet] pictures in Logs/props");
        }

        static Bounds Bounds(GameObject go)
        {
            Bounds b = default;
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>For the command line (with graphics): <c>-props A,B,C</c>.</summary>
        public static void Batch()
        {
            try
            {
                var args = System.Environment.GetCommandLineArgs();
                int i = System.Array.IndexOf(args, "-props");
                Render(i >= 0 && i + 1 < args.Length ? args[i + 1].Split(',') : new[] { "Desk" });
                EditorApplication.Exit(0);
            }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
