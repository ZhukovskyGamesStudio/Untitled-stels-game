using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// A list of everything in the house (its doors, items, robots, lamps) is gone through only where every one of them is
    /// the answer. What is under the crosshair is a cast, what is near a point an overlap, what has a number a lookup, what
    /// changed says so itself (the stealth-code skill: "A list is walked only when every one in it is needed").
    /// </summary>
    public class WholeListWalkTests
    {
        const string Scripts = "Assets/_Game/Scripts";

        static readonly Regex Walk = new(
            @"\bin\s+(?:\w+\.)*(?:Detector|AutoDoor|WorldItem|Interactable|Storage|SafeBox|SecurityTerminal|LightSource|RoomLight|EquipmentLight|RobotController)\.(?:All|Robots)\b"
            + @"|\b(?:Detector|AutoDoor|WorldItem|Interactable|Storage|SafeBox|SecurityTerminal|LightSource|RoomLight|RobotController)\.(?:All|Robots)\.(?:First|Any|Where|OfType|Select|OrderBy|Min|Max|Single|Last)");

        /// <summary>The places where all of them are needed: how many such loops, and why.</summary>
        static readonly Dictionary<string, (int count, string why)> Needed = new()
        {
            // all of them are the answer, at an event
            ["Game/GameManager.cs"] = (2, "the cheat that switches every robot off; an alarm asks each robot whether it answers"),
            ["Game/Manager/GameFeatures.cs"] = (3, "the stunner takes every device; an overload, every robot resting in the room; a speaker calls the nearest robot"),
            ["Game/Manager/GameStarts.cs"] = (3, "a house taken down: everything lying in it goes"),
            ["Game/Manager/GameStocking.cs"] = (1, "the house is stocked: every drawer gets its loot"),
            ["Game/Manager/GameCamp.cs"] = (1, "is a reactor part anywhere: once a house"),
            ["Game/Manager/GameCaptives.cs"] = (1, "someone went down: the nearest carrier of all is sent"),
            ["Game/Manager/GameLocks.cs"] = (1, "the house's one door terminal, at a press"),
            ["Enemies/Robot/RobotRoles.cs"] = (1, "a robot goes to charge: which docks are spoken for"),
            ["Player/Parts/PlayerCallouts.cs"] = (1, "a press of Q that hit nothing: the nearest to the crosshair of all in sight"),
            ["Level/ActiveLevel.cs"] = (1, "a house starts: the sky's light is turned"),
            ["Level/VisualStyles.cs"] = (1, "a style is put on: the sky's light is tinted"),
            ["Level/ShadowRests.cs"] = (2, "a merge is done: every door and cupboard is followed"),
            ["Level/RoomCulling.cs"] = (1, "a house starts: each door's opening is found"),
            ["Level/StillLamps.cs"] = (1, "a lamp settles: the first house lamp to copy from"),
            ["Level/LampBake.cs"] = (2, "a house's lamp shadows are baked: every ceiling lamp and, for the light through the doorways, every door, once a house"),
            // a sum or the nearest over the whole house
            ["Game/Manager/GameSewer.cs"] = (1, "the fuel left in the house is a sum over it (only while the team is short)"),
            ["Game/StorageBot.cs"] = (1, "the mule asks, at one point of its way, who watches the room below"),
            ["Items/FinderBlink.cs"] = (2, "the fuel finder in the hand: the nearest loot of the whole house"),
            ["Enemies/Perception.cs"] = (2, "the light on a player is a sum over the lamps (out of reach: one subtraction)"),
            // drawn now, each of them
            ["Audio/AudioDirector.cs"] = (1, "each robot's voice timers"),
            ["Enemies/FieldContours.cs"] = (1, "the zones of sight in view"),
            ["Enemies/Robot/RobotFeud.cs"] = (1, "the nurse looks at the other robots"),
            ["Level/BodyShades.cs"] = (1, "the nearest bodies shade the floor, every frame: they move"),
            ["Level/MoverShadows.cs"] = (1, "the robots near the eye cast in the fixtures' own maps, every frame: they move"),
            ["Level/HauntedSight.cs"] = (1, "a hallucination shows every robot as a person"),
            ["Level/ContactShadows.cs"] = (1, "the lamps nearest the eye"),
            ["Level/LightBudget.cs"] = (1, "a room's reflection picture is taken: the faces of the ceiling lamps in its sight are left out of it"),
            ["Level/RoomProbeField.cs"] = (1, "each room's light, a sum over its lamps"),
            ["Level/RoomGIField.cs"] = (3, "the house's light is solved: every lamp (one of the three is the development read-out of a room's lamps, BalanceOf)"),
            ["Level/SecurityTerminal.cs"] = (1, "the list a terminal shows: all of them"),
            ["UI/MapView.cs"] = (4, "the open map shows them all"),
            ["UI/TerminalScreens.cs"] = (2, "the house's two or three map terminals: the nearest one, and once a house the one drawn ahead"),
        };

        [Test]
        public void TheWholeListIsWalkedOnlyWhereAllAreNeeded()
        {
            var found = new Dictionary<string, int>();
            foreach (var file in Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories))
            {
                var name = file.Replace('\\', '/').Substring(Scripts.Length + 1);
                if (name.StartsWith("Dev/")) continue;
                int n = File.ReadAllLines(file).Count(l => !l.TrimStart().StartsWith("//") && Walk.IsMatch(l));
                if (n > 0) found[name] = n;
            }
            var wrong = found.Where(f => !Needed.TryGetValue(f.Key, out var k) || k.count != f.Value).Select(f => $"{f.Key}: {f.Value}")
                .Concat(Needed.Keys.Where(k => !found.ContainsKey(k)).Select(k => $"{k}: none any more")).OrderBy(s => s);
            Assert.IsEmpty(wrong, "a loop over a whole list of the house's things: take the direct way (a cast, an overlap, a lookup, being told), or, if all of them are the answer, say why here");
        }
    }
}
