using System.Linq;
using NUnit.Framework;
using Stealth.Audio;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Tests
{
    /// <summary>Robots and devices made of parts (Docs/RobotComposition.md): a shell without a model, put together from its definition.</summary>
    public class RobotPartsTests
    {
        const string GuardPath = "Assets/_Game/Prefabs/Robots/RobotGuard.prefab";

        static GameObject Guard => AssetDatabase.LoadAssetAtPath<GameObject>(GuardPath);

        [Test]
        public void TheGuardsShellHoldsNoModel()
        {
            var shell = Guard;
            var parts = shell.GetComponent<RobotParts>();
            Assert.IsNotNull(parts, "the guard is made of parts");
            Assert.IsNotNull(parts.Definition, "its shell names its definition");
            Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), "no model in the shell: the body brings it");
            Assert.IsNull(shell.GetComponentInChildren<ProceduralLegs>(true), "no legs in the shell");
            Assert.IsNull(shell.GetComponentInChildren<RobotBody>(true), "no body in the shell");
            Assert.IsNull(shell.GetComponent<RobotController>().Profile, "no behaviour in the shell: the definition's");
        }

        [Test]
        public void AssemblingGivesTheGuardEveryPart()
        {
            var definition = Guard.GetComponent<RobotParts>().Definition;
            using var robot = new AssembledRobot(Guard);
            var go = robot.Go;
            var rc = go.GetComponent<RobotController>();
            var body = go.GetComponent<RobotParts>().Body;
            Assert.IsNotNull(body);
            Assert.AreEqual(go.transform, body.transform.parent, "the body hangs under the shell");
            Assert.AreSame(definition.Behaviour, rc.Profile, "its behaviour");
            Assert.AreSame(definition.Animation.Settings, rc.Animation, "its animation set");
            Assert.AreSame(definition.Sounds, rc.Sounds, "its sound set");
            Assert.AreEqual(definition.Faction, rc.Faction, "its faction");

            var anim = go.GetComponent<RobotAnimator>();
            Assert.AreSame(body.Model, anim.Model, "the animator moves the body's model");
            Assert.IsTrue(anim.HasDragArm, "the guard drags a body by an ankle");
            Assert.AreSame(body.Eye, rc.Eye);
            Assert.AreSame(body.Point, rc.Point);
            Assert.AreSame(body.StatusLight, rc.Status.Light);
            Assert.IsNotNull(rc.CargoMesh, "the cage key's slot at its belt");
            Assert.AreEqual(2, go.GetComponentInChildren<ProceduralLegs>(true).Legs.Length, "it walks on its two legs");

            var capsule = go.GetComponent<CapsuleCollider>();
            Assert.AreEqual(body.Radius, capsule.radius, 1e-5f);
            Assert.AreEqual(body.CenterY, capsule.center.y, 1e-5f);
            Assert.AreEqual(body.Radius, go.GetComponent<NavMeshAgent>().radius, 1e-5f);

            foreach (var gauge in go.GetComponentsInChildren<BatteryGauge>(true)) Assert.AreSame(rc, gauge.Robot, "its battery shows its own charge");
            // (Unity's == : an empty clip field is Unity's null, the source's clip a real one)
            Assert.IsTrue(definition.Sounds.Motor == go.GetComponent<LoopSound>().Source.clip, "its motor (none: its voice says what it does)");
            var voice = go.GetComponent<GuardSounds>();
            Assert.AreSame(definition.Sounds.Patrolling, voice.Patrolling);
            Assert.AreSame(definition.Sounds.Chasing, voice.Chasing);
            Assert.AreSame(definition.Sounds.Charging, voice.Charging);

            Assert.AreSame(body, go.GetComponent<RobotParts>().Assemble(), "putting it together twice changes nothing");
            Assert.AreEqual(1, go.GetComponentsInChildren<RobotBody>(true).Length);
        }

        [Test]
        public void AnotherBehaviourChangesTheRobotWithoutRebuildingIt()
        {
            var definition = Guard.GetComponent<RobotParts>().Definition;
            var blind = Object.Instantiate(definition.Behaviour);
            blind.Senses.HasEyes = false;
            var changed = Object.Instantiate(definition);
            changed.Behaviour = blind;
            var go = Object.Instantiate(Guard);
            try
            {
                go.GetComponent<RobotParts>().Definition = changed;
                go.GetComponent<RobotParts>().Assemble();
                var rc = go.GetComponent<RobotController>();
                Assert.AreSame(blind, rc.Profile);
                Assert.IsEmpty(rc.Status.Renderers, "a blind guard's lens does not glow blue");
                var body = go.GetComponent<RobotParts>().Body;
                foreach (var lens in body.Lens) CollectionAssert.Contains(rc.Status.Ears, lens, "its lens is a lamp like the rest");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(changed);
                Object.DestroyImmediate(blind);
            }
        }

        [Test]
        public void EveryDefinitionNamesAllItsPartsAndItsRostersFaction()
        {
            int shells = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Robots" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var parts = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<RobotParts>();
                if (parts == null) continue;
                shells++;
                var d = parts.Definition;
                Assert.IsNotNull(d, path);
                Assert.IsNotNull(d.Body, $"{path}: a body");
                Assert.IsNotNull(d.Animation, $"{path}: an animation set");
                Assert.IsNotNull(d.Behaviour, $"{path}: a behaviour");
                Assert.IsNotNull(d.Sounds, $"{path}: a sound set");
                // the level generator still reads the roster's table (Core): the two must agree until it reads the definitions
                var kind = parts.GetComponent<Detector>().Kind;
                Assert.AreEqual(RobotRoster.FactionOf(kind), d.Faction, $"{path}: its faction is the roster's");
            }
            Assert.GreaterOrEqual(shells, 1, "the guard at least");
        }

        const string NursePath = "Assets/_Game/Prefabs/Robots/RobotNurse.prefab";

        [Test]
        public void TheNurseHasThreeLooksAndEachGivesHerEveryPart()
        {
            var first = AssetDatabase.LoadAssetAtPath<GameObject>(NursePath).GetComponent<RobotParts>();
            var traits = first.Definition.Behaviour.Traits;
            Assert.IsTrue(traits.FightsServants && traits.KeepsToRoom && traits.CarriesPlayers, "her bay, her patients, her grudge");
            Assert.AreEqual(AttackKind.Sedate, traits.Attack, "the syringe is for players");
            Assert.IsFalse(traits.CanUseStairs, "one wheel: her floor only");
            var lines = first.Definition.Sounds.Lines;
            Assert.IsNotNull(lines, "she talks her own talk, not the guards' (Tools/Audio/nurse_voices.py)");
            foreach (Stealth.Audio.RobotLine line in System.Enum.GetValues(typeof(Stealth.Audio.RobotLine)))
                if (line != Stealth.Audio.RobotLine.None)
                    Assert.Greater(lines.Of(line).Length, 1, $"several takes of «{line}»");

            foreach (var (shellName, bodyName) in new[] { ("RobotNurse", "RobotNurseBody"), ("RobotNurseCorset", "RobotNurseCorsetBody"), ("RobotNurseMicro", "RobotNurseMicroBody") })
            {
                var shell = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Robots/{shellName}.prefab");
                Assert.IsNotNull(shell, shellName);
                var parts = shell.GetComponent<RobotParts>();
                Assert.IsNotNull(parts, $"{shellName} is made of parts");
                Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), $"{shellName}: no model in the shell, the body brings it");
                Assert.AreEqual(RobotKind.Nurse, shell.GetComponent<Detector>().Kind, $"{shellName} is a nurse");
                var d = parts.Definition;
                Assert.AreEqual(Faction.Renegade, d.Faction, $"{shellName}: on her own");
                // one robot in three looks: everything but the body is the same asset, so tuning one tunes both
                Assert.AreSame(first.Definition.Behaviour, d.Behaviour, $"{shellName}: the same behaviour");
                Assert.AreSame(first.Definition.Animation, d.Animation, $"{shellName}: the same animation set");
                Assert.AreSame(first.Definition.Sounds, d.Sounds, $"{shellName}: the same sounds");

                var body = d.Body;
                Assert.AreEqual(bodyName, body.name, $"{shellName}: her own body");
                Assert.IsNotNull(body.DragUpper, $"{bodyName}: the arm she drags a body with");
                Assert.IsNotNull(body.DragFore, bodyName);
                Assert.IsNotNull(body.ToolUpper, $"{bodyName}: the arm with the syringe");
                Assert.IsNotNull(body.ToolFore, bodyName);
                Assert.IsTrue(body.ToolFore.GetComponentsInChildren<Renderer>(true).Any(r => r.name.StartsWith("Serum")), $"{bodyName}: the syringe moves with her forearm");
                Assert.IsNotNull(body.WeaponStowed, $"{bodyName}: the hammer on her belt");
                Assert.IsNotNull(body.WeaponDrawn, $"{bodyName}: the hammer in her hand");
                Assert.IsTrue(body.WeaponStowed.activeSelf, $"{bodyName}: on the belt until she is after a robot");
                Assert.IsFalse(body.WeaponDrawn.activeSelf, $"{bodyName}: not in her hand until then");
                Assert.IsTrue(body.WeaponDrawn.transform.IsChildOf(body.DragFore), $"{bodyName}: the drawn hammer moves with the hand that swings it");
                Assert.AreEqual(1, body.Lens.Length, $"{bodyName}: she sees with a lens of her own");
                Assert.IsNull(body.GetComponentInChildren<ProceduralLegs>(true), $"{bodyName}: no legs");
                Assert.AreEqual(1, body.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("AccentWheel") && t.name.EndsWith(RobotAnimator.PivotSuffix)), $"{bodyName}: one wheel");

                using var robot = new AssembledRobot(shell);
                var anim = robot.Go.GetComponent<RobotAnimator>();
                Assert.IsTrue(anim.HasDragArm && anim.HasToolArm, $"{shellName}: both arms reach the animator");
                Assert.IsNotNull(anim.WeaponDrawn, shellName);
                Assert.IsNotNull(anim.WeaponStowed, shellName);
            }
        }

        const string MotionPath = "Assets/_Game/Prefabs/Sensors/SensorMotion.prefab";

        static GameObject Motion => AssetDatabase.LoadAssetAtPath<GameObject>(MotionPath);

        [Test]
        public void TheMotionSensorsShellHoldsNoModel()
        {
            var shell = Motion;
            var parts = shell.GetComponent<DeviceParts>();
            Assert.IsNotNull(parts, "the motion sensor is made of parts");
            Assert.IsNotNull(parts.Definition, "its shell names its definition");
            Assert.IsEmpty(shell.GetComponentsInChildren<Renderer>(true), "no model in the shell: the body brings it");
            Assert.IsNull(shell.GetComponentInChildren<DeviceBody>(true), "no body in the shell");
            Assert.IsNull(shell.GetComponent<MotionSensor>().Profile, "no behaviour in the shell: the definition's");
        }

        [Test]
        public void AssemblingGivesTheMotionSensorEveryPart()
        {
            var definition = Motion.GetComponent<DeviceParts>().Definition;
            using var device = new AssembledRobot(Motion);
            var go = device.Go;
            var m = go.GetComponent<MotionSensor>();
            var body = go.GetComponent<DeviceParts>().Body;
            Assert.IsNotNull(body);
            Assert.AreEqual(go.transform, body.transform.parent, "the body hangs under the shell");
            Assert.AreSame(definition.Behaviour, m.Profile, "its behaviour");
            Assert.AreSame(definition.Sounds, m.Sounds, "its sound set");
            Assert.AreEqual(definition.Faction, m.Faction, "its faction");
            Assert.AreSame(body.Model, go.GetComponent<RobotAnimator>().Model);
            Assert.AreSame(body.Point, m.Point);
            Assert.IsNull(m.Status.Light, "its zone shows where it looks: no light of its own");
            CollectionAssert.AreEqual(body.Lens, m.Status.Renderers, "its eyes glow in its phase's colour");
            Assert.AreEqual(4, body.Lens.Length, "an eye per head");

            var rig = body.GetComponent<MotionSensorRig>();
            Assert.IsNotNull(rig, "its heads and necks are the body's");
            Assert.AreSame(rig.Heads, m.Heads);
            Assert.AreSame(rig.Necks, m.Necks);
            Assert.AreEqual(4, m.Heads.Length);
            Assert.AreEqual(4, m.Necks.Length);
            foreach (var h in m.Heads) Assert.IsNotNull(h);
            foreach (var n in m.Necks) Assert.GreaterOrEqual(n.Segments.Length, 2, "a neck of ring segments");

            // its parts are one skinned mesh (but for the eyes): a draw per part was 136 in every pass
            var skin = body.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.IsNotNull(skin, "the hub, the necks and the heads in one mesh");
            foreach (var h in m.Heads) CollectionAssert.Contains(skin.bones, h, "each head moves its part of it");
            foreach (var n in m.Necks) foreach (var s in n.Segments) CollectionAssert.Contains(skin.bones, s, "and each neck segment its own");
            Assert.LessOrEqual(body.GetComponentsInChildren<Renderer>(true).Sum(r => r.sharedMaterials.Length), 12, "draws of one sensor in a pass");

            Assert.AreSame(body, go.GetComponent<DeviceParts>().Assemble(), "putting it together twice changes nothing");
            Assert.AreEqual(1, go.GetComponentsInChildren<DeviceBody>(true).Length);
        }

        [Test]
        public void EveryDeviceDefinitionNamesAllItsPartsAndItsRostersFaction()
        {
            int shells = 0;
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Robots", "Assets/_Game/Prefabs/Sensors" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var parts = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<DeviceParts>();
                if (parts == null) continue;
                shells++;
                var d = parts.Definition;
                Assert.IsNotNull(d, path);
                Assert.IsNotNull(d.Body, $"{path}: a body");
                Assert.IsNotNull(d.Behaviour, $"{path}: a behaviour");
                Assert.IsNotNull(d.Sounds, $"{path}: a sound set");
                var kind = parts.GetComponent<Detector>().Kind;
                Assert.AreEqual(RobotRoster.FactionOf(kind), d.Faction, $"{path}: its faction is the roster's");
            }
            Assert.GreaterOrEqual(shells, 1, "the motion sensor at least");
        }

        [Test]
        public void TheMotionSensorSaysItsLinesFromItsSoundSet()
        {
            var sounds = Motion.GetComponent<DeviceParts>().Definition.Sounds;
            Assert.IsNotNull(sounds.Line(MotionSensorVoice.ClipName(MotionSensorVoice.Scan, Language.En)), "«Motion detected. Scanning.»");
            Assert.IsNotNull(sounds.Line(MotionSensorVoice.ClipName(MotionSensorVoice.Intruders, Language.En)), "«Intruders detected!»");
        }
    }
}
