using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The storage mule as a raccoon with a backpack: it leaps up into a grate after a crouch and drops out of one after
    /// hanging, it is petted standing on the floor or sat there, its backpack grows with the upgrade and carries the stash wrapped
    /// round it, its charms swing and hang down again, its body plays the take for what the server says it does — and
    /// the prefab is put together so: facing forward, on its paws, the pack on its back, every take in its animator.
    /// </summary>
    public class RaccoonTests
    {
        const string BotPrefab = "Assets/_Game/Prefabs/Vehicles/StorageBot.prefab";

        [Test]
        public void ItCrouchesThenLeapsUpAndHangsThenDrops()
        {
            Assert.AreEqual(0f, StorageBotRules.LeapLift(0f));
            Assert.AreEqual(0f, StorageBotRules.LeapLift(StorageBotRules.LeapCrouch * 0.9f), "still crouching");
            float half = StorageBotRules.LeapLift(StorageBotRules.LeapCrouch + StorageBotRules.LeapTime * 0.5f);
            Assert.Greater(half, 0.5f, "the leap is fastest at its start");
            Assert.AreEqual(1f, StorageBotRules.LeapLift(StorageBotRules.LeapCrouch + StorageBotRules.LeapTime));
            Assert.AreEqual(0f, StorageBotRules.DropLower(StorageBotRules.DropHang * 0.9f), "still hanging");
            Assert.Less(StorageBotRules.DropLower(StorageBotRules.DropHang + StorageBotRules.DropTime * 0.5f), 0.5f, "the fall quickens");
            Assert.AreEqual(1f, StorageBotRules.DropLower(StorageBotRules.DropHang + StorageBotRules.DropTime));
        }

        [Test]
        public void ItIsPettedOnlyStandingOnTheFloor()
        {
            Assert.IsTrue(StorageBotRules.CanPet(BotMode.Waiting, BotMotion.Floor));
            Assert.IsTrue(StorageBotRules.CanPet(BotMode.Coming, BotMotion.Floor));
            Assert.IsFalse(StorageBotRules.CanPet(BotMode.WaitingAbove, BotMotion.Duct), "up in a duct");
            Assert.IsFalse(StorageBotRules.CanPet(BotMode.Coming, BotMotion.Ladder), "on the ladder");
            Assert.IsFalse(StorageBotRules.CanPet(BotMode.ToGrate, BotMotion.Floor), "on its way out");
        }

        [Test]
        public void HisSoundsFollowWhatHeDoes()
        {
            Assert.AreEqual(StorageBotRules.Cue.Leap, StorageBotRules.CueOf(BotMotion.Floor, BotMotion.VentUp), "up into a grate");
            Assert.AreEqual(StorageBotRules.Cue.Drop, StorageBotRules.CueOf(BotMotion.Duct, BotMotion.VentDown), "out of one");
            Assert.AreEqual(StorageBotRules.Cue.Hop, StorageBotRules.CueOf(BotMotion.Floor, BotMotion.Curled), "into the trunk");
            Assert.AreEqual(StorageBotRules.Cue.Hop, StorageBotRules.CueOf(BotMotion.Curled, BotMotion.Floor), "and out of it");
            Assert.AreEqual(StorageBotRules.Cue.None, StorageBotRules.CueOf(BotMotion.Floor, BotMotion.Floor));
            Assert.AreEqual(StorageBotRules.Cue.None, StorageBotRules.CueOf(BotMotion.Floor, BotMotion.Sit), "sitting down: quiet");
            Assert.AreEqual(StorageBotRules.Cue.Chatter, StorageBotRules.CueOf(BotMode.Waiting, BotMode.Coming), "answers a call");
            Assert.AreEqual(StorageBotRules.Cue.Squeak, StorageBotRules.CueOf(BotMode.Coming, BotMode.Hiding), "bolts at an alarm");
            Assert.AreEqual(StorageBotRules.Cue.None, StorageBotRules.CueOf(BotMode.Coming, BotMode.Coming), "called again on the way: no second chatter");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab);
            Assert.IsNotNull(prefab.GetComponent<StorageBotSounds>(), "he is heard");
            var bank = AssetDatabase.LoadAssetAtPath<Stealth.Audio.SoundBank>("Assets/_Game/Data/SoundBank.asset");
            Assert.IsNotNull(bank);
            foreach (var set in new[] { bank.MuleStep, bank.MulePack, bank.MuleDuct, bank.MuleChatter })
                Assert.IsTrue(set.Length > 0 && set.All(c => c != null), "every take of his sounds");
            Assert.IsTrue(new[] { bank.MuleHappy, bank.MuleSnore, bank.MuleSniff, bank.MuleSqueak, bank.MuleLeap, bank.MuleDrop, bank.MuleHop }.All(c => c != null));
        }

        [Test]
        public void TheStashGridWrapsRoundThePacksSidesTopAndBack()
        {
            var box = new PackWrap.Box(0.3f, 0.3f, 0.2f);
            // three columns: the left side, the top, the right side
            var left = PackWrap.OnBox(0.5f, 0.5f, 3, 5, box);
            var top = PackWrap.OnBox(1.5f, 0.5f, 3, 5, box);
            var right = PackWrap.OnBox(2.5f, 0.5f, 3, 5, box);
            Assert.AreEqual(PackWrap.Face.Left, left.Face);
            Assert.AreEqual(PackWrap.Face.Top, top.Face);
            Assert.AreEqual(PackWrap.Face.Right, right.Face);
            Assert.AreEqual(0f, left.Point.x + right.Point.x, 1e-5f, "the sides mirror each other");
            Assert.AreEqual(left.Point.y, right.Point.y, 1e-5f);
            Assert.Greater(top.Point.z, 0f, "the first row at the head end");
            // the last rows go down the back, never the front or the bottom
            var back = PackWrap.OnBox(1.5f, 4.5f, 3, 5, box);
            Assert.AreEqual(PackWrap.Face.Back, back.Face);
            Assert.AreEqual(-0.15f, back.Point.z, 1e-5f);
            for (float u = 0.05f; u < 3f; u += 0.1f)
                for (float v = 0.05f; v < 5f; v += 0.1f)
                {
                    var p = PackWrap.OnBox(u, v, 3, 5, box);
                    Assert.LessOrEqual(p.Point.z, 0.15f + 1e-5f, "nothing on the front (the head)");
                    Assert.GreaterOrEqual(p.Point.y, -0.2f - 1e-5f, "nothing under the bottom (his back)");
                    Assert.Greater(Vector3.Dot(p.Normal, p.Point - new Vector3(0f, -0.1f, 0f)), 0f, "faces point out of the box (its middle half its height under the top)");
                    Assert.AreEqual(0f, Vector3.Dot(p.Across, p.Normal), 1e-5f);
                    Assert.AreEqual(0f, Vector3.Dot(p.Down, p.Normal), 1e-5f);
                }
        }

        [Test]
        public void ALongThingHangsUprightOnASideWhenItLiesAcrossTheGrid()
        {
            var box = new PackWrap.Box(0.3f, 0.3f, 0.2f);
            byte shovel = ItemCatalog.Shovel;
            // upright in the grid, on the middle column: it lies along the top (flat, its length along the body)
            var along = PackWrap.Lay(new[] { new InventoryEntry { Shape = shovel, X = 1, Y = 0, Rot = 0 } }, 3, 5, box, _ => 0.05f)[0];
            Assert.AreEqual(PackWrap.Face.Top, along.Face);
            var lengthwise = along.Rotation * Quaternion.Inverse(CartGrid.Place(new InventoryEntry { Shape = shovel, Rot = 0 }).rotation) * Vector3.forward;
            Assert.AreEqual(1f, Mathf.Abs(lengthwise.z), 1e-4f, "along the body");
            // the same thing lying across a wide grid from its left edge: it hangs on the left side, upright
            var across = PackWrap.Lay(new[] { new InventoryEntry { Shape = shovel, X = 0, Y = 1, Rot = 1 } }, 6, 7, box, _ => 0.05f)[0];
            Assert.AreEqual(PackWrap.Face.Left, across.Face);
            var length = ItemCatalog.Size(ItemCatalog.RotatedCells(shovel, 1));
            // the thing's own grid-x (its length when turned) runs up the side
            var gridX = across.Rotation * Quaternion.Inverse(CartGrid.Place(new InventoryEntry { Shape = shovel, Rot = 1 }).rotation) * Vector3.right;
            Assert.Greater(length.x, length.y);
            Assert.AreEqual(1f, Mathf.Abs(gridX.y), 1e-4f, "upright on the side");
        }

        [Test]
        public void AThingsModelLiesOnItsThinnestSideWithItsLengthAsOnTheGrid()
        {
            // a canister stands on a floor 46 cm tall: on the pack it lies on its flat side, not out of it by its height
            var upright = new Vector3(0.29f, 0.46f, 0.16f);
            var turn = RaccoonPack.LieFlat(upright, 2, 2);
            var laid = Abs(turn * Vector3.Scale(Vector3.one, upright));
            Assert.AreEqual(0.16f, Mathf.Min(laid.x, Mathf.Min(laid.y, laid.z)), 1e-4f);
            Assert.AreEqual(0.16f, Mathf.Abs((turn * new Vector3(0f, 0f, 0.16f)).y), 1e-4f, "the thin side up");
            // a shovel modelled lying along X, 1 x 4 on the grid (rows): its length goes along the rows (Z)
            var shovel = new Vector3(1.1f, 0.06f, 0.22f);
            var t2 = RaccoonPack.LieFlat(shovel, 1, 4);
            Assert.AreEqual(1f, Mathf.Abs((t2 * Vector3.right).z), 1e-4f, "its length along the rows");
            Assert.AreEqual(1f, Mathf.Abs((t2 * Vector3.up).y), 1e-4f, "its thin side stays up");
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        [Test]
        public void AStrapGoesRoundAThingsMiddleTheShortWayAndItSwingsOnlyALittle()
        {
            var (turn, span) = PackSway.StrapAcross(new Vector3(0.6f, 0.05f, 0.1f));
            Assert.AreEqual(0.1f, span, 1e-5f, "a long thing: round its narrow side");
            Assert.AreEqual(1f, Mathf.Abs((turn * Vector3.right).z), 1e-4f, "the strap runs across the thing's length");
            Assert.AreEqual(0.08f, PackSway.StrapAcross(new Vector3(0.08f, 0.05f, 0.3f)).span, 1e-5f);
            float most = 0f;
            for (float t = 0f; t < 20f; t += 0.05f)
            {
                var (x, z) = PackSway.Angles(t, 3, 3.5f);
                most = Mathf.Max(most, Mathf.Abs(x), Mathf.Abs(z));
            }
            Assert.LessOrEqual(most, 3.5f, "never more than the sway");
            Assert.Greater(most, 1f, "but it does swing");
            Assert.AreNotEqual(PackSway.Angles(1f, 0, 3f), PackSway.Angles(1f, 1, 3f), "each thing its own phase");
            Assert.AreEqual((0f, 0f), PackSway.Angles(5f, 2, 0f), "at rest: still");
            // round a thin handle: as narrow as the handle, over its top, its sides down below the pack's face
            var hug = PackSway.Hug(new Vector4(0.01f, 0.012f, 0.03f, 1f), 0.09f, lengthAlongX: true);
            Assert.AreEqual(0.012f, hug.HalfWidth, 1e-5f, "as wide as the slice, not the whole thing");
            Assert.AreEqual(0.01f, hug.Middle.z, 1e-5f, "over the slice's middle");
            Assert.Less(hug.Low, 0.09f * PackWrap.Sink, "its ends in the pack");
            Assert.GreaterOrEqual(hug.Top, 0.03f);
        }

        [Test]
        public void ThingsThatOverlapOnAFacePileUpAndKeepTheirSize()
        {
            var box = new PackWrap.Box(0.2f, 0.2f, 0.15f);
            var items = new[] { new InventoryEntry { Shape = 0, X = 1, Y = 0 }, new InventoryEntry { Shape = 0, X = 1, Y = 1 } };
            var laid = PackWrap.Lay(items, 3, 5, box, _ => 0.06f);
            Assert.AreEqual(PackWrap.Face.Top, laid[0].Face);
            Assert.AreEqual(PackWrap.Face.Top, laid[1].Face);
            Assert.AreEqual(0.004f - 0.06f * PackWrap.Sink, laid[0].Position.y, 1e-4f, "a third of it pressed into the pack");
            Assert.AreEqual(laid[0].Position.y + 0.06f * (1f - PackWrap.Sink), laid[1].Position.y, 1e-4f, "the second lies on the first, a third pressed into it");
            Assert.AreEqual(Vector3.one, laid[0].Scale, "its own size");
        }

        [Test]
        public void TheRaccoonsNameIsOneKeyInEveryText()
        {
            Loc.Load(new[] { "key,ru,en\nname.x,Линус,Linus\nname.x.gen,Линуса,Linus\nt.come,{=name.x} бежит к вам,{=name.x} is running to you\nt.box,Рюкзак {=name.x.gen}: {0},{=name.x}'s backpack: {0}" }, out _);
            try
            {
                Loc.Use(Language.Ru, save: false);
                Assert.AreEqual("Линус бежит к вам", Loc.T("t.come"));
                Assert.AreEqual("Рюкзак Линуса: 7", Loc.F("t.box", 7));
                Loc.Use(Language.En, save: false);
                Assert.AreEqual("Linus's backpack: 7", Loc.F("t.box", 7));
            }
            finally
            {
                Loc.Reload();
                Loc.Use(Language.Ru, save: false);
            }
            foreach (var kv in Loc.Table)
                foreach (var text in kv.Value)
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text ?? "", @"\{=([\w\.]+)\}"))
                        Assert.IsTrue(Loc.Has(m.Groups[1].Value), $"{kv.Key}: no key {m.Groups[1].Value}");
            Assert.AreEqual("Линус", Loc.T("name.raccoon"));
        }

        [Test]
        public void ItsBodyPlaysTheTakeForWhatItDoes()
        {
            Assert.AreEqual(StorageBotRules.Take.Move, StorageBotRules.TakeOf(BotMotion.Floor, false));
            Assert.AreEqual(StorageBotRules.Take.Pet, StorageBotRules.TakeOf(BotMotion.Floor, true));
            Assert.AreEqual(StorageBotRules.Take.Climb, StorageBotRules.TakeOf(BotMotion.Ladder, true), "a pat does not stop the climb");
            Assert.AreEqual(StorageBotRules.Take.VentUp, StorageBotRules.TakeOf(BotMotion.VentUp, false));
            Assert.AreEqual(StorageBotRules.Take.VentDown, StorageBotRules.TakeOf(BotMotion.VentDown, false));
            Assert.AreEqual(StorageBotRules.Take.Move, StorageBotRules.TakeOf(BotMotion.Duct, false), "crawling: the gait, pressed flat");
            Assert.AreEqual(StorageBotRules.Take.Curl, StorageBotRules.TakeOf(BotMotion.Curled, true), "asleep in the trunk");
            Assert.AreEqual(1f, StorageBotRules.Stride(1f));
            Assert.AreEqual(2f, StorageBotRules.Stride(StorageBotRules.RunTakeSpeed * 2f), 1e-5f);
            Assert.Less(StorageBotRules.ClimbRate(-StorageBotRules.LadderSpeed), 0f, "down the ladder: the climb backwards");
            Assert.AreEqual(0f, StorageBotRules.ClimbRate(0f));
        }

        [Test]
        public void ItsCharmsSwingAndHangDownAgain()
        {
            var pivot = Vector3.zero;
            var tip = new Vector3(0f, -0.1f, 0f);
            var prev = tip;
            // the pack jerks forward: the charm swings back, never past its limit, always on its string
            float most = 0f;
            for (int i = 0; i < 30; i++)
            {
                pivot += new Vector3(0f, 0f, i < 5 ? 0.03f : 0f);
                tip = DangleMath.Step(pivot, Vector3.down, 0.1f, tip, ref prev, Physics.gravity, 1f / 60f);
                Assert.AreEqual(0.1f, Vector3.Distance(pivot, tip), 1e-4f);
                most = Mathf.Max(most, Vector3.Angle(Vector3.down, tip - pivot));
            }
            Assert.Greater(most, 10f, "it swings");
            Assert.LessOrEqual(most, DangleMath.MaxSwing + 0.01f);
            for (int i = 0; i < 600; i++) tip = DangleMath.Step(pivot, Vector3.down, 0.1f, tip, ref prev, Physics.gravity, 1f / 60f);
            Assert.Less(Vector3.Angle(Vector3.down, tip - pivot), 2f, "it comes to rest hanging down");
        }

        /// <summary>The bottle cap lies on his kerchief: with his breast leant back it slides along it, it does not hang into it.</summary>
        [Test]
        public void WhatLiesOnHimNeverSwingsIntoHim()
        {
            var lean = Quaternion.Euler(-50f, 0f, 0f);
            Vector3 rest = lean * Vector3.down, off = lean * Vector3.forward, tip = rest * 0.1f, before = tip, free = tip, freeBefore = tip;
            for (int i = 0; i < 300; i++)
            {
                tip = DangleMath.Step(Vector3.zero, rest, 0.1f, tip, ref before, Physics.gravity, 1f / 60f, off);
                free = DangleMath.Step(Vector3.zero, rest, 0.1f, free, ref freeBefore, Physics.gravity, 1f / 60f);
                Assert.GreaterOrEqual(Vector3.Dot(tip, off), -1e-4f, "not into what it lies on");
                Assert.AreEqual(0.1f, tip.magnitude, 1e-4f);
            }
            Assert.Less(Vector3.Dot(free, off), -0.05f, "(a thing that hangs free goes there)");
            // leant forward it comes away from him and hangs down
            var forward = Quaternion.Euler(40f, 0f, 0f);
            tip = before = forward * Vector3.down * 0.1f;
            for (int i = 0; i < 300; i++) tip = DangleMath.Step(Vector3.zero, forward * Vector3.down, 0.1f, tip, ref before, Physics.gravity, 1f / 60f, forward * Vector3.forward);
            Assert.Less(Vector3.Angle(Vector3.down, tip), 2f);
        }

        [Test]
        public void CalledItSitsDownWhereItCameAndWaits()
        {
            Assert.IsTrue(StorageBotRules.SitsDown(true, true, false), "come to the caller: it sits");
            Assert.IsFalse(StorageBotRules.SitsDown(false, true, false), "back from hiding, set down: it stands");
            Assert.IsFalse(StorageBotRules.SitsDown(true, false, false), "waiting up in a duct");
            Assert.IsFalse(StorageBotRules.SitsDown(true, true, true), "still on its way");
            Assert.AreEqual(StorageBotRules.Take.Sit, StorageBotRules.TakeOf(BotMotion.Sit, false));
            Assert.AreEqual(StorageBotRules.Take.PetSat, StorageBotRules.TakeOf(BotMotion.Sit, true), "petted sitting: it stays sat");
            Assert.IsTrue(StorageBotRules.CanPet(BotMode.Waiting, BotMotion.Sit), "a sitting raccoon can be petted");
        }

        [Test]
        public void SatItTurnsItsHeadToAPlayerButNeverRoundToTheBack()
        {
            var s = new MuleSettings { LookRange = 8f, NeckYaw = 60f, NeckGiveUp = 115f, NeckPitch = 25f };
            var head = new Vector3(0f, 0.5f, 0f);
            var ahead = StorageBotRules.HeadTurn(Vector3.forward, head, new Vector3(1f, 0.5f, 3f), s);
            Assert.AreEqual(Vector3.SignedAngle(Vector3.forward, new Vector3(1f, 0f, 3f), Vector3.up), ahead.x, 0.01f, "a player off to its right: turned right at them");
            Assert.Greater(ahead.x, 0f);
            var side = StorageBotRules.HeadTurn(Vector3.forward, head, new Vector3(-3f, 0.5f, -0.5f), s);
            Assert.AreEqual(-60f, side.x, 0.01f, "off past the neck's reach (~99° to the left): followed only as far as it goes");
            Assert.AreEqual(Vector2.zero, StorageBotRules.HeadTurn(Vector3.forward, head, new Vector3(0.3f, 0.5f, -3f), s), "right behind it: no turn at all");
            Assert.AreEqual(Vector2.zero, StorageBotRules.HeadTurn(Vector3.forward, head, new Vector3(0f, 0.5f, 12f), s), "too far off");
            var up = StorageBotRules.HeadTurn(Vector3.forward, head, new Vector3(0f, 1.7f, 0.6f), s);
            Assert.AreEqual(25f, up.y, 0.01f, "a player standing over it: it looks up only so far");
            Assert.AreEqual(0f, up.x, 0.01f);
        }

        [Test]
        public void ItsPawsStandOnTheFloorUnderIt()
        {
            Assert.AreEqual(-0.12f, StorageBotRules.Ground(1.12f, 1f), 1e-5f, "the navmesh a little over the floor: lowered onto it");
            Assert.AreEqual(0.04f, StorageBotRules.Ground(0.96f, 1f), 1e-5f, "a little under it: raised");
            Assert.AreEqual(0f, StorageBotRules.Ground(1f, null), "nothing under it");
            Assert.AreEqual(0f, StorageBotRules.Ground(1f, -7f), "over the shaft's hole: not dropped into it");
            Assert.AreEqual(0f, StorageBotRules.Ground(1f, 1.5f), "something high under it: not lifted onto it");
        }

        [Test]
        public void UpTheShaftItClimbsRightOnTheRungs()
        {
            var facing = Vector3.forward;
            var rungs = new Vector3(2f, -8f, 5f);
            var foot = new Vector3(2f, -8f, 2.8f);                 // the walkway at the ladder's foot
            var lobby = new Vector3(2f, 0.05f, 3.4f);              // the lobby's floor beside the hole
            var up = StorageBotRules.LadderWay(foot, lobby, rungs, facing);
            Assert.AreEqual(3, up.Length);
            var grip = rungs + facing * StorageBotRules.ClimbGrip;
            foreach (var p in new[] { up[0], up[1] })
                Assert.AreEqual(0f, new Vector2(p.x - grip.x, p.z - grip.z).magnitude, 1e-4f, "the climb is on the rungs, paws on them");
            Assert.AreEqual(foot.y, up[0].y, 1e-4f, "across to the ladder at its foot first");
            Assert.AreEqual(lobby.y, up[1].y, 1e-4f, "straight up to the lobby's floor");
            Assert.AreEqual(lobby, up[2], "then off where the link ends");
            var down = StorageBotRules.LadderWay(lobby, foot, rungs, facing);
            Assert.AreEqual(lobby.y, down[0].y, 1e-4f, "down: over to the rungs at the top first");
            Assert.AreEqual(foot.y, down[1].y, 1e-4f);
            Assert.AreEqual(foot, down[2]);
            Assert.AreEqual(0f, StorageBotRules.HopArc(0f, 2f));
            Assert.Greater(StorageBotRules.HopArc(0.5f, 2f), 0.2f, "over the hole it hops");
        }

        [Test]
        public void TheBackpacksBoardCoversItsGridWhateverItsRows()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/StashBoard.prefab");
            Assert.IsNotNull(prefab);
            var go = Object.Instantiate(prefab);
            try
            {
                var board = go.GetComponent<Stealth.UI.StashBoard>();
                Assert.IsNull(go.transform.Find("StashAll"), "no \"put everything in\" strip: it is [G] in the hint stack");
                board.Root.sizeDelta = new Vector2(380f, 208f); // (an old scene's override of the paper's size)
                foreach (bool sell in new[] { true, false })
                    for (int rows = 1; rows <= TeamStash.MaxHeight; rows++)
                    for (int columns = 1; columns <= TeamStash.MaxWidth; columns++)
                    {
                        board.SetSell(sell);
                        board.Fit(columns, rows);
                        var paper = Corners(board.Root, board.Root);
                        var grid = Corners(board.GridBox, board.Root);
                        Assert.LessOrEqual(paper.yMin, grid.yMin - board.Pad * 0.5f, $"{rows} rows, burn {sell}: the paper reaches under the grid");
                        Assert.GreaterOrEqual(paper.xMax, grid.xMax + board.Pad * 0.5f, $"{rows} rows, burn {sell}: and right of it");
                        Assert.AreEqual(rows * Stealth.UI.InventoryUI.Cell, board.Grid.sizeDelta.y, 1e-3f);
                        Assert.AreEqual(columns * Stealth.UI.InventoryUI.Cell, board.Grid.sizeDelta.x, 1e-3f);
                        if (sell) Assert.GreaterOrEqual(Corners(board.SellZone, board.Root).xMin, grid.xMax, "the burn note right of the grid");
                        Assert.IsTrue(board.ValueLabel.resizeTextForBestFit, "the title shrinks to fit a narrow board");
                        Assert.AreEqual(board.Grid.sizeDelta.x + (sell ? board.SellSpan : 0f), board.ValueLabel.rectTransform.sizeDelta.x, 1e-3f, "the title as wide as the board's content");
                        if (sell) Assert.GreaterOrEqual(paper.xMax, Corners(board.SellZone, board.Root).xMax, "the burn note on the paper");
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>A rect's corners in another's space.</summary>
        static Rect Corners(RectTransform rt, RectTransform space)
        {
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            var a = space.InverseTransformPoint(c[0]);
            var b = space.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        [Test]
        public void ThePrefabIsARaccoonWithItsPackAndEveryTake()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab);
            Assert.IsNotNull(prefab, BotPrefab);
            Assert.IsNotNull(prefab.GetComponent<StorageBotPet>(), "it can be petted");
            var anim = prefab.GetComponent<StorageBotAnimator>();
            Assert.IsNotNull(anim.Animator, "the animator");
            var controller = anim.Animator.runtimeAnimatorController as AnimatorController;
            Assert.IsNotNull(controller);
            var states = controller.layers[0].stateMachine.states.Select(s => s.state.name).ToArray();
            foreach (var take in System.Enum.GetNames(typeof(StorageBotRules.Take)))
                CollectionAssert.Contains(states, take, $"the state {take}");
            Assert.IsTrue(controller.animationClips.All(c => c != null), "every take imported");
            var all = prefab.GetComponentsInChildren<Transform>(true);
            Transform Bone(string n) => all.FirstOrDefault(t => t.name == n);
            var head = Bone("head");
            var tail = Bone("tail4");
            var pack = Bone("pack");
            Assert.IsNotNull(head);
            Assert.IsNotNull(pack);
            Assert.Greater(prefab.transform.InverseTransformPoint(head.position).z, 0.15f, "it faces +Z");
            Assert.Less(prefab.transform.InverseTransformPoint(tail.position).z, 0f, "its tail behind");
            Assert.IsTrue(prefab.GetComponentsInChildren<SkinnedMeshRenderer>().All(r => r.sharedMaterial != null), "all of him painted");
            var backpack = all.FirstOrDefault(t => t.name == "Backpack");
            Assert.IsNotNull(backpack);
            Assert.AreSame(pack, backpack.parent, "the pack rides on its bone");
            var packed = prefab.GetComponentInChildren<RaccoonPack>();
            Assert.AreEqual(CarUpgrades.MaxLevelled + 1, packed.Levels.Length, "a pack for every level of the upgrade");
            Assert.IsTrue(packed.Levels.All(l => l != null), "every level modelled");
            Assert.AreEqual(packed.Levels.Length, packed.Loads.Length);
            Assert.AreEqual(packed.Levels.Length, packed.Boxes.Length);
            for (int i = 1; i < packed.Boxes.Length; i++)
                Assert.Greater(packed.Boxes[i].x * packed.Boxes[i].y * packed.Boxes[i].z, packed.Boxes[i - 1].x * packed.Boxes[i - 1].y * packed.Boxes[i - 1].z,
                    $"the pack of level {i} is bigger than the one before");
            Assert.AreEqual(TeamStash.MaxWidth * TeamStash.MaxHeight, packed.Pieces.Length, "a piece for every stash cell");
            Assert.AreEqual(packed.Pieces.Length, packed.Straps.Length);
            Assert.IsTrue(packed.Straps.All(t => t != null && t.Find("Strap_Top") != null && t.Find("Metal_Buckle") != null), "a strap for every piece");
            // the hammer's strap goes round its handle, much narrower than its head
            var hammer = packed.StrapFits[ItemCatalog.Hammer];
            Assert.Greater(hammer.w, 0f, "the hammer's slice read off its model");
            Assert.Less(hammer.y, 0.04f, "round the handle (a couple of centimetres), not the head");
            Assert.GreaterOrEqual(prefab.GetComponentsInChildren<Dangle>(true).Length, 2, "charms swing");
            Assert.IsTrue(backpack.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).All(r => r.sharedMaterial != null), "every pack part painted");
            // on its paws: the lowest point of the pack stays above its back, the head is about half a metre up
            Assert.AreEqual(0.45f, prefab.transform.InverseTransformPoint(head.position).y, 0.12f);
        }

        /// <summary>His face by parts: eyes and ears that turn, lids that blink, and a coat of three thicknesses by the distance.</summary>
        [Test]
        public void ThePrefabHasAFaceAndACoatForEveryDistance()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab);
            var face = prefab.GetComponent<StorageBotAnimator>().Face;
            Assert.IsNotNull(face, "his face");
            foreach (var (bone, side) in new[] { (face.EyeL, -1f), (face.EyeR, 1f), (face.EarL, -1f), (face.EarR, 1f) })
            {
                Assert.AreSame(face.Head, bone.parent, $"{bone.name} on his head");
                Assert.Greater(prefab.transform.InverseTransformPoint(bone.position).x * side, 0.02f, $"{bone.name} on its own side");
            }
            foreach (var shape in new[] { "Half", "Shut", "Smile", "Wide" })
                Assert.GreaterOrEqual(face.Lids.sharedMesh.GetBlendShapeIndex(shape), 0, $"his lids: {shape}");
            var eyes = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Eyes").sharedMaterial;
            Assert.LessOrEqual(eyes.GetColor("_EmissionColor").maxColorComponent, 0.15f, "eyes that shine in the dark are an enemy's");
            Assert.AreNotSame(eyes.GetTexture("_BaseMap"), eyes.GetTexture("_EmissionMap"), "the glint painted on them stays dark with the room");
            Assert.IsTrue(eyes.GetTexture("_EmissionMap") is { isDataSRGB: true }, "without its map, or with it read as plain numbers, the whole ball glows");

            var coats = prefab.GetComponentInChildren<LODGroup>(true).GetLODs();
            Assert.AreEqual(3, coats.Length, "near, across a room, far");
            long before = long.MaxValue;
            foreach (var coat in coats)
            {
                var fur = (SkinnedMeshRenderer)coat.renderers.Single(r => r.name.StartsWith("Fur"));
                Assert.AreEqual("Stealth/Hair", fur.sharedMaterial.shader.name);
                var points = fur.sharedMesh.colors32;
                Assert.Greater(points.Length, 0, "each tuft in its own colour");
                Assert.Less(points.Min(c => c.a), 30, "his white and his mask are plain");
                Assert.Greater(points.Max(c => c.a), 200, "his back is grizzled");
                Assert.AreEqual((1f, 1f), (fur.sharedMaterial.GetFloat("_ByPoint"), fur.sharedMaterial.GetFloat("_Spread")), "in those colours, and cut by the hairs' true cover: at one level a coat is stiff flakes");
                long now = fur.sharedMesh.GetIndexCount(0);
                Assert.Less(now, before * 0.5f, "thinner with the distance");
                before = now;
            }
            Assert.AreEqual(3, prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Count(r => r.name.StartsWith("Fur")), "no coat drawn from every distance");
            var whiskers = (SkinnedMeshRenderer)coats[0].renderers.Single(r => r.name == "Whiskers");
            Assert.AreEqual(1f, whiskers.sharedMaterial.GetFloat("_Thin"), "a whisker is thinner than a pixel: the shader keeps it whole");
            Assert.AreEqual(1f, whiskers.sharedMaterial.GetFloat("_Soft"), "… and paler by as much: blended");
            Assert.GreaterOrEqual(whiskers.sharedMaterial.renderQueue, (int)UnityEngine.Rendering.RenderQueue.Transparent);
            Assert.Greater(whiskers.sharedMesh.GetIndexCount(0) / 3, 300, "its ribbons have next to no breadth in the file: an import could drop them");
            foreach (var r in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.name.StartsWith("Fur") || r.name is "Whiskers" or "Eyes"))
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, $"{r.name}: his body casts his shadow");
            Assert.AreEqual(coats[0].renderers.Length + 2, coats.Sum(c => c.renderers.Length), "and they are seen near only");
            // the cap hangs on his kerchief's corner, before his breast
            var cap = prefab.GetComponentsInChildren<Dangle>(true).Single(d => d.transform.parent.name == "bib");
            Assert.Greater(prefab.transform.InverseTransformPoint(cap.transform.position).z, 0.2f);
            Assert.Greater(Vector3.Dot(prefab.transform.forward, cap.transform.parent.TransformDirection(cap.Off)), 0.7f, "it lies on his breast and does not swing into it");
            Assert.AreEqual(0f, Vector3.Dot(cap.Off, cap.RestDown), 1e-3f, "and hangs along it");
        }

        /// <summary>
        /// Shut, his lids cover his eyes; half shut, the upper one covers the upper half and the lower half looks out. (Its skin once ran away from
        /// its edge as it came down: a strip across the ball, and asleep his eyes were open.)
        /// </summary>
        [Test]
        public void HisLidsComeDownOverHisEyes()
        {
            var face = AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab).GetComponent<StorageBotAnimator>().Face;
            var eyes = face.EyeL.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Eyes");
            var lids = face.Lids.sharedMesh;
            var triangles = lids.triangles;
            Vector3[] open = lids.vertices, ball = eyes.sharedMesh.vertices;
            var moved = new Vector3[open.Length];
            Vector3[] With(string shape)
            {
                lids.GetBlendShapeFrameVertices(lids.GetBlendShapeIndex(shape), 0, moved, null, null);
                return open.Select((p, i) => p + moved[i]).ToArray();
            }
            // how far out a lid lies over the ball along a way out of its middle (0: no lid there)
            float Over(Vector3[] points, Vector3 middle, Vector3 way)
            {
                float far = 0f;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = points[triangles[i]] - middle, e1 = points[triangles[i + 1]] - middle - a, e2 = points[triangles[i + 2]] - middle - a, h = Vector3.Cross(way, e2);
                    float det = Vector3.Dot(e1, h);
                    if (Mathf.Abs(det) < 1e-14f) continue;
                    float u = -Vector3.Dot(a, h) / det;
                    var q = Vector3.Cross(-a, e1);
                    float v = Vector3.Dot(way, q) / det;
                    if (u >= 0f && v >= 0f && u + v <= 1f) far = Mathf.Max(far, Vector3.Dot(e2, q) / det);
                }
                return far;
            }
            foreach (var bone in new[] { face.EyeL, face.EyeR })
            {
                var bind = eyes.sharedMesh.bindposes[System.Array.IndexOf(eyes.bones, bone)].inverse;
                Vector3 middle = bind.GetColumn(3);
                var mine = ball.Where(p => (p - middle).magnitude < 0.03f).ToArray();
                float radius = (mine[0] - middle).magnitude;
                // (the ball is open at the back alone: its points' mean is ahead of its middle)
                Vector3 ahead = (mine.Aggregate(Vector3.zero, (sum, p) => sum + p) / mine.Length - middle).normalized;
                var level = face.Lids.transform.InverseTransformDirection(Vector3.up);
                var up = Vector3.ProjectOnPlane(level, ahead).normalized;
                Vector3 Tilted(float degrees) => Quaternion.AngleAxis(degrees, Vector3.Cross(ahead, up)) * ahead;
                Vector3[] shut = With("Shut"), half = With("Half");
                Assert.AreEqual(0f, Over(open, middle, ahead), $"{bone.name} open");
                for (float turn = -24f; turn <= 40f; turn += 8f) Assert.Greater(Over(shut, middle, Tilted(turn)), radius, $"{bone.name} shut, {turn} degrees up");
                for (float turn = 12f; turn <= 40f; turn += 7f) Assert.Greater(Over(half, middle, Tilted(turn)), radius, $"{bone.name} half shut, {turn} degrees up: under the lid");
                Assert.AreEqual(0f, Over(half, middle, Tilted(-14f)), $"{bone.name} half shut: he looks out under it");
            }
        }

        /// <summary>
        /// The Linus asleep in a car is a still model of its own: curled up as the take has him now (built before his last remodel, his ears lay beside
        /// his head), and of his lids' shapes only the shut one on (all of them on at once, his eyes looked out through his lids).
        /// </summary>
        [TestCase("Assets/_Game/Prefabs/Vehicles/Van.prefab")]
        [TestCase("Assets/_Game/Prefabs/Vehicles/Car.prefab")]
        public void AsleepInTheCarHeIsHimselfWithHisEyesShut(string car)
        {
            var asleep = AssetDatabase.LoadAssetAtPath<GameObject>(car).GetComponentInChildren<CarUpgradeLook>(true).KennelMule.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var lids = asleep.Single(r => r.name == "Lids");
            Assert.GreaterOrEqual(lids.sharedMesh.GetBlendShapeIndex("Shut"), 0, "his lids can shut");
            for (int i = 0; i < lids.sharedMesh.blendShapeCount; i++)
                Assert.AreEqual(lids.sharedMesh.GetBlendShapeName(i) == "Shut" ? 100f : 0f, lids.GetBlendShapeWeight(i), $"the lids' shape {lids.sharedMesh.GetBlendShapeName(i)}");
            var bot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab));
            try
            {
                var animator = bot.GetComponent<StorageBotAnimator>().Animator;
                animator.runtimeAnimatorController.animationClips.First(c => c.name == "Curl").SampleAnimation(animator.gameObject, 0f);
                var curled = bot.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Body").bones;
                var his = asleep.Single(r => r.name == "Body").bones;
                CollectionAssert.AreEqual(curled.Select(b => b.name), his.Select(b => b.name), "the same bones");
                for (int i = 0; i < his.Length; i++)
                {
                    Assert.Less(Vector3.Distance(curled[i].localPosition, his[i].localPosition), 1e-3f, $"{his[i].name} where the take has it: rebuild the car with him");
                    Assert.Less(Quaternion.Angle(curled[i].localRotation, his[i].localRotation), 0.5f, $"{his[i].name} turned as the take has it: rebuild the car with him");
                }
            }
            finally
            {
                Object.DestroyImmediate(bot);
            }
        }

        /// <summary>A skin's box stands still while his takes move him: with his eyes out of theirs, they were not drawn in a close look at his face.</summary>
        [Test]
        public void NoTakeTakesHisFaceOutOfTheBoxesHeIsDrawnBy()
        {
            var bot = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BotPrefab));
            try
            {
                var body = bot.GetComponent<StorageBotAnimator>();
                var skins = bot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var clip in body.Animator.runtimeAnimatorController.animationClips)
                for (int i = 0; i <= 8; i++)
                {
                    clip.SampleAnimation(body.Animator.gameObject, clip.length * i / 8f);
                    foreach (var skin in skins)
                    foreach (var part in new[] { body.Face.Head, body.Face.EyeL, body.Face.EyeR, body.Face.EarL })
                    {
                        var space = skin.rootBone != null ? skin.rootBone : skin.transform;
                        Assert.IsTrue(skin.localBounds.Contains(space.InverseTransformPoint(part.position)), $"{clip.name} at {i}/8: {part.name} is outside the box of {skin.name}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(bot);
            }
        }
    }
}
