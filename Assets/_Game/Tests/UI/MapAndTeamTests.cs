using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Tests
{
    /// <summary>Houses that grow with the run and the team, the shared map, pings and rebindable controls.</summary>
    public class MapAndTeamTests
    {
        [Test]
        public void TheTeamSizeIsPartOfTheHouse()
        {
            var a = new LevelInfo { Seed = 5, Index = 1, Players = 1 };
            var b = new LevelInfo { Seed = 5, Index = 1, Players = 3 };
            Assert.IsFalse(a.Equals(b), "a client rebuilds the house when the team size differs");
        }

        [Test]
        public void TheMapsPlanIsAsBigForItsMaskAsWhatItDraws()
        {
            // a mask culls a graphic by its rect: an empty one at the house's corner took the whole plan off the tablet
            var go = new GameObject("Plan", typeof(RectTransform));
            try
            {
                var plan = go.AddComponent<Stealth.UI.MapPlan>();
                var rects = new List<MapRect>
                {
                    new(MapPart.Floor, new Rect(4f, 6f, 10f, 2f)),
                    new(MapPart.Wall, new Rect(-3f, 1f, 4f, 1f), 90f),
                };
                var colors = Enumerable.Repeat(Color.white, System.Enum.GetValues(typeof(MapPart)).Length).ToArray();
                plan.Show(rects, 10f, colors);
                var rect = plan.rectTransform.rect; // (about the pivot: the plan's origin, where the drawn corners are measured from)
                Assert.AreEqual(-40f, rect.xMin, 0.01f, "the turned wall's left side");
                Assert.AreEqual(10f, rect.yMin, 0.01f);
                Assert.AreEqual(140f, rect.xMax, 0.01f);
                Assert.AreEqual(80f, rect.yMax, 0.01f);
                Assert.AreEqual(Vector2.zero, plan.rectTransform.anchoredPosition, "the origin has not moved");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ------------------------------------------------------------------ exploration

        [Test]
        public void EveryStaircaseIsMarkedWithTheWayItGoes()
        {
            var l = TestHouses.Sample.First(h => h.Floors >= 3);
            var map = new ExplorationMap(l);
            var marks = new List<(Vector2 at, bool up)>();
            MapSketch.StairMarks(map, 0, marks);
            Assert.IsEmpty(marks, "nothing seen yet");
            map.RevealAll();
            for (int floor = 0; floor < l.Floors; floor++)
            {
                MapSketch.StairMarks(map, floor, marks);
                Assert.AreEqual(l.Stairs.Count(s => s.Floor == floor), marks.Count(m => m.up), $"floor {floor}: one up mark a flight leaving it");
                Assert.AreEqual(l.Stairs.Count(s => s.Floor + 1 == floor), marks.Count(m => !m.up), $"floor {floor}: one down mark a flight arriving");
                for (int i = 0; i < marks.Count; i++)
                    for (int j = i + 1; j < marks.Count; j++)
                        Assert.Greater((marks[i].at - marks[j].at).magnitude, MapSketch.MarkApart * 0.99f, $"floor {floor}: two marks on one spot");
            }
            Assert.IsTrue(l.Stairs.Any(), "the house has stairs");
        }

        [Test]
        public void NothingIsSeenUntilSomebodyLooks()
        {
            var l = TestHouses.Get(7, 1);
            var map = new ExplorationMap(l);
            Assert.AreEqual(0f, map.RevealedShare(0));
            Assert.AreEqual(Mathf.CeilToInt((l.SizeX + 2f * ExplorationMap.Margin) / ExplorationMap.Tile), map.Width);
            var eye = l.Lobby.Center + Vector3.up * 1.6f;
            Assert.Greater(map.RevealAround(eye, 8f), 0);
            var tile = ExplorationMap.TileOf(eye);
            Assert.IsTrue(map.IsRevealed(0, tile.x, tile.y), "where you stand");
            Assert.AreEqual(0f, map.RevealedShare(1), "other floors stay dark");
            int version = map.Version;
            Assert.AreEqual(0, map.RevealAround(eye, 8f), "seen once");
            Assert.AreEqual(version, map.Version);
        }

        [Test]
        public void WallsHideTheNextRoomDoorsShowIt()
        {
            var l = TestHouses.Get(42, 2);
            int checkedWalls = 0, checkedDoors = 0;
            var plan = l.Plan;
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                if (w.Floor != 0 || w.RoomA < 0 || w.RoomB < 0 || w.Railing || w.Shaped || w.Length < 3f) continue;
                var mid = w.At(w.Length / 2f);
                var n = new Vector2(-w.Dir.y, w.Dir.x);
                var openings = plan.OpeningsOf(i);
                // straight through the middle of the wall: an opening there lets the view through, a wall does not
                bool through = ExplorationMap.CanSee(l, 0, mid - n * 0.6f, mid + n * 0.6f);
                // (an illusion wall of the hidden room is an opening the view does not pass)
                bool open = openings.Any(o => o.Kind == EdgeType.Open || o.Kind != EdgeType.Illusion && Mathf.Abs(o.At - w.Length / 2f) < LevelMetrics.ClearWidth(o.Width) / 2f - 0.05f);
                bool solid = !openings.Any(o => o.Kind == EdgeType.Open || Mathf.Abs(o.At - w.Length / 2f) < o.Width / 2f + 0.1f);
                if (open) { Assert.IsTrue(through, $"through the opening at {mid}"); checkedDoors++; }
                else if (solid) { Assert.IsFalse(through, $"through the wall at {mid}"); checkedWalls++; }
            }
            Assert.Greater(checkedWalls, 3);
            Assert.Greater(checkedDoors, 0);
            var lobby = l.Lobby.Center;
            Assert.IsFalse(ExplorationMap.CanSee(l, 0, new Vector2(lobby.x, lobby.z), new Vector2(-3f, -3f)), "nothing outside the house");
        }

        [Test]
        public void PassingADoorRevealsWhatIsSeenThroughIt()
        {
            int checkedDoors = 0;
            foreach (var l in TestHouses.Sample)
            {
                int seed = l.Seed;
                var plan = l.Plan;
                foreach (var o in plan.Openings)
                {
                    if (o.Kind != EdgeType.Door) continue;
                    var w = plan.Walls[o.Wall];
                    if (w.Floor != 0 || w.Railing || w.Shaped || w.RoomA < 0 || w.RoomB < 0) continue;
                    if (l.HiddenRoom >= 0 && (w.RoomA == l.HiddenRoom || w.RoomB == l.HiddenRoom)) continue; // plain doors only
                    var n = new Vector2(-w.Dir.y, w.Dir.x);
                    var door = w.At(o.At);
                    var eye = door - n * 1.2f;                                  // a step in front of the door
                    var through = door + n * 2.0f;                              // straight through it
                    var beside = w.At(o.At > w.Length / 2f ? o.At - 2.6f : o.At + 2.6f) + n * 0.4f; // behind the wall next to it
                    if (!plan.IsInside(0, eye) || !plan.IsInside(0, through) || !plan.IsInside(0, beside)) continue;
                    if (!plan.CanSee(0, eye, through) || plan.CanSee(0, eye, beside)) continue;
                    // another doorway in the same wall near the spot behind it would show it (dense hospital corridors)
                    float along = o.At > w.Length / 2f ? o.At - 2.6f : o.At + 2.6f;
                    if (along < 0.3f || along > w.Length - 0.3f) continue; // past the wall's end: round the corner, not behind it
                    if (plan.Openings.Any(x => x.Wall == o.Wall && !x.Equals(o) && Mathf.Abs(x.At - along) < 2.2f)) continue;
                    var map = new ExplorationMap(l);
                    map.RevealAround(new Vector3(eye.x, 1.6f, eye.y), 14f);
                    var t = ExplorationMap.TileOf(new Vector3(through.x, 0f, through.y));
                    var b = ExplorationMap.TileOf(new Vector3(beside.x, 0f, beside.y));
                    Assert.IsTrue(map.IsRevealed(0, t.x, t.y), $"seed {seed}: the room through the door at {through}");
                    Assert.IsFalse(map.IsRevealed(0, b.x, b.y), $"seed {seed}: behind the wall at {beside}");
                    if (++checkedDoors >= 12) return;
                }
            }
            Assert.Greater(checkedDoors, 2);
        }

        [Test]
        public void OutsideTheMapOpensOnlyCloseBy()
        {
            var l = TestHouses.Get(7, 1);
            var map = new ExplorationMap(l);
            var eye = new Vector3(-3f, 1.6f, l.SizeZ / 2f); // in the yard, 3 m off the building's side
            Assert.Greater(map.RevealAround(eye, 14f, 4f), 0, "the yard round the player opens");
            var here = ExplorationMap.TileOf(eye);
            Assert.IsTrue(map.IsRevealed(0, here.x, here.y));
            var far = ExplorationMap.TileOf(eye + new Vector3(0f, 0f, 6f));
            Assert.IsFalse(map.IsRevealed(0, far.x, far.y), "not far in the gas");
            var rects = new List<MapRect>();
            MapSketch.Build(map, 0, null, rects);
            Assert.IsTrue(rects.Any(r => r.Part == MapPart.Ground), "the yard is drawn as ground");
        }

        [Test]
        public void TheHouseHasAMadeUpCompanyName()
        {
            string a = HouseKinds.Title(7, HouseKind.Office);
            Assert.AreEqual(a, HouseKinds.Title(7, HouseKind.Office), "the same house, the same name");
            StringAssert.StartsWith("Офис ", a);
            StringAssert.Contains("«", a);
            var names = new HashSet<string>();
            for (int s = 0; s < 40; s++) names.Add(HouseKinds.Title(s, HouseKind.DataCenter));
            Assert.Greater(names.Count, 20, "houses get different companies");
        }

        [Test]
        public void StairLooksSuitTheFamily()
        {
            foreach (Stealth.Configs.ModelFamily f in System.Enum.GetValues(typeof(Stealth.Configs.ModelFamily)))
            {
                var options = StairStyles.For(f);
                var seen = new HashSet<StairStyle>();
                for (int s = 0; s < 200; s++)
                {
                    var pick = StairStyles.Pick(f, s);
                    CollectionAssert.Contains(options, pick, $"{f}");
                    seen.Add(pick);
                }
                Assert.AreEqual(options.Length, seen.Count, $"{f}: every suitable look turns up");
                Assert.AreEqual(StairStyles.Pick(f, 42), StairStyles.Pick(f, 42));
            }
            Assert.AreEqual(StairStyles.Count, System.Enum.GetValues(typeof(StairStyle)).Length);
        }

        [Test]
        public void PeersMergeWhatTheOthersSaw()
        {
            var l = TestHouses.Get(1, 0);
            var server = new ExplorationMap(l);
            var client = new ExplorationMap(l);
            var ground = l.Rooms.Where(r => r.Floor == 0).OrderBy(r => r.Center.x + r.Center.z).ToList();
            server.RevealAround(ground[0].Center + Vector3.up, 8f);
            client.RevealAround(ground[ground.Count - 1].Center + Vector3.up, 8f);
            float before = client.RevealedShare(0);
            for (int i = 0; i < server.ChunkCount; i++) client.Merge(i, server.Chunk(i));
            Assert.Greater(client.RevealedShare(0), before);
            Assert.GreaterOrEqual(client.RevealedShare(0), server.RevealedShare(0), "bits are only added");
            for (int i = 0; i < server.ChunkCount; i++) Assert.IsFalse(client.Merge(i, server.Chunk(i)), "twice changes nothing");
        }

        [Test]
        public void TheMapDrawsOnlyWhatWasSeen()
        {
            var l = TestHouses.Get(7, 1);
            var map = new ExplorationMap(l);
            var rects = new List<MapRect>();
            MapSketch.Build(map, 0, null, rects);
            Assert.IsEmpty(rects, "nothing seen, nothing drawn");

            var room = l.HatchPosition; // the plant room off the lobby, the way in
            map.RevealAround(room + Vector3.up * 1.6f, 8f);
            var props = new List<MapProp>
            {
                new() { Floor = 0, Kind = PropKind.Desk, Area = new Rect(room.x - 1f, room.z - 1f, 2f, 1f) },
                new() { Floor = 0, Kind = PropKind.Desk, Area = new Rect(-50f, -50f, 1f, 1f) }, // far away: unseen
            };
            MapSketch.Build(map, 0, props, rects);
            Assert.IsTrue(rects.Any(r => r.Part == MapPart.Floor));
            Assert.IsTrue(rects.Any(r => r.Part == MapPart.Wall), "the walls of the room");
            Assert.AreEqual(1, rects.Count(r => r.Part == MapPart.Prop), "only the furniture that was seen");
            Assert.AreEqual(1, rects.Count(r => r.Part == MapPart.Hatch), "the plant room has the way in");
            Assert.AreEqual(0, rects.Count(r => r.Part == MapPart.ExitHatch), "the exit hatch is not seen yet");
            map.RevealAround(l.ExitHatchPosition + Vector3.up * 1.6f, 6f);
            MapSketch.Build(map, 0, props, rects);
            Assert.AreEqual(1, rects.Count(r => r.Part == MapPart.ExitHatch), "once seen, the way out is on the map too, in its own colour");
            // Floor runs are merged: far fewer rectangles than tiles.
            int tiles = Mathf.RoundToInt(map.RevealedShare(0) * map.Width * map.Height);
            Assert.Less(rects.Count(r => r.Part == MapPart.Floor), tiles);
            foreach (var r in rects.Where(r => r.Part == MapPart.Wall))
                Assert.IsTrue(Mathf.Approximately(r.Area.width, MapSketch.WallWidth) || Mathf.Approximately(r.Area.height, MapSketch.WallWidth) || r.Angle != 0f);
        }

        // ------------------------------------------------------------------ pings

        [Test]
        public void OneHerePingPerPlayerAndTheyExpire()
        {
            var board = new PingBoard();
            board.Add(new TeamPing { Owner = 1, Kind = PingKind.Here, Position = Vector3.zero, Until = 5f });
            board.Add(new TeamPing { Owner = 1, Kind = PingKind.Here, Position = Vector3.one, Until = 6f });
            board.Add(new TeamPing { Owner = 2, Kind = PingKind.Here, Position = Vector3.one, Until = 6f });
            board.Add(new TeamPing { Owner = 1, Kind = PingKind.Enemy, Target = 40, Until = 9f });
            board.Add(new TeamPing { Owner = 2, Kind = PingKind.Enemy, Target = 40, Until = 10f });
            Assert.AreEqual(3, board.Active.Count, "a new ping replaces the player's old one; a robot is marked once");
            Assert.AreEqual(Vector3.one, board.Active.First(p => p.Owner == 1 && p.Kind == PingKind.Here).Position);
            board.Expire(7f);
            Assert.AreEqual(1, board.Active.Count);
            Assert.AreEqual(PingKind.Enemy, board.Active[0].Kind);
        }

        [Test]
        public void AKnockedOutPlayerCallsForHelpOnceAtATime()
        {
            var board = new PingBoard();
            Assert.IsFalse(board.Calling(1));
            board.Add(new TeamPing { Owner = 1, Kind = PingKind.Help, Position = Vector3.zero, Until = 12f });
            board.Add(new TeamPing { Owner = 1, Kind = PingKind.Help, Position = Vector3.zero, Until = 14f });
            board.Add(new TeamPing { Owner = 1, Kind = PingKind.Here, Position = Vector3.one, Until = 6f });
            Assert.IsTrue(board.Calling(1));
            Assert.IsFalse(board.Calling(2));
            Assert.AreEqual(1, board.Active.Count(p => p.Kind == PingKind.Help), "a new call replaces the old one");
            board.Expire(15f);
            Assert.IsFalse(board.Calling(1), "it lasts a while, then the body is out of sight again");
        }

        [Test]
        public void CalloutsCannotBeSpammed()
        {
            var board = new PingBoard();
            Assert.IsTrue(board.TryCallout(1, 0f, 0.5f));
            Assert.IsFalse(board.TryCallout(1, 0.2f, 0.5f));
            Assert.IsTrue(board.TryCallout(2, 0.2f, 0.5f), "per player");
            Assert.IsTrue(board.TryCallout(1, 0.6f, 0.5f));
        }

        // ------------------------------------------------------------------ controls

        [Test]
        public void EveryActionHasADefaultKeyAndATitle()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(GameAction)).Length, Controls.All.Length);
            for (int i = 0; i < Controls.All.Length; i++)
            {
                var info = Controls.All[i];
                Assert.AreEqual(i, (int)info.Action, "listed in enum order");
                Assert.IsFalse(info.Default.IsNone, info.Title);
                Assert.IsNotEmpty(info.Title);
            }
            Assert.AreEqual("F4", Controls.Name(Controls.All[(int)GameAction.Cheats].Default), "the cheat panel's key is listed (the styles are its page: no F8)");
        }

        [Test]
        public void DefaultsDoNotClashExceptOnPurpose()
        {
            Controls.ResetToDefaults();
            foreach (var info in Controls.All)
                Assert.IsFalse(Controls.Conflicts(info.Action, out var other), $"{info.Title} vs {other}");
        }

        [Test]
        public void RebindingRenamesThePrompts()
        {
            Controls.ResetToDefaults();
            try
            {
                Assert.AreEqual("E", Controls.Label(GameAction.Interact));
                Controls.Set(GameAction.Interact, KeyBinding.Of(Key.G));
                Assert.AreEqual("G", Controls.Label(GameAction.Interact));
                Assert.AreEqual(KeyBinding.Of(Key.G), Stealth.UI.HintRules.Collect(new Stealth.UI.PromptContext { Playing = true, CanRevive = true }, new System.Collections.Generic.List<Stealth.UI.Hint>())[^1].Key);
                Controls.Set(GameAction.Ping, KeyBinding.MouseButton(4));
                Assert.AreEqual("Мышь 5", Controls.Label(GameAction.Ping));
                Controls.Set(GameAction.PingAlt, KeyBinding.Of(Key.G));
                Assert.IsTrue(Controls.Conflicts(GameAction.PingAlt, out var other));
                Assert.AreEqual(GameAction.Interact, other);
                Assert.AreEqual("Пробел", Controls.Name(KeyBinding.Of(Key.Space)));
                Assert.AreEqual("5", Controls.Name(KeyBinding.Of(Key.Digit5)));
            }
            finally
            {
                Controls.ResetToDefaults();
            }
        }

        [Test]
        public void MapLabelsByTheEdgeLeanInwards()
        {
            var extent = new Vector2(800f, 600f);
            Assert.AreEqual((0, -1), Stealth.UI.MapView.LabelPlace(new Vector2(400f, 300f), extent, 30f), "in the middle: centred under the icon");
            Assert.AreEqual((1, 1), Stealth.UI.MapView.LabelPlace(new Vector2(10f, 10f), extent, 30f), "bottom left corner: to the right, above");
            Assert.AreEqual((-1, -1), Stealth.UI.MapView.LabelPlace(new Vector2(790f, 590f), extent, 30f), "top right corner: to the left, under");
        }

        [Test]
        public void AMapLabelKeepsOffTheWallsInk()
        {
            var extent = new Vector2(800f, 600f);
            var at = new Vector2(400f, 300f);
            // a wall running under the mark, where the words would go: they go over it instead
            var under = new System.Collections.Generic.List<Rect> { new(300f, 282f, 200f, 6f) };
            Assert.AreEqual((0, 1), Stealth.UI.MapView.LabelPlace(at, extent, 30f, 1f, under), "a wall under the mark: the words over it");
            // walls under and over: level with the mark, to the right
            var both = new System.Collections.Generic.List<Rect> { new(300f, 282f, 200f, 6f), new(300f, 311f, 200f, 6f) };
            Assert.AreEqual((1, 0), Stealth.UI.MapView.LabelPlace(at, extent, 30f, 1f, both), "walls under and over: to the right");
            // and a wall to the right as well: to the left
            both.Add(new Rect(420f, 290f, 6f, 20f));
            Assert.AreEqual((-1, 0), Stealth.UI.MapView.LabelPlace(at, extent, 30f, 1f, both), "and one to the right: to the left");
            // wherever it lands, the words' box shares nothing with the ink
            foreach (var walls in new[] { under, both })
            {
                var box = Stealth.UI.MapView.LabelBox(at, Stealth.UI.MapView.LabelPlace(at, extent, 30f, 1f, walls), 30f);
                Assert.IsFalse(walls.Any(w => w.Overlaps(box)), "the words lie on a wall");
            }
        }

        [Test]
        public void TheHatchesLabelsOnTheMapOfAWholeHouseLieOnNoWall()
        {
            // the play's case: "way in" and "way out" ran across the black wall lines of the map terminal's plan
            int crossed = 0, marks = 0;
            var which = new System.Collections.Generic.List<string>();
            foreach (var l in TestHouses.Corpus(12))
            {
                var map = new ExplorationMap(l);
                map.RevealAll();
                var sketch = new System.Collections.Generic.List<MapRect>();
                MapSketch.Build(map, 0, null, sketch);
                float scale = Mathf.Min(900f / l.SizeX, 600f / l.SizeZ) * 0.92f;
                var walls = new System.Collections.Generic.List<Rect>();
                Stealth.UI.MapView.InkOf(sketch, scale, walls);
                Assert.IsNotEmpty(walls);
                foreach (var hatch in new[] { l.HatchPosition, l.ExitHatchPosition })
                {
                    var at = new Vector2(hatch.x, hatch.z) * scale;
                    var extent = new Vector2(l.SizeX, l.SizeZ) * scale;
                    var box = Stealth.UI.MapView.LabelBox(at, Stealth.UI.MapView.LabelPlace(at, extent, 22f, 1f, walls), 22f);
                    marks++;
                    // (the ink itself: the list has a pixel and a half of air round every wall)
                    var words = Rect.MinMaxRect(box.xMin + 2f, box.yMin + 2f, box.xMax - 2f, box.yMax - 2f);
                    if (walls.Any(w => w.Overlaps(words))) { crossed++; which.Add($"{l.Seed}/{l.LevelIndex} {l.PlanKind} at {hatch.x:0},{hatch.z:0}"); }
                }
            }
            // (a hatch in a closet may have no free side at all: rare)
            Assert.LessOrEqual(crossed, marks / 10, $"{crossed} of {marks} hatch labels lie across a wall: {string.Join("; ", which)}");
        }
    }
}
