using System.Linq;
using NUnit.Framework;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A pool drawn over what shares its parent (the backpack's pictures over its cells).</summary>
    public class UiPoolTests
    {
        [Test]
        public void APoolOnTopStaysOnTopInItsOrderWhateverIsAddedUnderIt()
        {
            var root = new GameObject("Layer");
            var prefab = new GameObject("Element");
            try
            {
                var cells = new UiPool<Transform>(prefab.transform, root.transform);
                var icons = new UiPool<Transform>(prefab.transform, root.transform);
                void Draw(int cellCount, int iconCount)
                {
                    cells.Begin();
                    icons.Begin();
                    for (int i = 0; i < Mathf.Max(cellCount, iconCount); i++)
                    {
                        if (i < cellCount) cells.Next().name = "cell";
                        if (i < iconCount) icons.Next().name = $"icon{i}";
                    }
                    cells.End();
                    icons.EndOnTop();
                    var shown = Enumerable.Range(0, root.transform.childCount).Select(root.transform.GetChild).Where(t => t.gameObject.activeSelf).Select(t => t.name).ToArray();
                    CollectionAssert.AreEqual(Enumerable.Repeat("cell", cellCount).Concat(Enumerable.Range(0, iconCount).Select(i => $"icon{i}")).ToArray(), shown);
                }
                Draw(4, 2);
                Draw(4, 2);
                Draw(9, 1); // new cells come in over the pictures
                Draw(2, 5);
                Draw(12, 6);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(prefab);
            }
        }
    }
}
