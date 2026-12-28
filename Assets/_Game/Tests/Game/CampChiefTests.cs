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
    /// The bunker AI's errands (<see cref="CampChief"/>, <see cref="CampChiefRules"/>, <see cref="MetaRules.ChiefErrand"/>): it
    /// gives the camp's nearest goal not reached, the errand is done once its counter gets there, it calls one player or
    /// several and asks about the first sortie only before it. Where its terminal stands: BunkerLayoutTests.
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
    }
}
