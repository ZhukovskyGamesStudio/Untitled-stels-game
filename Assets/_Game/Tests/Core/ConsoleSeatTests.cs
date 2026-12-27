using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The chairs at the consoles: which is whose, where it is drawn up, and how a body sits down on one.</summary>
    public class ConsoleSeatTests
    {
        static LevelLayout Desk(float yaw, params (PropKind kind, Vector3 at, float yaw)[] chairs)
        {
            var l = new LevelLayout();
            var turn = Quaternion.Euler(0f, yaw, 0f);
            l.Props.Add(new PropPlacement { Kind = PropKind.Terminal, Position = new Vector3(5f, 0f, 7f), RotationY = yaw });
            l.Terminals.Add((0, TerminalKind.Cameras));
            foreach (var (kind, at, y) in chairs) l.Props.Add(new PropPlacement { Kind = kind, Position = new Vector3(5f, 0f, 7f) + turn * at, RotationY = yaw + y });
            return l;
        }

        [Test]
        public void TheNearestChairFacingTheConsoleIsIts()
        {
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                var l = Desk(yaw, (PropKind.Chair, new Vector3(0.3f, 0f, 1.2f), 170f), (PropKind.OperatorChair, new Vector3(0f, 0f, 0.45f), 180f));
                Assert.AreEqual(2, ConsoleSeats.ChairAt(l, 0), $"{yaw}");
                Assert.AreEqual(0, ConsoleSeats.ConsoleOf(l, 2), $"{yaw}");
                Assert.AreEqual(-1, ConsoleSeats.ConsoleOf(l, 1), "one chair to a console");
                var up = Quaternion.Euler(0f, -yaw, 0f) * (ConsoleSeats.UpTo(l.Props[0]) - l.Props[0].Position);
                Assert.Less((up - new Vector3(ConsoleSeats.ToTheKeys, 0f, ConsoleSeats.DrawnUp)).magnitude, 1e-4f, $"{yaw}");
            }
        }

        [Test]
        public void AChairElsewhereIsNobodys()
        {
            foreach (var (kind, at, yaw, why) in new[]
            {
                (PropKind.Chair, new Vector3(0f, 0f, -1f), 0f, "behind it"), (PropKind.Chair, new Vector3(0f, 0f, 0.8f), 0f, "its back to it"),
                (PropKind.Chair, new Vector3(1.4f, 0f, 0.8f), 180f, "at the next desk"), (PropKind.Chair, new Vector3(0f, 0f, 2f), 180f, "across the room"),
                (PropKind.Chair, new Vector3(0f, 3f, 0.8f), 180f, "a floor up"), (PropKind.GuestChair, new Vector3(0f, 0f, 0.8f), 180f, "it has no wheels"),
            })
                Assert.AreEqual(-1, ConsoleSeats.ChairAt(Desk(0f, (kind, at, yaw)), 0), why);
            var map = Desk(0f, (PropKind.Chair, new Vector3(0f, 0f, 0.8f), 180f));
            map.Terminals[0] = (0, TerminalKind.Map);
            Assert.AreEqual(0, ConsoleSeats.ConsoleOf(map, 1), "a map is read from its chair, the hands on the keys");
            map.KioskTerminals.Add(0);
            Assert.AreEqual(-1, ConsoleSeats.ConsoleOf(map, 1), "nor at a kiosk");
        }

        [Test]
        public void MostConsolesInTheHousesHaveAChairToTypeFrom()
        {
            int consoles = 0, chairs = 0;
            foreach (var l in TestHouses.Corpus(TestHouses.CorpusSize))
                foreach (var (prop, kind) in l.Terminals)
                {
                    if (!TerminalRules.HasKeys(kind, l.KioskTerminals.Contains(prop))) continue;
                    consoles++;
                    int chair = ConsoleSeats.ChairAt(l, prop);
                    if (chair < 0) continue;
                    chairs++;
                    Assert.AreEqual(prop, ConsoleSeats.ConsoleOf(l, chair), "and it is no other console's");
                }
            Assert.Greater(consoles, 0);
            Assert.Greater(chairs, consoles / 2, $"{chairs} of {consoles}: the rest stand alone in charging rooms, labs and halls, and are typed at standing");
        }

        // the chair out from the desk (−Z), the person behind it
        static readonly Vector3 s_Chair = new(0f, 0f, 0.8f), s_Keys = new(0f, 0f, 0.5f), s_From = new(-0.1f, 0f, 1.6f);
        static readonly DeskWay s_Way = new(s_From, s_Chair, Vector3.back, s_Keys, DeskSeatRules.SideOf(s_From, s_Chair, Vector3.back));
        const float Dt = 0.01f, Walk = 3.6f;

        [Test]
        public void OneGoesRoundTheChairAndRollsUpWithIt()
        {
            bool sat = false;
            var was = s_Way.At(0f);
            float nearest = float.PositiveInfinity;
            Assert.Less((was - s_From).magnitude, 1e-4f, "from where one stood");
            for (float t = Dt; t < s_Way.Whole + 0.1f; t += Dt)
            {
                var at = s_Way.At(t);
                bool sits = s_Way.Sits(t, back: false);
                Assert.LessOrEqual((at - was).magnitude / Dt, Walk + 0.05f, "at a walk: nobody feels a run");
                Assert.IsTrue(sits || !sat, "once down it stays down");
                if (!sits) nearest = Mathf.Min(nearest, (at - (s_Chair + Vector3.forward * 0.25f)).magnitude);
                sat = sits;
                was = at;
            }
            Assert.IsTrue(sat);
            Assert.Less((was - s_Keys).magnitude, 1e-4f, "at the keyboard");
            Assert.Greater(nearest, 0.2f, "past the backrest, not through it");
        }

        [Test]
        public void FromBesideTheChairOneSitsDownStraight()
        {
            var from = new Vector3(0.7f, 0f, 0.75f);
            var way = new DeskWay(from, s_Chair, Vector3.back, s_Keys, DeskSeatRules.SideOf(from, s_Chair, Vector3.back));
            var was = way.At(0f);
            for (float t = Dt; t < way.Whole; t += Dt)
            {
                var at = way.At(t);
                Assert.LessOrEqual(at.x, from.x + 1e-4f, "not out round it");
                Assert.LessOrEqual((at - was).magnitude / Dt, Walk + 0.05f, "at a walk");
                was = at;
            }
        }

        [Test]
        public void BrokenOffAnywhereOneGoesTheSameWayBack()
        {
            for (float leaves = 0.05f; leaves < s_Way.Whole + 0.2f; leaves += 0.1f)
            {
                float time = 0f, pace = 0f, took = 0f;
                for (float t = 0f; t < leaves; t += Dt) time = DeskSeatRules.Along(time, ref pace, back: false, s_Way.Whole, Dt);
                float most = time + 0.05f;
                var was = s_Way.At(time);
                while (time > 0f)
                {
                    time = DeskSeatRules.Along(time, ref pace, back: true, s_Way.Whole, Dt);
                    Assert.LessOrEqual(time, most, "it turns about at once");
                    var at = s_Way.At(time);
                    Assert.LessOrEqual((at - was).magnitude / Dt, Walk * 1.4f, "hurriedly, not at a run");
                    Assert.Less(at.x, 0.01f, "on the side one came by, never across the chair");
                    was = at;
                    took += Dt;
                    Assert.Less(took, 1.5f);
                }
                Assert.Less((was - s_From).magnitude, 1e-4f, "back where one stood");
            }
        }
    }
}
