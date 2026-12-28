using System;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The hands at work on the world's things: what an act says over the network, its timing, a grille's screws, the typing.</summary>
    public class HandWorkTests
    {
        static readonly HandWorkSettings s_Set = new();

        [Test]
        public void AnActComesThroughItsNumber()
        {
            foreach (HandJob job in Enum.GetValues(typeof(HandJob)))
                foreach (UseKind kind in Enum.GetValues(typeof(UseKind)))
                    foreach (int index in new[] { 0, 7, 65535, int.MaxValue })
                    {
                        if (job == HandJob.None) continue;
                        var act = new HandAct(job, index == 7, kind, index, 13);
                        var back = HandAct.Of(act.Packed);
                        Assert.AreEqual((act.Job, act.Left, act.Kind, act.Index, act.Count), (back.Job, back.Left, back.Kind, back.Index, back.Count), $"{job} {kind} {index}");
                    }
            Assert.AreEqual(0L, default(HandAct).Packed);
            Assert.AreEqual(HandJob.None, HandAct.Of(0).Job);
            Assert.AreEqual(0L, new HandAct(HandJob.Press, false, UseKind.SafeKey, -1, 0).Packed);
        }

        [Test]
        public void TheSameKeyAgainIsANewPressAndTheScrewsGoOn()
        {
            var press = new HandAct(HandJob.Press, true, UseKind.SafeKey, 5, 1);
            Assert.IsTrue(press.GoesOn(press));
            Assert.IsFalse(new HandAct(HandJob.Press, true, UseKind.SafeKey, 5, 2).GoesOn(press), "pressed again");
            Assert.IsFalse(new HandAct(HandJob.Press, true, UseKind.SafeKey, 6, 1).GoesOn(press), "another key");
            var screws = new HandAct(HandJob.Screws, false, UseKind.VentGrille, 3, 4);
            Assert.IsTrue(new HandAct(HandJob.Screws, false, UseKind.VentGrille, 3, 5).GoesOn(screws));
            Assert.IsFalse(new HandAct(HandJob.Screws, false, UseKind.VentGrille, 4, 5).GoesOn(screws), "another grille");
            var ready = new HandAct(HandJob.Ready, true, UseKind.SafeKey, 5, 0);
            Assert.IsTrue(new HandAct(HandJob.Ready, true, UseKind.SafeKey, 8, 0).GoesOn(ready), "the hand follows the eyes along the keys");
            Assert.IsFalse(press.GoesOn(ready));
            var keys = new HandAct(HandJob.Keys, false, default, 2, 1);
            Assert.IsTrue(new HandAct(HandJob.Keys, true, default, 2, 2).GoesOn(keys), "a map's floor flipped back: the hands stay on the keys");
            Assert.IsFalse(new HandAct(HandJob.Keys, false, default, 3, 1).GoesOn(keys), "another terminal");
        }

        [Test]
        public void AUseNeverWaitsLongerThanItMay()
        {
            foreach (var job in new[] { HandJob.Press, HandJob.Lever, HandJob.Shove })
                for (float d = 0f; d < 1.5f; d += 0.05f)
                {
                    float reach = HandWorkRules.Reach(d, s_Set), sent = HandWorkRules.SendAfter(job, reach, false, s_Set);
                    Assert.LessOrEqual(sent, s_Set.Wait + 1e-5f, $"{job} {d}");
                    Assert.GreaterOrEqual(reach, HandMotion.MinTime);
                    Assert.LessOrEqual(reach, s_Set.Wait + 1e-5f, "the hand is there when the use goes off");
                    Assert.AreEqual(0f, HandWorkRules.SendAfter(job, reach, true, s_Set), "a run is not held up");
                }
            Assert.Less(HandWorkRules.SendAfter(HandJob.Press, HandWorkRules.Reach(0.06f, s_Set), false, s_Set), s_Set.Wait - 0.03f, "the next key is quicker than the first");
        }

        /// <summary>The vault's wheel waits until one has walked up to it — but not for ever, and not for one who runs at it.</summary>
        [Test]
        public void WhatOneWalksUpToWaitsForTheWalk()
        {
            float near = HandWorkRules.SendAfter(HandJob.Lever, 0.25f, false, s_Set), far = HandWorkRules.SendAfter(HandJob.Lever, 0.25f, false, s_Set, 1.4f);
            Assert.Greater(far, 1.4f / s_Set.QuickStepSpeed, "there first");
            Assert.LessOrEqual(HandWorkRules.SendAfter(HandJob.Lever, 0.25f, false, s_Set, 9f), 1f);
            Assert.GreaterOrEqual(HandWorkRules.SendAfter(HandJob.Lever, 0.25f, false, s_Set, 0.01f), near, "standing before it: as any other");
            Assert.AreEqual(0f, HandWorkRules.SendAfter(HandJob.Lever, 0.25f, true, s_Set, 1.4f));
            var place = new Vector3(0f, 1.2f, 2f);
            Assert.AreEqual(s_Set.QuickStep, HandWorkRules.StepUpTo(HandJob.Lever, Vector3.zero, Vector3.zero, place, s_Set).magnitude, 1e-4f, "a door: one step");
            Assert.AreEqual(1.58f, HandWorkRules.StepUpTo(HandJob.Lever, Vector3.zero, Vector3.zero, place, s_Set, 2.4f).magnitude, 1e-3f, "the wheel: up to it");
            Assert.AreEqual(0f, HandWorkRules.StepUpTo(HandJob.Lever, Vector3.zero, Vector3.zero, place, new HandWorkSettings { QuickStep = 0f }, 2.4f).magnitude, "no steps: none for it either");
        }

        [Test]
        public void ALeafThatComesAtTheFaceIsLetGoOf()
        {
            Assert.IsTrue(HandWorkRules.AtTheFace(0.2f, 0.4f, 1f), "down over the eyes");
            Assert.IsTrue(HandWorkRules.AtTheFace(0.15f, 0.21f, 1f), "taken near them, and nearer now");
            Assert.IsFalse(HandWorkRules.AtTheFace(0.21f, 0.21f, 1f), "taken near them: held");
            Assert.IsFalse(HandWorkRules.AtTheFace(0.5f, 0.7f, 1f), "a door's leaf, an arm off");
        }

        [Test]
        public void TheFreeHandTakesIt()
        {
            Assert.IsTrue(HandWorkRules.Left(true, 0.5f, null), "the right hand holds a thing");
            Assert.IsFalse(HandWorkRules.Left(false, 0.1f, null));
            Assert.IsTrue(HandWorkRules.Left(false, -0.4f, null));
            Assert.IsTrue(HandWorkRules.Left(false, 0.1f, true), "the hand already there goes on");
            Assert.IsFalse(HandWorkRules.Left(false, -0.4f, false));
        }

        [Test]
        public void AKeyOfTheHouseFoundLastStillHasAHand()
        {
            // the conspiracy room's hatch: its keypads' keys are numbered over a million (they did not fit an int, and had no hand)
            int index = CodeLock.KeyIndex(ConspiracyRoom.LockIndex(1), CodeLock.KeySlots - 1);
            var back = HandAct.Of(new HandAct(HandJob.Press, true, UseKind.SafeKey, index, HandAct.Steps - 1).Packed);
            Assert.AreEqual((HandJob.Press, true, UseKind.SafeKey, index, HandAct.Steps - 1), (back.Job, back.Left, back.Kind, back.Index, back.Count));
        }

        [Test]
        public void ALeverIsPressedOnlyWhereSomethingHoldsTheDoor()
        {
            Assert.AreEqual(HandJob.Lever, HandWorkRules.OnDoor(shut: true, swingsAway: true, hurry: false, bar: true));
            Assert.AreEqual(HandJob.Lever, HandWorkRules.OnDoor(shut: true, swingsAway: false, hurry: true, bar: true), "a door that opens to one is not shouldered");
            Assert.AreEqual(HandJob.Shove, HandWorkRules.OnDoor(shut: true, swingsAway: true, hurry: true, bar: true));
            Assert.AreEqual(HandJob.Shove, HandWorkRules.OnDoor(shut: false, swingsAway: true, hurry: false, bar: true), "an open one is pushed to");
            Assert.AreEqual(HandJob.Lever, HandWorkRules.OnDoor(shut: false, swingsAway: false, hurry: false, bar: true), "or pulled to by its lever");
            Assert.AreEqual(HandJob.Shove, HandWorkRules.OnDoor(shut: true, swingsAway: true, hurry: false, bar: false), "a swing door with nothing to take: pushed");
            Assert.AreEqual(HandJob.None, HandWorkRules.OnDoor(shut: false, swingsAway: false, hurry: false, bar: false), "nothing to pull it by");
        }

        [Test]
        public void AUseThatWaitedIsNotDoneTwiceNorLost()
        {
            Assert.IsTrue(HandWorkRules.StillGoes(same: true, sinceOwn: float.PositiveInfinity, open: true));
            Assert.IsFalse(HandWorkRules.StillGoes(same: false, sinceOwn: float.PositiveInfinity, open: false), "a teammate opened it meanwhile: not shut in their face");
            Assert.IsTrue(HandWorkRules.StillGoes(same: false, sinceOwn: 0.2f, open: false), "E twice: opened and shut again");
            Assert.IsFalse(HandWorkRules.StillGoes(same: false, sinceOwn: 0.2f, open: true), "E again at a door that waited to shut, and has shut: not opened again");
            Assert.IsTrue(HandWorkRules.ShutsAlready(shut: true, open: true, sinceOwn: 0.2f), "E twice as it swings shut: it shuts");
            Assert.IsFalse(HandWorkRules.ShutsAlready(shut: true, open: true, sinceOwn: float.PositiveInfinity), "somebody else shuts it: E holds it open");
            Assert.IsFalse(HandWorkRules.ShutsAlready(shut: false, open: true, sinceOwn: 0.2f), "opened just now, shut again");
        }

        [Test]
        public void OneKneelsOnlyForWhatIsLow()
        {
            Assert.IsTrue(HandWorkRules.Kneels(0.1f), "a crawl way's lower screws");
            Assert.IsFalse(HandWorkRules.Kneels(1.3f), "a high one's");
        }

        [Test]
        public void AKeyGoesInTurnsAndStaysTurnedAMoment()
        {
            var s = new HandWorkSettings();
            float used = HandWorkRules.SendAfter(HandJob.Turn, 0.5f, false, s);
            Assert.AreEqual(0f, HandWorkRules.Key(0.3f), "it is still going in");
            Assert.AreEqual(1f, HandWorkRules.Key(used), 1e-3f, "the lock opens as it has turned");
            float before = 0f;
            for (float t = 0f; t < 1f; t += 0.02f)
            {
                Assert.GreaterOrEqual(HandWorkRules.Key(t), before - 1e-5f);
                before = HandWorkRules.Key(t);
            }
            Assert.IsFalse(HandWorkRules.KeyDone(used));
            Assert.IsTrue(HandWorkRules.KeyDone(used + 0.2f));
            Assert.AreEqual(0f, HandWorkRules.SendAfter(HandJob.Turn, 0.5f, true, s), "at a run nobody waits for it");
        }

        [Test]
        public void ALeverGoesDownAndStaysThere()
        {
            Assert.AreEqual(0f, HandWorkRules.Lever(0f, s_Set), 1e-4f);
            Assert.AreEqual(0f, HandWorkRules.Lever(-0.2f, s_Set), 1e-4f, "the hand is still on its way");
            Assert.AreEqual(1f, HandWorkRules.Lever(s_Set.LeverTime, s_Set), 1e-4f);
            Assert.AreEqual(1f, HandWorkRules.Lever(2f, s_Set), 1e-4f, "held down");
        }

        [Test]
        public void TheHandLetsGoOfADoor()
        {
            const float there = HandWorkRules.TouchTime;
            Assert.IsFalse(HandWorkRules.LetsGo(1f, -0.1f, there, 2f, false, s_Set), "not before the use went off");
            Assert.IsFalse(HandWorkRules.LetsGo(0.1f, 0.1f, there, 0.9f, false, s_Set));
            Assert.IsTrue(HandWorkRules.LetsGo(s_Set.LeadShare, 0.1f, there, 0.9f, false, s_Set));
            Assert.IsFalse(HandWorkRules.LetsGo(s_Set.LeadShare, 0.1f, -0.1f, 0.9f, false, s_Set), "at a run the door is on its way before the palm is on it");
            Assert.IsFalse(HandWorkRules.LetsGo(0.1f, 0.1f, 0f, HandWorkRules.DoorReach + 0.1f, false, s_Set));
            Assert.IsTrue(HandWorkRules.LetsGo(0f, s_Set.LeadTime, there, 0.9f, false, s_Set), "a door that never moved (locked meanwhile)");
            Assert.IsFalse(HandWorkRules.LetsGo(0.1f, 0.1f, there, HandWorkRules.DoorReach + 0.1f, false, s_Set), "the body may still be stepping up to it");
            Assert.IsTrue(HandWorkRules.LetsGo(0.1f, 0.1f, HandWorkRules.FarTime, HandWorkRules.DoorReach + 0.1f, false, s_Set));
            Assert.IsFalse(HandWorkRules.LetsGo(0.1f, 0.2f, 0.2f, HandWorkRules.DoorReach + 0.1f, true, s_Set), "the body is on its way down to it: the hand will have it");
            Assert.IsTrue(HandWorkRules.LetsGo(s_Set.LeadShare, 0.2f, 0.2f, HandWorkRules.DoorReach + 0.1f, true, s_Set), "it has gone off without it");
            Assert.IsTrue(HandWorkRules.Nears(1.6f, 1.55f, 1f / 30f) && HandWorkRules.Nears(1.6f, 1.575f, 1f / 60f));
            Assert.IsFalse(HandWorkRules.Nears(1.5f, 1.499f, 1f / 60f) || HandWorkRules.Nears(1.5f, 1.55f, 1f / 60f), "a body that sways, a leaf that goes");
            Assert.Greater(s_Set.LeadTime, there + s_Set.Wait, "even the longest reach is on it before it is over");
        }

        /// <summary>A door pulled shut comes to the hand from far out, which leads it all the way home.</summary>
        [Test]
        public void TheHandStaysOnADoorItShutsUntilItIsHome()
        {
            Assert.IsFalse(HandWorkRules.LetsGoShut(0f, -1f, s_Set), "not before the use went off");
            Assert.IsFalse(HandWorkRules.LetsGoShut(s_Set.LeadShare, 0.2f, s_Set), "half way is not shut");
            Assert.IsTrue(HandWorkRules.LetsGoShut(1f, 0.5f, s_Set));
            Assert.IsTrue(HandWorkRules.LetsGoShut(0f, s_Set.ShutTime, s_Set), "somebody stands in it: it does not shut");
        }

        /// <summary>What is out of reach is not taken hold of in the air.</summary>
        [Test]
        public void AHandLetsGoOfALeafThatFoldsItOverNotOfItsOwnGrip()
        {
            const float most = HandWorkRules.WristMost, long_ = HandWorkRules.TouchTime + 0.05f;
            Assert.IsFalse(HandWorkRules.FoldsOver(long_, 90f, 85f, 0.2f, 0.1f, most), "held out, nearly straight yet");
            Assert.IsFalse(HandWorkRules.FoldsOver(long_, 60f, 58f, 1f, 1f, most), "at ease on it");
            Assert.IsTrue(HandWorkRules.FoldsOver(long_, 70f, 55f, 1f, 1f, most), "past it in the next frame");
            Assert.IsTrue(HandWorkRules.FoldsOver(long_, 85f, 90f, 1f, 1f, most), "past it already");
            Assert.IsFalse(HandWorkRules.FoldsOver(long_, 69f, 45f, 1f, 0.4f, most), "just closed on a hatch's bar, the arm straight now");
            Assert.IsTrue(HandWorkRules.FoldsOver(long_, 84f, 60f, 0.75f, 0.55f, most), "a van's door that swings off as the hand nearly has it");
            Assert.IsFalse(HandWorkRules.FoldsOver(long_, 94f, 97f, 0.8f, 0.6f, HandWorkRules.PalmMost), "a palm flat on what it pushes is bent back as it is");
            Assert.IsFalse(HandWorkRules.FoldsOver(0.05f, 85f, 60f, 1f, 1f, most), "it is seen on it first");
        }

        [Test]
        public void TheHandIsHeldOutOpenToWhatIsOutOfReach()
        {
            Assert.AreEqual(0f, HandWorkRules.HeldOut(0.8f));
            Assert.AreEqual(0f, HandWorkRules.HeldOut(HandWorkRules.DoorReach), 1e-4f, "within reach: on it");
            Assert.AreEqual(1f, HandWorkRules.HeldOut(2f), 1e-4f);
            float was = 0f;
            for (float stretch = 1f; stretch < 2f; stretch += 0.02f)
            {
                float now = HandWorkRules.HeldOut(stretch);
                Assert.GreaterOrEqual(now, was - 1e-5f);
                Assert.Less(now - was, 0.1f, "no jump as it comes");
                was = now;
            }
        }

        [Test]
        public void AStepUpToAThingIsAsLongAsTheHandNeeds()
        {
            var lever = new Vector3(0.1f, 1f, 0f);
            float After(float away, HandJob job = HandJob.Lever)
            {
                var shoulder = new Vector3(0.1f, 0f, -away);
                var step = HandWorkRules.StepUpTo(job, shoulder + Vector3.forward * 0.05f, shoulder, lever, s_Set);
                Assert.AreEqual(0f, step.y, 1e-5f, "over the floor");
                Assert.AreEqual(0f, step.x, 1e-5f, "straight at it");
                Assert.GreaterOrEqual(step.z, 0f, "never back from it");
                Assert.LessOrEqual(step.magnitude, s_Set.QuickStep + 1e-4f);
                var there = shoulder + step;
                there.y = lever.y;
                return (lever - there).magnitude;
            }
            float close = After(0.3f);
            Assert.AreEqual(0.3f, close, 1e-4f, "at the door already: no step");
            Assert.AreEqual(After(0.6f), After(0.8f), 1e-4f, "to where the hand is on it");
            Assert.AreEqual(1.4f - s_Set.QuickStep, After(1.4f), 1e-4f, "one step, not a walk");
            Assert.Less(After(0.8f), 0.5f);
            Assert.Greater(After(0.8f, HandJob.Press), After(0.8f), "a fingertip reaches farther than a fist");
            var bowed = HandWorkRules.StepUpTo(HandJob.Lever, new Vector3(0.1f, 0f, -0.5f), new Vector3(0.1f, 0f, -0.9f), lever, s_Set);
            Assert.That(0.5f - bowed.magnitude, Is.GreaterThan(0.3f), "a shoulder far back does not put the body onto the door");
        }

        /// <summary>Open, look in, shut: whoever stepped up to a door to open it does not stand in its way.</summary>
        [Test]
        public void AStepUpToADoorLeavesItsWayFree()
        {
            const float width = 0.95f;
            foreach (float leaves in new[] { 1f, -1f, 0f })
                foreach (float side in new[] { 1f, -1f })
                    for (float x = -0.9f; x <= 0.9f; x += 0.1f)
                        for (float away = 0.7f; away < 1.3f; away += 0.1f)
                        {
                            Vector3 from = new(x, 0f, side * away), to = new(0.4f, 0f, side * 0.1f);
                            var there = Vector3.Lerp(from, to, DoorRoom.StepShare(from, to, width, leaves));
                            Assert.IsFalse(DoorRoom.HasPerson(there, width, leaves), $"leaves to {leaves}, from {from}: at {there}");
                        }
            Assert.AreEqual(1f, DoorRoom.StepShare(new Vector3(0f, 0f, -1.2f), new Vector3(0f, 0f, -0.7f), width, 1f), "a step that ends before it is made whole");
            Assert.AreEqual(1f, DoorRoom.StepShare(new Vector3(-2f, 0f, 0f), new Vector3(-1.4f, 0f, 0f), width, 1f), "beside the door too");
            Assert.AreEqual(0f, DoorRoom.StepShare(new Vector3(0f, 0f, -0.2f), new Vector3(0f, 0f, 0f), width, 1f), "in it already: none");
            Assert.IsTrue(DoorRoom.HasPerson(new Vector3(0f, 0f, 0.45f), width, 1f), "where the leaf comes it does not shut on anyone");
            Assert.IsFalse(DoorRoom.HasPerson(new Vector3(0f, 0f, -0.45f), width, 1f), "behind it one stands clear");
            Assert.IsTrue(DoorRoom.Has(new Vector3(0f, 0f, -0.45f), width), "(a robot is wider)");
        }

        [Test]
        public void AUseWaitsForTheHandOfWhoWalksUpNotOfWhoWalksOff()
        {
            Assert.IsFalse(HandWorkRules.LeftBehind(1.4f, 1.5f), "on the way to it: the hand gets there first");
            Assert.IsFalse(HandWorkRules.LeftBehind(1.55f, 1.5f), "a sway is no leaving");
            Assert.IsFalse(HandWorkRules.LeftBehind(1f, 0.6f), "a step back, the hand still reaches");
            Assert.IsTrue(HandWorkRules.LeftBehind(1.3f, 0.7f), "off past it: used now, in reach");
            Assert.IsTrue(HandWorkRules.LeftBehind(1.7f, 1.5f));
        }

        [Test]
        public void WhoPullsACarsDoorStepsBackWithIt()
        {
            Vector3 hinge = new(1f, 0f, 2f), at = hinge + new Vector3(0.9f, 0f, 0.6f);
            const float leaf = 1.1f;
            var clear = DoorRoom.OutOfArc(at, hinge, leaf, 0.5f);
            Assert.Greater((clear - hinge).magnitude, leaf + 0.25f, "the leaf passes before them");
            Assert.AreEqual(0f, Vector3.Cross(clear - hinge, at - hinge).magnitude, 1e-4f, "by the shortest way");
            Assert.Less((DoorRoom.OutOfArc(clear, hinge, leaf, 0.5f) - clear).magnitude, 1e-4f, "there they stay");
            Assert.AreEqual(0.2f, (DoorRoom.OutOfArc(hinge + Vector3.right * 0.5f, hinge, leaf, 0.2f) - hinge).magnitude - 0.5f, 1e-4f, "no farther than a step");
        }

        /// <summary>
        /// Whoever shuts a door steps out of its way first — out of the doorway, and from under the leaf coming round — and
        /// does not step into it: standing there the door did not shut (play of 2026-12-27).
        /// </summary>
        [Test]
        public void WhoShutsADoorIsOutOfItsWay()
        {
            const float width = 0.95f, leaf = 0.87f;
            foreach (float side in new[] { 1f, -1f })
                foreach (var door in new[]
                {
                    new DoorSwing(width, side, new Vector3(-leaf / 2f, 0f, side * 0.138f), leaf), new DoorSwing(width, side, new Vector3(leaf / 2f, 0f, 0f), leaf),
                    new DoorSwing(1.6f, side, new Vector3(-0.76f, 0f, side * 0.138f), 1.52f),
                    new DoorSwing(1.8f, side, new Vector3(-0.86f, 0f, side * 0.138f), 0.86f, new Vector3(0.86f, 0f, side * 0.138f), 0.86f), new DoorSwing(width, 0f),
                })
                    for (float x = -1.4f; x <= 1.4f; x += 0.1f)
                        for (float z = -1.5f; z <= 1.5f; z += 0.1f)
                        {
                            var at = new Vector3(x, 0f, z);
                            var step = Vector3.ClampMagnitude(new Vector3(0.3f - x, 0f, -z), 0.45f);
                            bool within = DoorRoom.HasPerson(at, door.Width, door.Side);
                            var aside = DoorRoom.StepOut(at, door);
                            var there = at + DoorRoom.ShutStep(at, step, door);
                            Assert.IsFalse(DoorRoom.HasPerson(there, door.Width, door.Side), $"leaves to {door.Side}, {door.Width} wide, from {at}: at {there}");
                            if (within) Assert.Greater(aside.magnitude, 0f);
                            if (aside == Vector3.zero) Assert.LessOrEqual(Vector3.Distance(there, at), step.magnitude + 1e-4f, "no farther than they wanted");
                            else if (within || aside.magnitude < 0.99f) Assert.Less(DoorRoom.StepOut(there, door).magnitude, 1e-3f, $"clear of the leaf: from {at} to {there}");
                            Assert.Less(aside.magnitude, 1.4f, "a step, not a walk");
                        }
            var single = new DoorSwing(width, 1f, new Vector3(-leaf / 2f, 0f, 0.138f), leaf);
            Assert.Less(DoorRoom.StepOut(new Vector3(0.17f, 0f, 0.02f), single).z, 0f, "from right in the doorway: back out of it, not on through the leaf's way");
            Assert.AreEqual(Vector3.zero, DoorRoom.StepOut(new Vector3(0.1f, 0f, -0.6f), single), "behind it one is clear");
        }

        /// <summary>The body steps up to a keypad and stoops: the crosshair stays on the key, as if the eyes had not moved.</summary>
        [Test]
        public void TheLookStaysOnTheKeyWhileTheBodyComesUpToIt()
        {
            Vector3 key = new(0.1f, 0.55f, 0f), normal = Vector3.back, was = new(0f, 1.6f, -1.1f);
            float yaw = FlatMath.Yaw(key - was), pitch = Mathf.Atan2(was.y - key.y, FlatMath.Length(key - was)) * Mathf.Rad2Deg;
            for (int i = 1; i <= 20; i++)
            {
                var eyes = Vector3.Lerp(new Vector3(0f, 1.6f, -1.1f), new Vector3(0.05f, 1.25f, -0.55f), i / 20f);
                var turn = HandWorkRules.LookStays(was, eyes, Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward, key, normal);
                yaw += turn.x;
                pitch += turn.y;
                was = eyes;
            }
            var look = Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward;
            var on = was + look * ((key.z - was.z) / look.z);
            Assert.Less((on - key).magnitude, 0.004f, "on the key still");
            Assert.AreEqual(Vector2.zero, HandWorkRules.LookStays(was, was + Vector3.up, Vector3.forward, key, Vector3.forward), "not for a thing seen from behind");
        }

        /// <summary>From wherever one asks for a console, its corner is gone round: beside it one stopped there and saw the screens edge-on.</summary>
        [Test]
        public void OneGoesRoundTheDesksCornerToItsKeyboard()
        {
            const float half = 0.8f, front = 0.4f, body = 0.25f;
            var spot = new Vector3(0.18f, 0f, 0.65f);
            foreach (var turn in new[] { Quaternion.identity, Quaternion.Euler(0f, 130f, 0f) })
                foreach (var from in new[] { new Vector3(1.3f, 0f, 0.5f), new Vector3(1.2f, 0f, 0f), new Vector3(-1.1f, 0f, -0.2f), new Vector3(-0.9f, 0f, 1.2f), new Vector3(0.2f, 0f, 1.4f), new Vector3(1.1f, 0f, 0.66f) })
                {
                    var at = from;
                    float walked = 0f;
                    for (int i = 0; i < 400 && (at - spot).magnitude > 0.03f; i++)
                    {
                        var to = Quaternion.Inverse(turn) * (HandWorkRules.RoundTheDesk(turn * at, turn * spot, turn * Vector3.forward) - turn * at);
                        var step = Vector3.ClampMagnitude(to, 0.02f);
                        at += step;
                        walked += step.magnitude;
                        // (the desk is a box, the body a disc)
                        var off = new Vector2(Mathf.Max(0f, Mathf.Abs(at.x) - half), Mathf.Max(0f, at.z - front));
                        Assert.GreaterOrEqual(off.magnitude, body - 0.011f, $"from {from}: through the desk's corner at {at}");
                    }
                    Assert.Less((at - spot).magnitude, 0.031f, $"from {from}: before the keys");
                    Assert.Less(walked, (from - spot).magnitude + 0.75f, $"from {from}: no long way round");
                }
        }

        /// <summary>A crouching player who uses a thing is no quicker than somebody standing still, for whatever watches motion.</summary>
        [Test]
        public void ACreepingStepIsUnderWhatIsSeenMoving() =>
            Assert.Less(s_Set.CreepSpeed, new Stealth.Enemies.VisionSettings().StillSpeed);

        [Test]
        public void OneStandsToTheColumnOfTheScrewOneTurns()
        {
            const float step = 0.002f;
            foreach (var (kneels, screws) in new[] { (false, 0.14f), (true, 0.14f), (false, -0.11f), (true, -0.11f) })
            {
                var was = UnscrewPlan.Stand(0f, kneels, screws);
                Assert.AreEqual(0f, UnscrewPlan.Column(0f), 1e-4f, "the first screw is on the left");
                for (float share = step; share <= 1f; share += step)
                {
                    var stand = UnscrewPlan.Stand(share, kneels, screws);
                    Assert.Less((stand - was).magnitude, 0.02f, "over the floor, no jump");
                    was = stand;
                    var now = UnscrewPlan.At(share);
                    bool right = now.Screw is 1 or 2;
                    if (now.Turned is > 0.2f and < 0.5f) Assert.AreEqual(right ? 1f : 0f, UnscrewPlan.Column(share), 0.02f, $"before screw {now.Screw} while it is turned");
                    Assert.That(stand.y, Is.InRange(0.42f, 0.5f), "the body clear of the wall, an arm bent a little before the grille's face");
                }
            }
            Assert.Less(UnscrewPlan.Stand(0f, false, 0.14f).x, 0f, "to the left of its middle at the left ones");
        }

        /// <summary>The mouse has the look at a grille; let go of it before the work, the look goes along again (once for good: the lower screws were worked out of the picture, play of 2026-12-27).</summary>
        [Test]
        public void TheLookGoesAlongAgainOnceTheMouseRests()
        {
            Assert.AreEqual(0f, HandWorkRules.LooksAlong(0f, 10f));
            Assert.AreEqual(0f, HandWorkRules.LooksAlong(0.2f, 10f), "between two moves of the hand it is the player's");
            Assert.AreEqual(1f, HandWorkRules.LooksAlong(HandWorkRules.LookRested, 10f), 1e-4f);
            Assert.AreEqual(1f, HandWorkRules.LooksAlong(HandWorkRules.LookRested, -30f), 1e-4f);
            Assert.AreEqual(0f, HandWorkRules.LooksAlong(5f, 80f), "watching the door beside it");
        }

        /// <summary>A screw out of the arm's reach: the tool stays in the hand, as near as the arm gets, and points at it.</summary>
        [Test]
        public void AToolOutOfReachPointsAtItsScrew()
        {
            Vector3 shoulder = new(0.2f, 0.9f, 0f), end = new(0.02f, 0.05f, 0.14f), wrist = new(0.01f, -0.06f, -0.08f), tip = new Vector3(-0.1f, 0.3f, 1f).normalized;
            const float arm = 0.55f;
            foreach (var screw in new[] { new Vector3(-0.3f, 0.29f, 0.55f), new Vector3(0.4f, 0.3f, 0.6f), new Vector3(0.2f, 1.7f, 0.5f) })
            {
                HeldGripRules.AtWork(Quaternion.identity, tip, end, screw, Vector3.forward, 0f, out var at, out var turn);
                HeldGripRules.AsFarAsTheArm(shoulder, arm, wrist, end, screw, ref at, ref turn);
                Assert.LessOrEqual((at + turn * wrist - shoulder).magnitude, arm + 1e-3f, $"{screw}: in the hand");
                Assert.Less(Vector3.Angle(turn * (end - wrist), screw - (at + turn * wrist)), 0.5f, $"{screw}: towards it");
            }
            var near = new Vector3(0.2f, 1f, 0.45f);
            HeldGripRules.AtWork(Quaternion.identity, tip, end, near, Vector3.forward, 0f, out var on, out var held);
            var (was, turned) = (on, held);
            HeldGripRules.AsFarAsTheArm(shoulder, arm, wrist, end, near, ref on, ref held);
            Assert.AreEqual(was, on, "within reach nothing changes");
            Assert.AreEqual(0f, Quaternion.Angle(turned, held), 0.01f);
        }

        [Test]
        public void TheScrewsComeOutOneAfterAnother()
        {
            int was = 0;
            float waysAndTurns = -1f;
            var outs = new float[UnscrewPlan.Screws];
            for (float share = 0f; share <= 1.0001f; share += 0.002f)
            {
                var now = UnscrewPlan.At(share);
                Assert.That(now.Screw, Is.EqualTo(was).Or.EqualTo(was + 1), "in order");
                was = now.Screw;
                Assert.AreEqual(now.Screw - 1, now.From);
                if (now.Turned > 0f) Assert.AreEqual(1f, now.Way, 1e-4f, "it turns only on the screw");
                float all = now.Screw * 2f + now.Way + now.Turned;
                Assert.GreaterOrEqual(all, waysAndTurns - 1e-4f, "never back");
                waysAndTurns = all;
                for (int k = 0; k < outs.Length; k++)
                {
                    float o = UnscrewPlan.Out(k, share);
                    Assert.GreaterOrEqual(o, outs[k] - 1e-4f);
                    if (k > now.Screw) Assert.AreEqual(0f, o);
                    outs[k] = o;
                }
                Assert.AreEqual(now.Screw >= 2, UnscrewPlan.Kneels(share));
            }
            Assert.AreEqual(UnscrewPlan.Screws - 1, was);
            for (int k = 0; k < outs.Length; k++) Assert.AreEqual(1f, UnscrewPlan.Out(k, 1f), 1e-4f);
        }

        [Test]
        public void TheWristGoesBackForANewHoldWhileTheScrewStands()
        {
            float angle = UnscrewPlan.Wrist(0f), loose = 0f;
            Assert.AreEqual(UnscrewPlan.StrokeMiddle - UnscrewPlan.StrokeTurn / 2f, angle, 0.1f);
            int backs = 0;
            bool back = false;
            for (float t = 0.002f; t <= 1f; t += 0.002f)
            {
                float a = UnscrewPlan.Wrist(t), l = UnscrewPlan.Loosened(t);
                Assert.LessOrEqual(Mathf.Abs(a - UnscrewPlan.StrokeMiddle), UnscrewPlan.StrokeTurn / 2f + 0.1f, "no further than a wrist turns");
                Assert.Less(Mathf.Abs(a - angle), 6f, "no jump");
                if (a < angle - 1e-3f)
                {
                    Assert.AreEqual(loose, l, 1e-4f, "going back the screw stands");
                    if (!back) backs++;
                    back = true;
                }
                else back = false;
                Assert.GreaterOrEqual(l, loose - 1e-5f);
                angle = a;
                loose = l;
            }
            Assert.AreEqual(UnscrewPlan.Strokes - 1, backs);
            Assert.AreEqual(1f, UnscrewPlan.Loosened(1f));
        }

        [Test]
        public void TheToolsEndIsOnTheScrewWhicheverWayItIsHeld()
        {
            // held before the eyes pointing ahead and up a little; the screw is in a wall ahead or beside
            Vector3 tip = new Vector3(-0.1f, 0.3f, 1f).normalized, end = new(0.02f, 0.05f, 0.14f), screw = new(0.4f, 1.7f, 0.6f);
            foreach (var into in new[] { Vector3.forward, Vector3.right, new Vector3(0.6f, 0f, 0.8f) })
                foreach (float spin in new[] { -75f, 0f, 15f })
                {
                    HeldGripRules.AtWork(Quaternion.Euler(0f, 20f, 0f), tip, end, screw, into, spin, out var at, out var turn);
                    Assert.Less(((at + turn * end) - screw).magnitude, 1e-4f, $"{into} {spin}: its end on the screw");
                    Assert.Less(Vector3.Angle(turn * tip, into), 0.1f, "and into it");
                }
            HeldGripRules.AtWork(Quaternion.identity, tip, end, screw, Vector3.forward, 0f, out _, out var still);
            HeldGripRules.AtWork(Quaternion.identity, tip, end, screw, Vector3.forward, 30f, out _, out var spun);
            Assert.AreEqual(30f, Quaternion.Angle(still, spun), 0.05f);
        }

        [Test]
        public void TheOthersFollowTheWorkByItsSteps()
        {
            // told only the sixteenths: played on between them, never past the next, never behind the last
            float shown = 0f;
            for (float real = 0f; real < 1f; real += 0.01f)
            {
                shown = UnscrewPlan.Follow(shown, 0.012f, UnscrewPlan.StepsAt(real));
                Assert.Less(Mathf.Abs(shown - real), 1f / HandAct.Steps + 0.02f);
            }
            Assert.AreEqual(1f, UnscrewPlan.Follow(shown, 1f, UnscrewPlan.StepsAt(1f)), 1e-4f, "to the end");
        }

        [Test]
        public void AHandThatRestsPressesAKeyOnlyWhenAsked()
        {
            foreach (bool left in new[] { true, false })
            {
                float since = float.PositiveInfinity, was = 0f, deepest = 0f;
                for (float t = 0f; t < 4f; t += 0.01f, since += 0.01f)
                {
                    if (Mathf.Abs(t - 2f) < 0.005f || Mathf.Abs(t - 2.07f) < 0.005f || Mathf.Abs(t - 2.2f) < 0.005f) since = TypingRules.Again(since); // (the wheel spun)
                    var hand = TypingRules.Resting(t, left, since);
                    Assert.Less(hand.Off.magnitude, 0.5f, "it hardly stirs");
                    if (t < 1.99f || t > 2.5f) Assert.AreEqual(0f, hand.Down, $"nothing pressed at {t:0.00}");
                    Assert.Less(Mathf.Abs(hand.Down - was), 0.2f, $"the finger jumped at {t:0.00}");
                    was = hand.Down;
                    deepest = Mathf.Max(deepest, was);
                }
                Assert.Greater(deepest, 0.95f, "a whole stroke");
            }
        }

        [Test]
        public void TheTypingComesInBurstsAndNeverJumps()
        {
            foreach (bool left in new[] { true, false })
            {
                int strokes = 0;
                var was = TypingRules.At(0f, left, false);
                for (float t = 0.01f; t < 10f; t += 0.01f)
                {
                    var now = TypingRules.At(t, left, false);
                    Assert.That(now.Finger, Is.InRange(1, 4));
                    Assert.That(now.Down, Is.InRange(0f, 1f));
                    if (now.Down > 0.5f && was.Down <= 0.5f) strokes++;
                    was = now;
                }
                Assert.Greater(strokes, 10, "it types");
                Assert.Less(strokes, 40, "with two hands, and with pauses");
            }
            Assert.IsFalse(TypingRules.Types(TypingRules.Burst + 0.5f * TypingRules.Pause, false), "it reads the screen");
            Assert.IsTrue(TypingRules.Types(TypingRules.Burst + 0.5f * TypingRules.Pause, true), "no pause while it hacks");
        }
    }
}
