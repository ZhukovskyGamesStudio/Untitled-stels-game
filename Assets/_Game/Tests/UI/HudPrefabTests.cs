using NUnit.Framework;
using Stealth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Tests
{
    /// <summary>The HUD prefab as built: what fades must not switch off the buttons under it.</summary>
    public class HudPrefabTests
    {
        [Test]
        public void TheCheatPanelsButtonsCanBeClicked()
        {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/HUD.prefab");
            var panel = hud.GetComponentInChildren<CheatPanel>(true);
            Assert.IsNotNull(panel);
            var buttons = panel.GetComponentsInChildren<Button>(true);
            Assert.IsNotEmpty(buttons, "the panel has buttons (or their template)");
            for (var t = panel.transform; t != null; t = t.parent)
            {
                if (!t.TryGetComponent<CanvasGroup>(out var g)) continue;
                Assert.IsTrue(g.interactable, $"{t.name}: a CanvasGroup that is not interactable turns the buttons under it off");
                Assert.IsTrue(g.blocksRaycasts, $"{t.name}: a CanvasGroup that lets raycasts through makes the buttons under it unclickable");
                if (g.ignoreParentGroups) break;
            }
        }
    

        /// <summary>
        /// A button nothing can hit is dead: its target graphic (or something under it) must take raycasts — the camp stands'
        /// cards had paper built by <c>Img</c> (raycasts off) and no click reached them (2026-12-12).
        /// </summary>
        [Test]
        public void EveryButtonOfTheUiPrefabsHasSomethingToClick()
        {
            foreach (var name in new[] { "HUD", "Inventory", "Menu", "StashBoard", "DriveReport", "DriveScreen" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/UI/{name}.prefab");
                if (prefab == null) continue;
                foreach (var b in prefab.GetComponentsInChildren<Button>(true))
                {
                    bool hit = false;
                    foreach (var g in b.GetComponentsInChildren<Graphic>(true)) hit |= g.raycastTarget;
                    Assert.IsTrue(hit, $"{name}: {Path(b.transform)} — no graphic of the button takes raycasts");
                }
            }
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
