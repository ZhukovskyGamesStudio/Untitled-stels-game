using Stealth.UI;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>The loading screen (<see cref="LoadingScreen"/>): the menu's and the HUD's, built the same.</summary>
    public static class LoadingBuilder
    {
        internal static LoadingScreen Build(UiElements e, Transform parent)
        {
            var root = Stretch(parent, "LoadingScreen");
            var view = root.gameObject.AddComponent<LoadingScreen>();
            view.Group = root.gameObject.AddComponent<CanvasGroup>();
            Img(root, UiPalette.SteelDeep).raycastTarget = true; // nothing under it is clicked
            Img(Stretch(root, "Vignette", -80f), Color.black.A(0.8f), S("Vignette")).raycastTarget = false;
            view.Title = MetalBuilder.Etched(R(root, "Title", Center, Center, new Vector2(0, 30), new Vector2(1000, 70)), "", 44, TextAnchor.MiddleCenter, Face.Caps);
            var foot = new Vector2(0.5f, 0f);
            view.Word = MetalBuilder.Caption(R(root, "Word", foot, foot, new Vector2(-60, 104), new Vector2(600, 26)), L("boot.loading"), 17);
            view.Percent = MetalBuilder.Etched(R(root, "Percent", foot, foot, new Vector2(310, 104), new Vector2(100, 26)), "0%", 17, TextAnchor.MiddleRight, Face.Mono);
            view.Bar = MetalBuilder.MetalBar(root, "Bar", foot, foot, new Vector2(0, 74), new Vector2(720, 24), UiPalette.Amber);
            view.Quit = ButtonIn(e, root, "Quit", L("menu.quit"), 36);
            var quit = (RectTransform)view.Quit.transform;
            quit.anchorMin = quit.anchorMax = quit.pivot = Center;
            quit.anchoredPosition = new Vector2(0, -50);
            quit.sizeDelta = new Vector2(240, 36);
            view.Quit.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return view;
        }
    }
}
