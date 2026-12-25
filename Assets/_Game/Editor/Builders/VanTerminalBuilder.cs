using Stealth.UI;
using Stealth.Vehicles;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's terminal of the minibus (see <see cref="VanBuilder"/>): the Bunker's AI behind its tube
    /// (<see cref="CarTerminal"/>: E, the voice) and the amber letters on the tube's glass (<see cref="CarTerminalView"/>).
    /// </summary>
    public static class VanTerminalBuilder
    {
        /// <summary>The tube's canvas, its own units across: the letters' sizes below are in them.</summary>
        const float Across = 300f;

        /// <summary>
        /// The terminal at the middle of its tube's glass (<paramref name="glass"/>, facing the walkway, Unity's −x), the picture
        /// this big, metres. Under the body, not the model: a mirrored model would mirror the letters (Car moves it over by itself).
        /// </summary>
        internal static CarTerminal Build(Car car, Transform body, Vector3 glass, Vector2 size)
        {
            var root = Child(body, "Terminal", glass);
            root.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            var terminal = root.AddComponent<CarTerminal>();
            terminal.Car = car;
            var voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.loop = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 1.5f;
            voice.maxDistance = 11f; // (heard at the open doors, not across the hall)
            voice.dopplerLevel = 0f;
            terminal.Voice = voice;

            var tube = new GameObject("Tube", typeof(RectTransform));
            tube.transform.SetParent(root.transform, false);
            tube.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            tube.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)tube.transform;
            float high = Across * size.y / size.x;
            rt.sizeDelta = new Vector2(Across, high);
            rt.localScale = Vector3.one * (size.x / Across);
            var view = tube.AddComponent<CarTerminalView>();
            view.Terminal = terminal;
            var line = Ink(R(rt, "Line", TopLeft, TopLeft, new Vector2(16, -14), new Vector2(Across - 32, high - 62)), "", 23, TextAnchor.UpperLeft, Face.Mono, UiPalette.Amber);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.verticalOverflow = VerticalWrapMode.Truncate;
            view.Line = line;
            // the tank along the bottom: the drop, the numbers, the bar
            var drop = Img(R(rt, "FuelIcon", BottomLeft, BottomLeft, new Vector2(16, 13), new Vector2(24, 24)), UiPalette.Amber, HudBuilder.Icon("ret_fuel"));
            drop.preserveAspect = true;
            view.Fuel = Ink(R(rt, "Fuel", BottomLeft, BottomLeft, new Vector2(46, 12), new Vector2(96, 26)), "0", 22, TextAnchor.MiddleLeft, Face.Mono, UiPalette.Amber);
            view.Fuel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var well = R(rt, "Bar", BottomLeft, BottomLeft, new Vector2(150, 18), new Vector2(Across - 150 - 16, 14));
            Img(well, UiPalette.AmberDim);
            view.FuelBar = Img(Stretch(well, "Fill"), UiPalette.Amber);
            SetLayerRecursive(tube, Level.LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
            return terminal;
        }
    }
}
