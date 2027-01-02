using NUnit.Framework;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The character creator's page (Menu.prefab) against the rules it shows: a slider of the page is the look's parameter of the same place.</summary>
    public class LookPageTests
    {
        [Test]
        public void EverySliderOfThePageIsItsParameter()
        {
            var menu = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/Menu.prefab").GetComponent<UI.GameMenu>();
            Assert.AreEqual(HumanLookRules.EditorSliders.Length, menu.LookSliders.Length, "REBUILD_UI=1 after a change of the sliders");
            for (int i = 0; i < menu.LookSliders.Length; i++)
            {
                var (min, max) = HumanLookRules.Range(HumanLookRules.EditorSliders[i]);
                Assert.AreEqual((min, max), (menu.LookSliders[i].minValue, menu.LookSliders[i].maxValue), HumanLookRules.EditorKeys[i]);
            }
        }
    }
}
