using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's code safes (see <see cref="AssetBuilder"/>): BuildSafeKeypad, BuildCodeNote.
    /// </summary>
    public static class CodeSafesBuilder
    {
        // the keypad on the safe's door, in its own space: its origin on the door's face at the dial's middle, +Z out of the door
        const float KeyPitch = 0.06f, KeyTopRow = 0.02f, KeyScreenY = 0.085f, KeyPlateTop = 0.12f;
        /// <summary>The keypad plate's foot under its origin, metres (FittingsBuilder rests a hatch lock's keypad on it).</summary>
        internal const float KeyPlateBottom = -0.195f;

        const float KeyFace = 0.012f; // the plate's thickness: the keys stand on it

        /// <summary>
        /// A code safe's keypad (<see cref="SafeKeypad"/>) in the dial's place on the safe's door, hidden: <see cref="SafeBox.SetCode"/>
        /// shows it on the safes that take a code. A steel plate over the dial's place (clear of the lever under it and the
        /// three lamps over it), a little dark screen at its top, three by four lift-like push buttons — 1 2 3 / 4 5 6 / 7 8 9 /
        /// · 0 enter (letters A … J the same way) — their symbols printed on a world-space canvas (WorldText layer) and set by
        /// the safe. It rides on the door (child of BodyDoor0): it swings open with it.
        /// </summary>
        internal static SafeKeypad BuildSafeKeypad(GameObject safe, SafeBox box)
        {
            var door = safe.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BodyDoor0");
            // the dial's middle on the door's face (the knob stands out of the face: its back is on it)
            var mid = new Vector3(0.04f, 0.64f, 0.352f);
            var knob = safe.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name.StartsWith("BodyDial") && f.sharedMesh != null);
            if (knob != null)
            {
                var b = MeshWorldBounds(knob);
                mid = safe.transform.InverseTransformPoint(new Vector3(b.center.x, b.center.y, b.min.z));
            }
            var keypad = BuildKeypad(safe.transform.TransformPoint(mid), safe.transform.rotation, box);
            var pad = keypad.gameObject;
            pad.transform.SetParent(door != null ? door : safe.transform, true);
            pad.SetActive(false);
            return keypad;
        }

        /// <summary>A keypad (<see cref="SafeKeypad"/>) at this pose in the world, its face to its +Z (a safe's, or a lock of the conspiracy hatch: <paramref name="box"/> null).</summary>
        internal static SafeKeypad BuildKeypad(Vector3 position, Quaternion rotation, SafeBox box)
        {
            var pad = new GameObject("CodePad");
            pad.transform.SetPositionAndRotation(position, rotation);
            ChamferBox(pad.transform, "Plate", new Vector3(0f, (KeyPlateBottom + KeyPlateTop) / 2f, KeyFace / 2f),
                new Vector3(0.2f, KeyPlateTop - KeyPlateBottom, KeyFace), M("PropAccent"), 0.003f);
            ChamferBox(pad.transform, "Screen", new Vector3(0f, KeyScreenY, KeyFace + 0.002f), new Vector3(0.15f, 0.045f, 0.004f), M("ApplianceDisplay"), 0.0015f);
            var keypad = pad.AddComponent<SafeKeypad>();

            // the printing: one canvas over the whole keypad, facing out of the door (a canvas shows its −Z side), just
            // over the buttons' faces; its x runs the other way from the pad's (turned round)
            var face = new GameObject("Face", typeof(RectTransform));
            face.transform.SetParent(pad.transform, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 6f;
            var rt = (RectTransform)face.transform;
            rt.sizeDelta = new Vector2(220f, 360f);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = new Vector3(0f, 0f, KeyFace + 0.0155f);
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Vector2 OnCanvas(Vector2 p) => new(-p.x * 1000f, p.y * 1000f);

            var keys = new List<SafeKey>();
            var glyphs = new Text[CodeLock.Symbols];
            for (int k = 0; k <= CodeLock.Enter; k++)
            {
                // seen from the front, left to right (the pad's +X is the viewer's left), top to bottom; 0 and enter on the last row
                var (col, row) = k < 9 ? (k % 3, k / 3) : k == 9 ? (1, 3) : (2, 3);
                var at = new Vector2((1 - col) * KeyPitch, KeyTopRow - row * KeyPitch);
                var b = Model("lift_button");
                b.name = $"Key{k}";
                b.transform.SetParent(pad.transform, false);
                b.transform.localPosition = new Vector3(at.x, at.y, KeyFace);
                LevelPrefabBuilder.PaintLiftButton(b);
                var key = b.AddComponent<SafeKey>();
                key.Key = k;
                key.Safe = box;
                key.Lamp = Parts(b, "Eye").FirstOrDefault();
                key.Cap = Parts(b, "Body").First().transform;
                keys.Add(key);
                var label = R(rt, k < CodeLock.Symbols ? $"Glyph{k}" : "Enter", UIBuilder.Center, UIBuilder.Center, OnCanvas(at), new Vector2(30f, 30f));
                if (k < CodeLock.Symbols)
                {
                    var t = Ink(label, CodeLock.Glyph(CodeAlphabet.Digits, k).ToString(), 20, TextAnchor.MiddleCenter, Face.Bold);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    glyphs[k] = t;
                }
                else
                {
                    var t = Ink(label, L("safe.key_enter"), 8, TextAnchor.MiddleCenter, Face.Caps);
                    t.resizeTextForBestFit = true;
                    t.resizeTextMinSize = 4;
                    t.resizeTextMaxSize = 8;
                }
            }
            var screen = Ink(R(rt, "Screen", UIBuilder.Center, UIBuilder.Center, OnCanvas(new Vector2(0f, KeyScreenY)), new Vector2(140f, 40f)), "_ _ _", 26,
                TextAnchor.MiddleCenter, Face.Mono, UiPalette.Caution);
            screen.horizontalOverflow = HorizontalWrapMode.Overflow;
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
            keypad.Keys = keys.ToArray();
            keypad.Glyphs = glyphs;
            keypad.Screen = screen;
            return keypad;
        }

        /// <summary>A mesh's bounds in the world (from its own vertices' box: also before the renderer has bounds).</summary>
        static Bounds MeshWorldBounds(MeshFilter mf)
        {
            var m = mf.sharedMesh.bounds;
            var b = new Bounds(mf.transform.TransformPoint(m.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                b.Encapsulate(mf.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return b;
        }

        /// <summary>
        /// A code safe's note (<see cref="CodeNote"/>): a yellow sticky note 10 × 10 cm lying flat, the code written on it by
        /// hand in blue ink (Caveat) on a world-space canvas lying on its face — read from its −Z side, its top towards +Z.
        /// No collider: nothing takes it, nothing bumps into it.
        /// </summary>
        internal static GameObject BuildCodeNote()
        {
            var go = new GameObject("CodeNote");
            const float side = 0.1f, thick = 0.0012f;
            var paper = Mat("Props", "StickyNote", UiPalette.NoteYellow, smoothness: 0.08f);
            ChamferBox(go.transform, "Paper", new Vector3(0f, thick / 2f, 0f), new Vector3(side, thick, side), paper, 0.0004f);
            var note = go.AddComponent<CodeNote>();
            var face = new GameObject("Face", typeof(RectTransform));
            face.transform.SetParent(go.transform, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.sizeDelta = new Vector2(side * 1000f - 8f, side * 1000f - 8f);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = new Vector3(0f, thick + 0.0004f, 0f);
            rt.localRotation = Quaternion.Euler(90f, 0f, 0f); // lying face up, its top towards +Z
            var text = Ink(R(rt, "Code", UIBuilder.Center, UIBuilder.Center, new Vector2(0f, 2f), new Vector2(88f, 64f)), "000", 46, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Pen);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            note.Label = text;
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
            return go;
        }
    }
}
