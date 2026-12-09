using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The camp's chief (<see cref="CampChief"/>, <see cref="CampChiefRules"/>, <see cref="MetaRules.ChiefErrand"/>): he
    /// gives the camp's nearest goal not reached, the errand is done once its counter gets there, he calls one player or
    /// several, asks about the first sortie only before it, stands by the HR tent off everyone's way, and is himself.
    /// </summary>
    public class CampChiefTests
    {
        [Test]
        public void AFreshCampsErrandIsToExploreADistrictThenTheNearestGoalLeft()
        {
            var s = new MetaSettings();
            var camp = new MetaProgress();
            Assert.AreEqual(((int)CampBuilding.Hr, 1), MetaRules.ChiefErrand(camp, s), "nothing done: every goal as far — the first, a house");
            camp.Set(CampBuilding.Hr, 1);
            camp.Set(CampBuilding.Storehouse, 40); // 40 of 50: a fifth left, HR's 1 of 3 — the whole step left
            Assert.AreEqual(((int)CampBuilding.Storehouse, 50), MetaRules.ChiefErrand(camp, s));
            camp.Set(CampBuilding.Storehouse, 50); // level 1: 50 → 150 is its next step, all of it left
            camp.Set(CampBuilding.Hr, 2);           // 2 of 3 (step 1 → 3): half left
            Assert.AreEqual(((int)CampBuilding.Hr, 3), MetaRules.ChiefErrand(camp, s));
            foreach (CampBuilding b in System.Enum.GetValues(typeof(CampBuilding)))
                camp.Set(b, MetaRules.CountFor(b, MetaRules.MaxLevel(b, s), s));
            Assert.AreEqual((-1, 0), MetaRules.ChiefErrand(camp, s), "all built: no errand");
        }

        [Test]
        public void AnErrandIsDoneOnceItsCounterGetsThere()
        {
            var camp = new MetaProgress();
            Assert.IsTrue(MetaRules.ErrandDone(camp, -1, 0), "none: nothing to wait for");
            Assert.IsFalse(MetaRules.ErrandDone(camp, (int)CampBuilding.Hr, 1));
            camp.HouseCleared();
            Assert.IsTrue(MetaRules.ErrandDone(camp, (int)CampBuilding.Hr, 1));
            Assert.IsFalse(MetaRules.ErrandDone(camp, (int)CampBuilding.Storehouse, 50));
        }

        [Test]
        public void TheErrandsLineCountsUpToItsTargetInEveryLanguage()
        {
            foreach (CampBuilding b in System.Enum.GetValues(typeof(CampBuilding)))
            {
                Assert.IsTrue(Loc.Has(MetaRules.ErrandKey(b)), b.ToString());
                StringAssert.EndsWith("0/1", ObjectiveRules.Errand((int)b, 0, 1));
                StringAssert.EndsWith("3/3", ObjectiveRules.Errand((int)b, 5, 3), "no further than the target");
            }
            Assert.IsNull(ObjectiveRules.Errand(-1, 0, 1));
        }

        [Test]
        public void HeCallsOnePlayerOrSeveralAndAsksAboutTheFirstSortieOnlyBeforeIt()
        {
            var keys = Enumerable.Range(0, 12).Select(n => CampChiefRules.CallKey(n, true)).ToList();
            Assert.AreEqual(6, keys.Count(k => k == "chief.call.first"), "before the first sortie: every other call");
            Assert.Greater(keys.Distinct().Count(), 3, "and the others take turns");
            Assert.IsFalse(Enumerable.Range(0, 12).Any(n => CampChiefRules.CallKey(n, false) == "chief.call.first"), "after it: never");
            foreach (var key in keys.Concat(Enumerable.Range(0, 8).Select(n => CampChiefRules.CallKey(n, false))).Distinct()
                         .Concat(System.Enum.GetValues(typeof(CampBuilding)).Cast<CampBuilding>().Select(CampChiefRules.GiveKey)))
            {
                Assert.IsTrue(Loc.Has(CampChiefRules.Line(key, 1)), key + " to one");
                Assert.IsTrue(Loc.Has(CampChiefRules.Line(key, 3)), key + " to several");
                Assert.AreNotEqual(Loc.T(CampChiefRules.Line(key, 1), Language.Ru), Loc.T(CampChiefRules.Line(key, 3), Language.Ru), key);
            }
            Assert.AreEqual(0, CampChiefRules.CallAt(0.5f));
            Assert.AreEqual(-1, CampChiefRules.CallAt(CampChiefRules.CallFor + 0.1f), "between calls: silent");
            Assert.AreEqual(1, CampChiefRules.CallAt(CampChiefRules.CallEvery + 0.1f));
        }

        [Test]
        public void HeStandsByTheHrTentOffTheCarsWayTheStandsAndEveryoneElse()
        {
            foreach (int seed in new[] { 1, 7, 42 })
            {
                var p = SewerPlan.Make(seed, RunMap.StartDepth);
                var camp = p.Camp;
                Vector2 L(Vector3 at) => new(at.x - p.HubX, at.z);
                var chief = L(camp.Chief.position);
                var hr = camp.Buildings.First(b => b.building == CampBuilding.Hr);
                Assert.Less(Vector2.Distance(chief, L(hr.at)), 6f, "by the HR tent");
                Assert.IsTrue(CampPlan.Inside.Contains(chief));
                foreach (var way in CampPlan.CarWays) Assert.IsFalse(way.Contains(chief), "off the car's ways");
                foreach (var plot in camp.Buildings)
                {
                    var c = L(plot.at);
                    Assert.IsFalse(new Rect(c.x - CampPlan.PlotHalf, c.y - CampPlan.PlotHalf, 2 * CampPlan.PlotHalf, 2 * CampPlan.PlotHalf).Contains(chief), "off the plots");
                }
                foreach (var (_, at, yaw) in camp.Stands)
                {
                    var s = L(at);
                    Assert.Greater(Vector2.Distance(chief, s), 1.5f, "clear of a stand");
                    // not in the way out from the stand's front to the car's ground
                    var front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var rel = chief - s;
                    float along = Vector2.Dot(rel, new Vector2(front.x, front.z));
                    float across = Mathf.Abs(rel.x * front.z - rel.y * front.x);
                    Assert.IsFalse(along > 0f && across < 1.2f, "not in front of a stand");
                }
                for (int stage = 0; stage < CampPlan.Stages; stage++)
                {
                    foreach (var x in camp.Pieces.Where(x => x.Shown(stage, _ => stage)))
                    {
                        Assert.Greater(Vector2.Distance(chief, L(x.At)), x.Radius + 0.4f, $"stage {stage}: clear of {x.Kind}");
                        if (x.Kind != CampPieceKind.Garland) continue;
                        var (a, b) = CampPlan.GarlandPoles(x);
                        Assert.Greater(Vector2.Distance(chief, L(a)), 0.8f);
                        Assert.Greater(Vector2.Distance(chief, L(b)), 0.8f);
                    }
                    foreach (var r in camp.Residents) Assert.Greater(Vector2.Distance(chief, L(r.Pose.position)), 1.2f, "clear of the camp's people");
                    Assert.Greater(Vector2.Distance(chief, L(camp.Board.position)), 2f, "clear of the board");
                }
                var face = camp.Chief.rotation * Vector3.forward;
                Assert.Greater(Vector3.Dot(face, (camp.Fire - camp.Chief.position).normalized), 0.7f, "facing the campfire, where newcomers sit");
                for (int seat = 0; seat < CampPlan.Seats; seat++)
                    Assert.Greater(Vector2.Distance(chief, L(camp.StandBy(seat).at)), 1.5f, "clear of the campfire's seats");
            }
        }

        [Test]
        public void EveryLineHeSaysIsVoicedInBothLanguages()
        {
            var bank = UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Audio.SoundBank>("Assets/_Game/Data/SoundBank.asset");
            var names = new HashSet<string>(bank.ChiefVoice.Where(c => c != null).Select(c => c.name));
            var keys = Enumerable.Range(0, 12).SelectMany(n => new[] { CampChiefRules.CallKey(n, true), CampChiefRules.CallKey(n, false) })
                .Concat(System.Enum.GetValues(typeof(CampBuilding)).Cast<CampBuilding>().Select(CampChiefRules.GiveKey)).Distinct();
            foreach (var key in keys)
                foreach (int players in new[] { 1, 3 })
                    foreach (var lang in new[] { Language.Ru, Language.En })
                    {
                        string clip = CampChiefRules.ClipName(CampChiefRules.Line(key, players), lang);
                        Assert.IsTrue(names.Contains(clip), clip + ": run python Tools/Audio/generate_voices.py");
                    }
            Assert.AreEqual("chief_call_first_one_ru", CampChiefRules.ClipName("chief.call.first.one", Language.Ru));
        }

        [Test]
        public void AStandOfABuildingNotBuiltYetSaysWhatBuildsIt()
        {
            foreach (CampBuilding b in System.Enum.GetValues(typeof(CampBuilding)))
            {
                string line = CampStand.GoalLine(b);
                StringAssert.Contains(MetaRules.CountFor(b, 1, GameManager.CampRules).ToString(), line, b.ToString());
                StringAssert.DoesNotContain("{0}", line);
            }
            Assert.AreEqual("Исследуйте 1 дом", string.Format(Loc.T("camp.goal.hr.one", Language.Ru), 1));
        }

        [Test]
        public void TheChiefIsHimselfEveryRunAndNoOneElse()
        {
            var a = HumanLookRules.Save(CampChiefRules.Look());
            Assert.AreEqual(a, HumanLookRules.Save(CampChiefRules.Look()));
            Assert.AreNotEqual(a, HumanLookRules.Save(ReactorCourier.Look()));
            for (int i = 0; i < 16; i++) Assert.AreNotEqual(a, HumanLookRules.Save(CampResidentRules.LookOf(i)));
        }
    }
}
