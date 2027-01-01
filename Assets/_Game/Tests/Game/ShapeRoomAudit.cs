using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>How many models with maps of their own a house shows (<see cref="ShapeLibrary"/> keeps room for them): by hand.</summary>
    public class ShapeRoomAudit
    {
        /// <summary>Every kind of house over its sizes, as built and dressed: the slices its renderers show, the widest first.</summary>
        [Test, Explicit("a report"), Category("Report"), Timeout(600_000)]
        public void HowManyModelsWithMapsHousesShow()
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // (the styles let go with Destroy, as in play)
            var rows = new List<(int shown, string house)>();
            var ever = new Dictionary<HouseKind, HashSet<int>>();
            try
            {
                VisualStyles.Apply(VisualStyles.Config.Default);
                int outside = ShapeMaps.SlicesInUse();
                var houses = new List<(HouseKind kind, LevelLayout layout)> { (HouseKind.Office, LevelGenerator.Generate(183781009, 0)), (HouseKind.Business, LevelGenerator.Generate(1730206787, 0)) };
                foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
                    if (kind != HouseKind.TestRooms)
                        for (int n = 0; n < (kind is HouseKind.Garage or HouseKind.Apartments or HouseKind.Warehouse ? 2 : 4); n++) houses.Add((kind, LevelGenerator.Generate(HouseKinds.SeedOf(kind, 2 * n, 1000 + 77 * n), 2 * n)));
                foreach (var (kind, layout) in houses)
                {
                    ActiveLevel.Load(layout, TestAssets.LevelArt);
                    VisualStyles.Reapply();
                    ShapeMaps.Prune();
                    var shown = ShapeMaps.ShownSlices();
                    if (!ever.TryGetValue(kind, out var all)) ever[kind] = all = new HashSet<int>();
                    all.UnionWith(shown);
                    rows.Add((shown.Count, $"{kind} seed {layout.Seed}, {layout.Rooms.Count} rooms"));
                    ActiveLevel.Clear();
                }
                TestContext.WriteLine($"{VisualStyles.Config.Shapes.Models.Length} models have maps; {outside} shown with no house");
                foreach (var (shown, house) in rows.OrderByDescending(r => r.shown)) TestContext.WriteLine($"{shown}: {house}");
                TestContext.WriteLine("of a kind, over its houses here: " + string.Join(", ", ever.Select(e => $"{e.Key} {e.Value.Count}")));
            }
            finally
            {
                ActiveLevel.Clear();
                VisualStyles.Restore();
                ShapeMaps.Prune();
                // (a style paints the material assets themselves: nothing of that is saved when the editor quits)
                foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) UnityEditor.EditorUtility.ClearDirty(m);
            }
        }
    }
}
