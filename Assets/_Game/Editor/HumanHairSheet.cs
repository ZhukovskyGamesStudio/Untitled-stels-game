using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Player;
using Stealth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// A few hairstyles looked at closely, and what they cost — to lay an old build of the hair beside a new one. A row for each of
    /// HAIR_STYLES ("messy,curls,messy+beard" by default; "+beard" — with the full beard), a column for each view: the front, three quarters,
    /// the side, the back, three quarters under one ceiling lamp in a dark room, and a head as small as four metres off (enlarged)
    /// → Logs/look/hair_close_&lt;TAG&gt;.png. The log (and Logs/look/hair_cost_&lt;TAG&gt;.txt) says for each how many triangles its hair has and how much
    /// longer a picture of it takes than one of the same head without hair: a head filling a 1440-line screen, two metres and five metres off.
    /// Menu Stealth → Human Hair Close Up, or Tools/human_look.sh close.
    /// </summary>
    public static class HumanHairSheet
    {
        const int Tile = 640, Small = 60;
        static readonly float[] s_Yaws = { 0f, 38f, 90f, 180f, 38f, 38f };
        static string Setting(string name, string otherwise) => System.Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : otherwise;

        [MenuItem("Stealth/Human Hair Close Up")]
        public static void Render()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            var stage = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HumanLookStage>("Assets/_Game/Prefabs/UI/LookStage.prefab"));
            var own = stage.GetComponentsInChildren<Light>();
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.position = new Vector3(0.5f, 2.7f, 0.7f);
            (lamp.type, lamp.range, lamp.intensity, lamp.color, lamp.shadows) = (LightType.Point, 7f, 5f, new Color(1f, 0.93f, 0.82f), LightShadows.Soft);
            void Night(bool on)
            {
                foreach (var light in own) light.enabled = !on;
                lamp.enabled = on;
                RenderSettings.ambientLight = on ? new Color(0.06f, 0.06f, 0.065f) : new Color(0.42f, 0.42f, 0.44f);
            }

            var old = stage.Camera.targetTexture;
            var rt = new RenderTexture(Tile, Tile, 24, RenderTextureFormat.ARGB32) { antiAliasing = old != null ? Mathf.Max(1, old.antiAliasing) : 1 };
            var screen = new RenderTexture(2560, 1440, 24, RenderTextureFormat.ARGB32);
            var styles = Setting("HAIR_STYLES", "messy,curls,messy+beard").Split(',');
            byte tone = byte.Parse(Setting("HAIR_TONE", "3"));
            var sheet = new Texture2D(Tile * s_Yaws.Length, Tile * styles.Length, TextureFormat.RGB24, false);
            var far = new Texture2D(Small, Small, TextureFormat.RGB24, false);
            var cost = new List<string> { "style | triangles | ms a head: filling the screen | at 2 m | at 5 m" };
            for (int s = 0; s < styles.Length; s++)
            {
                var look = Look(styles[s], tone);
                int y = (styles.Length - 1 - s) * Tile;
                stage.Camera.targetTexture = rt;
                for (int i = 0; i < s_Yaws.Length; i++)
                {
                    Night(i == 4);
                    HumanLookSheet.Head(stage, Department.Backend, look, s_Yaws[i]);
                    if (i == s_Yaws.Length - 1) stage.Camera.fieldOfView = Wide(stage.Camera.fieldOfView, (float)Tile / Small);
                    stage.Camera.Render();
                    RenderTexture.active = rt;
                    if (i < s_Yaws.Length - 1) sheet.ReadPixels(new Rect(0, 0, Tile, Tile), i * Tile, y);
                    else
                    {
                        far.ReadPixels(new Rect((Tile - Small) / 2, (Tile - Small) / 2, Small, Small), 0, 0);
                        for (int v = 0; v < Tile; v++)
                        for (int u = 0; u < Tile; u++)
                            sheet.SetPixel(i * Tile + u, y + v, far.GetPixel(u * Small / Tile, v * Small / Tile));
                    }
                    RenderTexture.active = null;
                }
                stage.Camera.targetTexture = screen;
                Night(true);
                var rig = HumanLookSheet.Head(stage, Department.Backend, look, 38f);
                var hair = rig.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && WardrobeRules.PartOf(r.gameObject.name) == "Hair").ToArray();
                float near = stage.Camera.fieldOfView;
                // (how much the near view shows of what stands where the head does; the game's own field of view is 75° up and down)
                float shows = 2f * Vector3.Distance(stage.Camera.transform.position, hair[0].bounds.center) * Mathf.Tan(near * 0.5f * Mathf.Deg2Rad);
                var took = new[] { near, Of(near, 2f, shows), Of(near, 5f, shows) }.Select(view => { stage.Camera.fieldOfView = view; return Longer(stage.Camera, screen, hair); });
                cost.Add($"{styles[s]} | {hair.Sum(r => r.sharedMesh.triangles.Length / 3)} | " + string.Join(" | ", took.Select(t => t.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture))));
            }
            sheet.Apply();
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "look"), tag = Setting("TAG", "now");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"hair_close_{tag}.png"), sheet.EncodeToPNG());
            File.WriteAllLines(Path.Combine(dir, $"hair_cost_{tag}.txt"), cost);
            stage.Camera.targetTexture = old;
            Object.DestroyImmediate(stage.gameObject);
            Object.DestroyImmediate(lamp.gameObject);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(screen);
            Debug.Log($"[LookSheet] {string.Join("\n[LookSheet] ", cost)}\n[LookSheet] -> Logs/look/hair_close_{tag}.png");
        }

        static HumanLook Look(string style, byte tone)
        {
            var parts = style.Split('+');
            int hair = System.Array.IndexOf(HumanLookRules.HairStyles, parts[0]);
            if (hair < 0) throw new System.ArgumentException($"no such hairstyle: {parts[0]}");
            var wear = new byte[HumanLookRules.WearSlots.Length];
            wear[System.Array.IndexOf(HumanLookRules.WearSlots, "head")] = wear[System.Array.IndexOf(HumanLookRules.WearSlots, "eyes")] = 1;   // ("" — none)
            wear[HumanLookRules.Beard] = (byte)(1 + System.Array.IndexOf(HumanLookRules.WearItems[HumanLookRules.Beard], parts.Length > 1 ? parts[1] : ""));
            return new HumanLook { Custom = true, Hair = (byte)(hair + 1), HairTone = tone, Brow = 1, Wear = wear };
        }

        /// <summary>The view in which a head is `times` smaller.</summary>
        static float Wide(float view, float times) => 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(view * 0.5f * Mathf.Deg2Rad) * times);

        /// <summary>The view in which a head is as large as the game shows it so many metres off.</summary>
        static float Of(float near, float metres, float shows) => Wide(near, metres * 2f * Mathf.Tan(37.5f * Mathf.Deg2Rad) / shows);

        /// <summary>How much longer the camera's picture takes with these than without, milliseconds: the middle difference of many pairs of pictures,
        /// one right after the other (the card's clock wanders), each waited for
        /// (several in a row would hide the card's share behind the processor's). It repeats to 0.07 ms close up; a head far off costs less than it wanders.</summary>
        internal static float Longer(Camera camera, RenderTexture to, SkinnedMeshRenderer[] hair)
        {
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            var clock = new System.Diagnostics.Stopwatch();
            double Took(bool bald)
            {
                foreach (var r in hair) r.forceRenderingOff = bald;
                clock.Restart();
                camera.Render();
                RenderTexture.active = to;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);   // (waits for the graphics card)
                RenderTexture.active = null;
                return clock.Elapsed.TotalMilliseconds;
            }
            var longer = new List<double>();
            for (int i = 0; i < 420; i++)
            {
                double with = i % 2 == 0 ? Took(false) : 0, bald = Took(true);
                if (i % 2 != 0) with = Took(false);
                if (i >= 20) longer.Add(with - bald);
            }
            foreach (var r in hair) r.forceRenderingOff = false;
            Object.DestroyImmediate(pixel);
            longer.Sort();
            return (float)longer[longer.Count / 2];
        }

        public static void Batch()
        {
            int code = 0;
            try { Render(); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }
    }
}
