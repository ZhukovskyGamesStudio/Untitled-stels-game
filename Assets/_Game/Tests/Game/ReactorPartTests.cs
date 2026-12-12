using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The reactor's parts (M11, Docs/Metaprogression.md): a unique 4 x 4 thing that keeps its number, heavy to carry and
    /// worth little burned; the courier waits only under a later house than the one the part lay in, by a plain wall of the
    /// hall other than the stall's.
    /// </summary>
    public class ReactorPartTests
    {
        [Test]
        public void APartIsAFourByFourSquareThatKeepsItsNumberAndBurnsForLittle()
        {
            var cells = ItemCatalog.Shapes[ItemCatalog.Reactor].Cells;
            Assert.AreEqual(16, cells.Length);
            Assert.AreEqual(new Vector2Int(3, 3), new Vector2Int(cells.Max(c => c.x), cells.Max(c => c.y)), "a 4 x 4 square");
            for (byte part = 0; part < 3; part++)
                Assert.AreEqual(part, ItemCatalog.FreshColor(ItemCatalog.Reactor, part), "its colour byte is its number");
            Assert.IsFalse(ItemCatalog.Unburnable(ItemCatalog.Reactor), "it may be burned");
            int value = ItemCatalog.Value(ItemCatalog.Reactor, 0);
            Assert.Greater(value, 0);
            Assert.Less(value, ItemCatalog.Value(ItemCatalog.Canister, 0), "worth less than a canister of fuel");
            Assert.Less(value, ItemCatalog.Value(3, 2), "and less than a blue loot piece of four cells");
            Assert.Less(new MetaSettings().PartCarrySpeed, 1f, "slow to carry");
        }

        [Test]
        public void TheCourierWaitsOnlyUnderAHouseAfterTheOneThePartLayIn()
        {
            Assert.IsFalse(MetaRules.CourierHere(-1, 5), "no part about: nobody waits");
            Assert.IsFalse(MetaRules.CourierHere(3, 3), "not under the house it lay in: it must ride the car");
            Assert.IsFalse(MetaRules.CourierHere(3, 2));
            Assert.IsTrue(MetaRules.CourierHere(3, 4));
            Assert.IsTrue(MetaRules.CourierHere(3, 7), "under any later house");
        }

        [Test]
        public void TheCourierStandsByAnotherPlainWallThanTheStallFacingIntoTheHall()
        {
            Assert.IsFalse(SewerPlan.Make(7, RunMap.StartDepth).HasCourier, "not in the camp's sewer");
            for (int seed = 1; seed <= 30; seed++)
            {
                var p = SewerPlan.Make(seed, seed % 4);
                Assert.IsTrue(p.HasCourier, $"seed {seed}: a courier's place in every sewer under a house");
                var local = p.Courier.position - new Vector3(p.HubX, 0f, 0f);
                var face = p.Courier.rotation * Vector3.forward;
                var wall = local - face * SewerPlan.CourierOff;
                var edge = p.Hall.Edges.FirstOrDefault(e => e.Kind == HallSide.Wall
                    && Vector3.Distance(e.Frame.position - new Vector3(e.Out.x, 0f, e.Out.y) * SewerHall.Wall, wall) < 0.01f);
                Assert.AreEqual(HallSide.Wall, edge.Kind, $"seed {seed}: by a wall's inner face");
                Assert.Greater(Vector3.Dot(face, -new Vector3(edge.Out.x, 0f, edge.Out.y)), 0.99f, $"seed {seed}: faces into the hall");
                if (p.HasStall) Assert.Greater(Vector3.Distance(p.Stall.position, p.Courier.position), 2f, $"seed {seed}: not at the stall");
            }
        }

        [Test]
        public void TheCourierIsTheSamePersonEverywhereAndNotAResident()
        {
            var a = HumanLookRules.Save(ReactorCourier.Look());
            Assert.AreEqual(a, HumanLookRules.Save(ReactorCourier.Look()));
            for (int i = 0; i < 12; i++) Assert.AreNotEqual(a, HumanLookRules.Save(CampResidentRules.LookOf(i)));
        }
    }
}
