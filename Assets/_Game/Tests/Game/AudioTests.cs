using Stealth.Level;
using System.Linq;
using Stealth.Enemies;
using NUnit.Framework;
using UnityEngine;
using Stealth.Audio;
using Stealth.Configs;
using UnityEditor;

namespace Stealth.Tests
{
    public class AudioTests
    {
        [Test]
        public void TheCampChimesOnComingBackWithSomethingNewOrWhenALevelRisesThere()
        {
            Assert.IsTrue(AudioRules.CampChime(false, true, 0, 1), "back in the camp, a building grew");
            Assert.IsFalse(AudioRules.CampChime(false, true, 0, 0), "back in the camp, nothing new");
            Assert.IsFalse(AudioRules.CampChime(true, true, 1, 1), "once, not every frame");
            Assert.IsTrue(AudioRules.CampChime(true, true, 1, 2), "another level while there (a cheat, the host's camp arriving)");
            Assert.IsFalse(AudioRules.CampChime(true, true, 2, 0), "the stickers off: silence");
            Assert.IsFalse(AudioRules.CampChime(false, false, 0, 3), "out of the camp: silence");
            Assert.IsTrue(AudioRules.CampChime(false, true, 3, 2), "out and back in: new is new again");
        }

        /// <summary>
        /// The radio everybody starts with is the first of its kinds: a voice that took "nothing changed" for it had no shifter
        /// and threw every frame.
        /// </summary>
        [Test]
        public void EveryRadioPlaysFromTheFirstFrame()
        {
            if (!VoiceNative.Available) Assert.Ignore("StealthVoice plugin not available on this platform");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Sensors/SensorRelay.prefab");
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (RadioKind kind in System.Enum.GetValues(typeof(RadioKind)))
            {
                var relay = Object.Instantiate(prefab);
                try
                {
                    var voice = relay.GetComponentInChildren<VoicePlayback>(true);
                    voice.FakedRadio = kind;
                    typeof(VoicePlayback).GetMethod("Awake", own).Invoke(voice, null);
                    Assert.DoesNotThrow(() => typeof(VoicePlayback).GetMethod("Update", own).Invoke(voice, null), $"{kind}");
                }
                finally { Object.DestroyImmediate(relay); }
            }
        }

        /// <summary>Feeds a height track (one value per 60 fps frame) and counts the events.</summary>
        static (int jumps, int lands) Fly(params float[] heights)
        {
            var air = new AirState();
            int jumps = 0, lands = 0;
            const float dt = 1f / 60f;
            for (int i = 1; i < heights.Length; i++)
            {
                var e = air.Step((heights[i] - heights[i - 1]) / dt, dt, i * dt);
                if (e == AirEvent.Jump) jumps++;
                if (e == AirEvent.Land) lands++;
            }
            return (jumps, lands);
        }

        static float[] Track(float start, float v0, float floor, int frames = 120)
        {
            var h = new float[frames];
            float y = start, v = v0;
            for (int i = 0; i < frames; i++)
            {
                h[i] = y;
                v -= 9.81f / 60f;
                float next = y + v / 60f;
                // the surface catches the body coming down onto it (a desk: once it is above the desk's top)
                if (v < 0f && y >= floor && next <= floor) { next = floor; v = 0f; }
                if (v == 0f && y == floor) next = floor;
                y = next;
            }
            return h;
        }

        const float StairRise = LevelMetrics.FloorHeight / 2f / LevelMetrics.StepsPerFlight;

        /// <summary>The height of the tread at <paramref name="x"/> along a house's flight (its first step at 0).</summary>
        static float Tread(float x) => Mathf.Clamp(Mathf.FloorToInt(x / LevelMetrics.StepRun) + 1, 0, LevelMetrics.StepsPerFlight) * StairRise;

        /// <summary>Where the feet of a capsule rolling over the steps' edges are (x along the flight, y up).</summary>
        static Vector2 OnStairs(float t, float speed, bool down, bool remote, int phase)
        {
            if (remote)
            {
                float k = t * 30f + phase * 0.2f, tick = Mathf.Floor(k);
                return Vector2.Lerp(OnStairs(tick / 30f, speed, down, false, 0), OnStairs((tick + 1f) / 30f, speed, down, false, 0), k - tick);
            }
            const float radius = 0.25f;
            float x = speed * t - 0.7f;
            if (down) x = LevelMetrics.StepsPerFlight * LevelMetrics.StepRun - x;
            float y = Tread(x);
            for (int i = 0; i < LevelMetrics.StepsPerFlight; i++)
            {
                float ahead = i * LevelMetrics.StepRun - x;
                if (ahead > 0f && ahead < radius) y = Mathf.Max(y, (i + 1) * StairRise + Mathf.Sqrt(radius * radius - ahead * ahead) - radius);
            }
            return new Vector2(x, y);
        }

        [Test]
        public void AStaircaseIsNoFlightAndNoFlightLastsForEver()
        {
            const float dt = 1f / 60f;
            // a house's flight walked and run, up and down, this player's own and a teammate's (30 positions a second, drawn between)
            foreach (int fps in new[] { 30, 45, 60, 90, 144 })
                foreach (float speed in new[] { 3.6f, 6.2f })
                    foreach (bool down in new[] { false, true })
                        foreach (bool remote in new[] { false, true })
                            for (int phase = 0; phase < 5; phase++)
                            {
                                var walker = new AirState();
                                float last = OnStairs(0f, speed, down, remote, phase).y;
                                for (int i = 1; i < 4f / speed * fps; i++)
                                {
                                    var at = OnStairs((float)i / fps, speed, down, remote, phase);
                                    string where = $"{fps} fps, {speed} m/s, down {down}, remote {remote}, phase {phase}, frame {i}";
                                    Assert.AreEqual(AirEvent.None, walker.Step((at.y - last) * fps, 1f / fps, (float)i / fps, at.y - Tread(at.x) <= AirState.NearFloor), where);
                                    Assert.IsFalse(walker.Airborne, where);
                                    last = at.y;
                                }
                            }
            // no floor found under a climb that ends without coming down (the edge of something): the steps come back
            var air = new AirState();
            for (int i = 0; i < 60; i++) air.Step(i < 30 ? 3.5f : 0f, dt, i * dt);
            Assert.IsFalse(air.Airborne, "level again: walking");
            // a jump is still one with the floor asked about
            air = new AirState();
            int jumps = 0, lands = 0;
            var h = Track(0f, 4.54f, 0f);
            for (int i = 1; i < h.Length; i++)
            {
                var e = air.Step((h[i] - h[i - 1]) / dt, dt, i * dt, h[i] < AirState.NearFloor);
                if (e == AirEvent.Jump) jumps++;
                if (e == AirEvent.Land) lands++;
            }
            Assert.AreEqual((1, 1), (jumps, lands), "one whoosh, one thud");
        }

        [Test]
        public void TheGasMakesYouBreatheHardThenLaughEverHarder()
        {
            const float laughAt = 0.32f;
            Assert.AreEqual(-2, PeopleSounds.Gas(0f, laughAt).clip, "clear air: silence");
            var breath = PeopleSounds.Gas(0.2f, laughAt);
            Assert.AreEqual(-1, breath.clip, "first heavy breathing");
            Assert.AreEqual(0, PeopleSounds.Gas(0.4f, laughAt).clip, "then a giggle");
            Assert.AreEqual(1, PeopleSounds.Gas(0.65f, laughAt).clip, "a laugh");
            var fit = PeopleSounds.Gas(0.95f, laughAt);
            Assert.AreEqual(2, fit.clip, "a helpless fit near passing out");
            Assert.Greater(fit.volume, PeopleSounds.Gas(0.4f, laughAt).volume, "louder");
            Assert.Less(fit.gap, PeopleSounds.Gas(0.4f, laughAt).gap, "and more often");
        }

        [Test]
        public void TheHostageCallsForHelpFirstAndNeverRepeatsItself()
        {
            Assert.AreEqual(0, PeopleSounds.HostageLine(0, -1, false, 7), "a call for help first");
            int last = 0;
            for (int i = 1; i < 30; i++)
            {
                int line = PeopleSounds.HostageLine(i, last, i > 15, i * 37);
                Assert.AreNotEqual(last, line, "never the same line twice in a row");
                if (i > 15) Assert.AreNotEqual(1, line, "no talk of the key once somebody has it");
                last = line;
            }
            Assert.IsFalse(PeopleSounds.HostageSpeaks(5f, false, 10f, 0f), "not seen: quiet");
            Assert.IsFalse(PeopleSounds.HostageSpeaks(PeopleSounds.HostageReach + 1f, true, 10f, 0f), "too far");
            Assert.IsFalse(PeopleSounds.HostageSpeaks(5f, true, 10f, 12f), "its last line is still sinking in");
            Assert.IsTrue(PeopleSounds.HostageSpeaks(5f, true, 10f, 9f));
        }

        [Test]
        public void JumpsAndLandingsAreHeardStepsUpAndJitterAreNot()
        {
            Assert.AreEqual((1, 1), Fly(Track(0f, 4.2f, 0f)), "a jump: one whoosh, one thud");
            Assert.AreEqual((1, 1), Fly(Track(0f, 4.6f, 0.92f)), "a jump onto a desk: the same");
            Assert.AreEqual((0, 1), Fly(Track(0.92f, 0f, 0f)), "stepping off a desk: a thud, no jump");
            var step = new float[40];
            for (int i = 0; i < step.Length; i++) step[i] = i < 20 ? 0f : 0.35f;
            Assert.AreEqual((0, 0), Fly(step), "a step up (one frame): nothing");
            var edge = new float[60];
            for (int i = 0; i < edge.Length; i++) edge[i] = 0.92f + (i % 2 == 0 ? 0f : 0.04f);
            Assert.AreEqual((0, 0), Fly(edge), "jitter on a furniture edge: nothing");
        }

        [Test]
        public void MusicFollowsTheDanger()
        {
            Assert.AreEqual(MusicTrack.Menu, AudioRules.ChooseMusic(false, 0f, 5f));
            Assert.AreEqual(MusicTrack.Chase, AudioRules.ChooseMusic(true, 0f, 5f), "chased right now");
            Assert.AreEqual(MusicTrack.Chase, AudioRules.ChooseMusic(true, 4f, 5f), "a moment after the chase");
            Assert.AreEqual(MusicTrack.Explore, AudioRules.ChooseMusic(true, 6f, 5f));
            Assert.AreEqual(MusicTrack.Explore, AudioRules.ChooseMusic(true, float.PositiveInfinity, 5f));
        }

        [Test]
        public void StepsQuickenWithSpeedAndHushWhenCrouching()
        {
            var mix = new AudioMix();
            Assert.IsTrue(float.IsPositiveInfinity(AudioRules.StepInterval(0.1f, mix.StepLength)), "standing still");
            Assert.Less(AudioRules.StepInterval(6f, mix.StepLength), AudioRules.StepInterval(3f, mix.StepLength));
            Assert.Less(AudioRules.StepVolume(2f, true, mix), AudioRules.StepVolume(3f, false, mix));
            Assert.Less(AudioRules.StepVolume(3f, false, mix), AudioRules.StepVolume(7f, false, mix));
        }

        [Test]
        public void TheSewersWalkwaysAreDryAndItsGratingsQuieter()
        {
            var mix = new AudioMix();
            Assert.AreEqual(0.5f, AudioRules.SurfaceVolume(StepSurface.Wet, mix), 1e-4f);
            Assert.AreEqual(1f, AudioRules.SurfaceVolume(StepSurface.Concrete, mix));
            Assert.Less(AudioRules.SurfaceVolume(StepSurface.Metal, mix), 0.75f, "a boot on a grating rings out: quieter");
            // the play of 2026-12-17: the concrete walkways squelched like water there is none of
            foreach (var dry in new[] { "SewerConcrete", "SewerStone", "SewerBrick", "SewerWalk" })
                Assert.AreEqual(StepSurface.Concrete, StepSurfaces.OfMaterial(dry), dry);
            Assert.AreEqual(StepSurface.Wet, StepSurfaces.OfMaterial("SewerWater"), "only the water squelches");
        }

        [Test]
        public void DetectorsBeepWhenTheyNoticeAndWhenTheyGiveUp()
        {
            Assert.AreEqual(0, AudioRules.AlertLevel(0.1f, false, false));
            Assert.AreEqual(1, AudioRules.AlertLevel(0.5f, false, false));
            Assert.AreEqual(1, AudioRules.AlertLevel(0f, true, false));
            Assert.AreEqual(2, AudioRules.AlertLevel(0.2f, false, true));
            Assert.AreEqual(AlertCue.Suspicious, AudioRules.Cue(0, 1));
            Assert.AreEqual(AlertCue.Alert, AudioRules.Cue(1, 2));
            Assert.AreEqual(AlertCue.Alert, AudioRules.Cue(0, 2));
            Assert.AreEqual(AlertCue.Lost, AudioRules.Cue(2, 0));
            Assert.AreEqual(AlertCue.None, AudioRules.Cue(2, 1), "calming down a step is quiet");
            Assert.AreEqual(AlertCue.None, AudioRules.Cue(1, 1));
        }

        [Test]
        public void SoundBankHasEveryClip()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Game/Data/SoundBank.asset");
            Assert.IsNotNull(bank);
            var so = new SerializedObject(bank);
            var p = so.GetIterator();
            while (p.NextVisible(true))
            {
                if (p.propertyType != SerializedPropertyType.ObjectReference || p.name == "m_Script") continue;
                Assert.IsNotNull(p.objectReferenceValue, $"SoundBank.{p.propertyPath}");
            }
            foreach (StepSurface surface in System.Enum.GetValues(typeof(StepSurface)))
            {
                Assert.AreEqual(4, bank.Steps(surface).Distinct().Count(), $"{surface}: four different steps");
                Assert.AreEqual(4, bank.Steps(surface, true).Distinct().Count(), $"{surface}: four different crouched steps");
                Assert.IsEmpty(bank.Steps(surface).Intersect(bank.Steps(surface, true)), $"{surface}: creeping has a sound of its own");
            }
            foreach (GameSound sound in System.Enum.GetValues(typeof(GameSound))) Assert.IsNotNull(bank.Of(sound), sound.ToString());
            Assert.AreEqual(3, bank.GasCough.Length);
            foreach (var takes in new[] { bank.WorkHack, bank.WorkPick, bank.WorkScrew, bank.WorkUnit }) Assert.GreaterOrEqual(takes.Length, 3);
        }

        [Test]
        public void EveryDeviceNoticesWithASoundOfItsOwn()
        {
            // the play of 2026-12-17: every device noticed with the same robot blip, louder than it needed to be
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Game/Data/SoundBank.asset");
            var devices = new[] { RobotKind.Camera, RobotKind.MotionSensor, RobotKind.Lidar, RobotKind.LiveFloor,
                                  RobotKind.Turret, RobotKind.Vacuum, RobotKind.Spider, RobotKind.Relay };
            var cues = devices.Select(bank.Notice).ToArray();
            for (int i = 0; i < devices.Length; i++) Assert.IsNotNull(cues[i], devices[i].ToString());
            Assert.AreEqual(devices.Length, cues.Distinct().Count(), "one cue per device");
            Assert.IsFalse(cues.Contains(bank.Suspicious), "not the robots' «?»");
            Assert.AreNotEqual(bank.CameraBeep, bank.MotionBeep, "the motion sensor does not beep like a camera");
            // levels of the clips (dBFS, loudest fifth of 50 ms windows): the notice cues -14 (to_level), the «!» -4.4
            Assert.Less(AudioRules.NoticeVolume * Mathf.Pow(10f, -14f / 20f), AudioRules.StingerVolume * Mathf.Pow(10f, -4.4f / 20f),
                "a «noticing» is quieter than an alarm's «!»");
            Assert.Less(AudioRules.LostVolume, AudioRules.StingerVolume, "«lost» is news, under the rest");
        }

        [Test]
        public void EveryWalkingRobotHasItsOwnStep()
        {
            // play of P47: every robot on legs sounded the same — the guard, the red ones, the seismic, the small and the spider differ
            var legged = new[] { RobotKind.Guard, RobotKind.Gunner, RobotKind.Thumper, RobotKind.Repairman, RobotKind.Spider };
            Assert.AreEqual(legged.Length, legged.Select(AudioRules.StepOf).Distinct().Count());
            Assert.AreEqual(AudioRules.StepOf(RobotKind.Gunner), AudioRules.StepOf(RobotKind.Maniac), "the red ones step alike");
            // the heavier and the more dangerous, the louder
            var loudness = new[] { RobotStepSound.Stomp, RobotStepSound.Heavy, RobotStepSound.Guard, RobotStepSound.Light, RobotStepSound.Spider }
                .Select(AudioRules.StepVolume).ToArray();
            for (int i = 1; i < loudness.Length; i++) Assert.Greater(loudness[i - 1], loudness[i]);
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Game/Data/SoundBank.asset");
            foreach (RobotStepSound step in System.Enum.GetValues(typeof(RobotStepSound)))
            {
                if (step == RobotStepSound.Walker) { Assert.IsNull(bank.RobotSteps(step)); continue; }
                var takes = bank.RobotSteps(step);
                Assert.AreEqual(4, takes.Where(c => c != null).Distinct().Count(), $"{step}: four different takes");
            }
        }

        [Test]
        public void StepsOnEveryFloorAreAboutAsLoud()
        {
            // the surface is heard, it does not matter to anyone's ears: no floor's steps stand out
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Game/Data/SoundBank.asset");
            var loud = new System.Collections.Generic.Dictionary<StepSurface, float>();
            foreach (StepSurface surface in System.Enum.GetValues(typeof(StepSurface)))
            {
                float sum = 0f;
                foreach (var clip in bank.Steps(surface))
                {
                    var data = new float[clip.samples * clip.channels];
                    Assert.IsTrue(clip.GetData(data, 0), clip.name);
                    float best = 0f;
                    int n = clip.frequency / 20;
                    for (int i = 0; i + n < data.Length; i += n / 4)
                    {
                        float e = 0f;
                        for (int k = 0; k < n; k++) e += data[i + k] * data[i + k];
                        best = Mathf.Max(best, Mathf.Sqrt(e / n));
                    }
                    sum += best;
                }
                loud[surface] = 20f * Mathf.Log10(sum / 4f);
            }
            Assert.Less(loud.Values.Max() - loud.Values.Min(), 5f, string.Join(", ", loud.Select(l => $"{l.Key} {l.Value:0.0}")));
        }

        [Test]
        public void EveryFloorFinishOfTheGameHasItsStep()
        {
            Assert.AreEqual(StepSurface.Carpet, StepSurfaces.OfMaterial("Floor_CarpetBlue"));
            Assert.AreEqual(StepSurface.Carpet, StepSurfaces.OfMaterial("Real_Carpet"));
            Assert.AreEqual(StepSurface.Tile, StepSurfaces.OfMaterial("Real_CheckerTiles"));
            Assert.AreEqual(StepSurface.Tile, StepSurfaces.OfMaterial("Real_Marble"));
            Assert.AreEqual(StepSurface.Wood, StepSurfaces.OfMaterial("Real_Herringbone"));
            Assert.AreEqual(StepSurface.Wood, StepSurfaces.OfMaterial("Home_Parquet"));
            Assert.AreEqual(StepSurface.Soft, StepSurfaces.OfMaterial("Floor_Lino"));
            Assert.AreEqual(StepSurface.Soft, StepSurfaces.OfMaterial("Clinic_Floor"));
            Assert.AreEqual(StepSurface.Metal, StepSurfaces.OfMaterial("Dr_FloorPlate"));
            Assert.AreEqual(StepSurface.Metal, StepSurfaces.OfMaterial("SewerGrate"));
            Assert.AreEqual(StepSurface.Concrete, StepSurfaces.OfMaterial("SewerConcrete"));
            Assert.AreEqual(StepSurface.Concrete, StepSurfaces.OfMaterial("Real_ConcreteClean"));
            Assert.AreEqual(StepSurface.Concrete, StepSurfaces.OfMaterial(null));
            Assert.AreEqual(StepSurface.Metal, StepSurfaces.OfStairs(StairStyle.Steel));
            // the styles' floors: only a bare slab is concrete by default
            var styles = Configs.GameConfig.Load().Styles.Styles;
            foreach (var style in styles)
                foreach (var f in style.Geometry.RoomFloors)
                    if (f.Material != null && !f.Material.name.Contains("Concrete"))
                        Assert.AreNotEqual(StepSurface.Concrete, StepSurfaces.OfMaterial(f.Material.name), $"{style.name}: {f.Material.name} has no step of its own");
        }

        [Test]
        public void ACameraBeepsFasterAsItNoticesYou()
        {
            Assert.IsTrue(float.IsInfinity(AudioRules.CameraBeepInterval(0f)), "silent while it notices nobody");
            Assert.Greater(AudioRules.CameraBeepInterval(0.2f), AudioRules.CameraBeepInterval(0.6f));
            Assert.Greater(AudioRules.CameraBeepInterval(0.6f), AudioRules.CameraBeepInterval(0.95f));
            Assert.Less(AudioRules.CameraBeepInterval(0.95f), 0.15f, "a trill just before the alarm");
            Assert.IsTrue(float.IsInfinity(AudioRules.CameraBeepInterval(1f)), "the siren takes over");
            Assert.Greater(AudioRules.CameraBeepPitch(0.9f), AudioRules.CameraBeepPitch(0.1f));
        }

        [Test]
        public void AScanningMotionSensorDoesNotBeepAsBeforeAnAlarm()
        {
            Assert.IsTrue(float.IsInfinity(AudioRules.CameraBeepInterval(AudioRules.BeepAwareness(0.99f, false, true))), "scanning: its spoken line instead");
            Assert.Less(AudioRules.CameraBeepInterval(AudioRules.BeepAwareness(0.9f, false, false)), 0.2f, "noticing: it beeps");
            Assert.IsTrue(float.IsInfinity(AudioRules.CameraBeepInterval(AudioRules.BeepAwareness(0.9f, true, false))), "hacked: silent");
        }

        [Test]
        public void TheMotionSensorsScanOutlastsItsLineWithTimeLeftToHide()
        {
            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<MotionSensorProfile>("Assets/_Game/Prefabs/Sensors/SensorMotionConfig.asset");
            var sounds = UnityEditor.AssetDatabase.LoadAssetAtPath<DeviceSoundSet>("Assets/_Game/Prefabs/Sensors/SensorMotionSounds.asset");
            Assert.IsNotNull(config);
            Assert.IsNotNull(sounds);
            int scans = 0;
            foreach (var language in new[] { Language.Ru, Language.En })
            {
                var clip = sounds.Line(MotionSensorVoice.ClipName(MotionSensorVoice.Scan, language));
                if (clip == null) continue; // (not recorded in this language: it says the other's)
                scans++;
                Assert.GreaterOrEqual(config.Watch.ScanTime, clip.length + 1f, $"{clip.name}: the verdict would come over the line, or right at its end");
            }
            Assert.Greater(scans, 0, "the scan line is recorded");
        }

        [Test]
        public void ASoundTakesAFreeVoiceOrTheQuietestOnes()
        {
            static VoiceUse Free() => new(false, 0f);
            static VoiceUse Busy(float heard) => new(true, heard);
            Assert.AreEqual(2, AudioRules.PickVoice(new[] { Busy(0f), Busy(0.5f), Free(), Free() }, 1), "the next free one");
            Assert.AreEqual(0, AudioRules.PickVoice(new[] { Free(), Busy(0f), Busy(0.5f) }, 1), "round the end");
            Assert.AreEqual(2, AudioRules.PickVoice(new[] { Busy(0.3f), Busy(0.6f), Busy(0.2f) }, 0), "none free: the quietest gives way");
        }

        /// <summary>
        /// What is spoken has a mouth of its own (never a voice the steps of a house full of robots could take mid-sentence):
        /// every robot and the motion sensor, and an announcement reaches across a hall where talk does not.
        /// </summary>
        [Test]
        public void EveryRobotAndTheMotionSensorSpeakFromTheirOwnMouth()
        {
            int robots = 0;
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Robots", "Assets/_Game/Prefabs/Sensors" }))
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                var robot = prefab.GetComponent<RobotController>();
                var sensor = prefab.GetComponent<MotionSensor>();
                if (robot == null && sensor == null) continue;
                var mouth = robot != null ? robot.Mouth : sensor.Mouth;
                Assert.IsNotNull(mouth, prefab.name);
                Assert.AreEqual(prefab, mouth.Speaker.gameObject, prefab.name);
                robots++;
            }
            Assert.Greater(robots, 12);
            var s = new RobotVoiceSettings();
            Assert.Greater(Mathf.Clamp01(s.Gain(10f) * s.Announce), 0.3f, "«Intruder detected» ten metres away");
            Assert.Less(s.Gain(10f), 0.2f, "the nurse's murmur there");
        }

        [Test]
        public void AnAlarmIsToldByOneLoudspeakerAtATimeOnEveryFloorsOwnLine()
        {
            var mix = new AudioMix();
            Assert.AreEqual(1f, AudioRules.Heard(1f, 1f, 2f, 30f), 1e-4f, "full up close");
            Assert.AreEqual(0.5f, AudioRules.Heard(1f, 16f, 2f, 30f), 1e-4f, "halfway out, half");
            Assert.AreEqual(0f, AudioRules.Heard(1f, 31f, 2f, 30f), 1e-4f);
            Assert.IsFalse(AudioRules.SpeakerPasses(0.5f, 0.52f, mix), "halfway between two speakers it stays where it is");
            Assert.IsTrue(AudioRules.SpeakerPasses(0.4f, 0.7f, mix), "a clearly nearer one takes it over");
            Assert.IsFalse(AudioRules.SpeakerPasses(0f, 0f, mix), "nothing to pass to");
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/_Game/Data/SoundBank.asset");
            foreach (int number in new[] { -1, 1, 2, 3, 4, 5, 6, 7, 8 })
                Assert.IsTrue(bank.AlarmVoice.Any(c => c != null && c.name == Stealth.Game.AlarmSpeakers.ClipName(number, Language.En)), $"floor {number} has its line");
        }

        [Test]
        public void RobotsSpeakOneAtATime()
        {
            var mix = new AudioMix();
            var turns = new VoiceTurns(mix.LineRepeatGap, mix.LineLouder);
            const string a = "a", b = "b", c = "c", spotted = "spotted", chase = "chase";
            const LineWeight warning = LineWeight.Warning;
            Assert.IsTrue(turns.MayStart(0f, a, spotted, 0.4f, warning));
            turns.Start(0f, a, spotted, 1.5f, 0.4f, warning);
            Assert.IsFalse(turns.MayStart(0f, b, spotted, 0.4f, warning), "three that spot someone together: one says it");
            Assert.IsFalse(turns.MayStart(1f, b, chase, 0.45f, warning), "the next line waits for the end of this one");
            Assert.IsTrue(turns.MayStart(1f, b, chase, 0.8f, warning), "the one beside you is heard over one far off");
            Assert.IsTrue(turns.MayStart(1.6f, b, chase, 0.4f, warning), "its turn");
            Assert.IsFalse(turns.MayStart(1.6f, b, spotted, 0.4f, warning), "the same phrase again a moment later");
            Assert.IsTrue(turns.MayStart(mix.LineRepeatGap + 0.1f, b, spotted, 0.4f, warning), "later it is news again");
            turns.Start(1f, b, chase, 1.5f, 0.8f, warning);
            Assert.IsFalse(turns.MayStart(1.2f, c, "other", 1.3f, warning), "never three at once");
            Assert.Greater(mix.LineWait, 1.55f, "a warning outwaits a guard's line before it");
        }

        [Test]
        public void AWarningGoesOverAReportAndACutLineFreesItsTurn()
        {
            const string a = "a", b = "b";
            var turns = new VoiceTurns(2f, 1.5f);
            turns.Start(0f, a, "scanning", 2.3f, 0.7f, LineWeight.News);
            Assert.IsTrue(turns.MayStart(1f, b, "spotted", 0.8f, LineWeight.Warning), "a robot that sees you, over a sensor's line about as loud");
            Assert.IsFalse(turns.MayStart(1f, b, "lost", 0.8f, LineWeight.News), "a report waits");
            turns.Stop(1f, a); // hacked mid-word
            Assert.IsTrue(turns.MayStart(1.1f, b, "lost", 0.8f, LineWeight.News));

            turns.Clear();
            turns.Start(0f, a, "murmur", 4f, 0.5f, LineWeight.Aside);
            Assert.IsTrue(turns.MayStart(1f, b, "spotted", 0.3f, LineWeight.Warning), "nothing waits for a murmur");
            Assert.IsFalse(turns.MayStart(1f, b, "another murmur", 0.3f, LineWeight.Aside), "but another murmur");

            turns.Clear();
            turns.Start(0f, a, "spotted", 4f, 0.01f, LineWeight.Warning);
            Assert.IsTrue(turns.MayStart(1f, b, "lost", 0.1f, LineWeight.News), "nobody waits for it");
            turns.Start(1f, b, "lost", 1.5f, 0.1f, LineWeight.News);
            Assert.IsTrue(turns.MayStart(1.2f, a, "chase", 0.01f, LineWeight.Aside), "and it waits for nobody");
        }

        [Test]
        public void RobotsWarnThenAnnounceTheChaseAndTheLoss()
        {
            Assert.AreEqual(RobotVoice.Spotted, AudioRules.Voice(RobotState.Suspicious, RobotState.Alerted));
            Assert.AreEqual(RobotVoice.Spotted, AudioRules.Voice(RobotState.Patrol, RobotState.Alerted));
            Assert.AreEqual(RobotVoice.Chase, AudioRules.Voice(RobotState.Alerted, RobotState.Chase));
            Assert.AreEqual(RobotVoice.Lost, AudioRules.Voice(RobotState.Chase, RobotState.Investigate));
            Assert.AreEqual(RobotVoice.None, AudioRules.Voice(RobotState.Patrol, RobotState.Investigate), "checking a noise is silent");
            Assert.AreEqual(RobotVoice.Eliminated, AudioRules.Voice(RobotState.Chase, RobotState.Patrol), "target knocked down");
            Assert.AreEqual(RobotVoice.None, AudioRules.Voice(RobotState.Alerted, RobotState.Alerted));
        }

        [Test]
        public void TheSalesmanNeverCallsOutAnIntruder()
        {
            Assert.AreEqual(RobotVoice.None, AudioRules.Voice(Stealth.Level.RobotKind.Salesman, RobotState.Patrol, RobotState.Alerted));
            Assert.AreEqual(RobotVoice.None, AudioRules.Voice(Stealth.Level.RobotKind.Salesman, RobotState.Alerted, RobotState.Chase));
            Assert.AreEqual(RobotVoice.Spotted, AudioRules.Voice(Stealth.Level.RobotKind.Guard, RobotState.Patrol, RobotState.Alerted), "the guards still do");
        }

        [Test]
        public void FeetAndHandsOnALadderSoundAsTheClimbersOwnGetThere()
        {
            // two rungs of climb are a step of every limb: each foot lands once, each hand once
            var R = Stealth.Player.ClimbRules.RungSpacing;
            Assert.AreEqual((2, 2), Stealth.Player.ClimbRules.Contacts(0.01f, 0.01f + 2f * R));
            Assert.AreEqual((2, 2), Stealth.Player.ClimbRules.Contacts(0.01f + 2f * R, 0.01f), "the way down: as many");
            Assert.AreEqual((0, 0), Stealth.Player.ClimbRules.Contacts(0.3f, 0.3f), "hanging still is silent");
            Assert.AreEqual((0, 0), Stealth.Player.ClimbRules.Contacts(0f, 9f), "another ladder: no drum roll");
            // frame by frame nothing is lost and nothing doubles: 3 m of ladder is ten rungs
            float at = 0.013f;
            int feet = 0, hands = 0;
            for (int frame = 0; frame < 300; frame++)
            {
                float next = at + 0.01f;
                var (f, h) = Stealth.Player.ClimbRules.Contacts(at, next);
                Assert.LessOrEqual(f + h, 2, "a hand lands with the opposite foot at most");
                feet += f;
                hands += h;
                at = next;
            }
            Assert.AreEqual(10, feet, "a foot on a rung every 0.3 m");
            Assert.AreEqual(10, hands);
            // a landing is the moment the rule puts the limb on its rung: just before it the limb is in the air
            for (float y = 0f; y < 1.2f; y += 0.004f)
            {
                var (f, _) = Stealth.Player.ClimbRules.Contacts(y, y + 0.004f);
                if (f == 0) continue;
                bool landed = false;
                foreach (int parity in new[] { 0, 1 })
                {
                    Stealth.Player.ClimbRules.Limb(y - 0.02f, Stealth.Player.ClimbRules.FeetOver, parity, out _, out float before);
                    Stealth.Player.ClimbRules.Limb(y + 0.004f, Stealth.Player.ClimbRules.FeetOver, parity, out _, out float after);
                    landed |= before > 0f && after == 0f;
                }
                Assert.IsTrue(landed, $"a foot's sound at {y:0.000} m with no foot coming down");
            }
            Assert.Less(new Stealth.Configs.AudioMix().LadderHands, new Stealth.Configs.AudioMix().LadderFeet, "a hand is softer than a boot");
        }

        [Test]
        public void EveryRungOfALadderSoundsAndRobotsHearIt()
        {
            float carried = 0f;
            int rungs = 0;
            for (int frame = 0; frame < 100; frame++) rungs += Stealth.Audio.AudioRules.Rungs(ref carried, 0.03f); // 3 m up
            Assert.That(rungs, Is.InRange(9, 10), "a rung every 0.3 m");
            carried = 0f;
            rungs = 0;
            for (int frame = 0; frame < 100; frame++) rungs += Stealth.Audio.AudioRules.Rungs(ref carried, -0.03f);
            Assert.That(rungs, Is.InRange(9, 10), "and on the way down");
            carried = 0f;
            for (int frame = 0; frame < 100; frame++) Assert.AreEqual(0, Stealth.Audio.AudioRules.Rungs(ref carried, 0f), "hanging still is silent");
            carried = 0f;
            Assert.LessOrEqual(Stealth.Audio.AudioRules.Rungs(ref carried, 40f), 3, "a teleport is no drum roll");
            Assert.Greater(new Stealth.Player.NoiseSettings().LadderRadius, 0f, "robots hear a climb");
            var bank = AssetDatabase.LoadAssetAtPath<Stealth.Audio.SoundBank>("Assets/_Game/Data/SoundBank.asset");
            Assert.AreEqual(4, bank.LadderFoot.Length);
            Assert.AreEqual(4, bank.LadderHand.Length);
            Assert.IsTrue(bank.LadderFoot.Concat(bank.LadderHand).All(c => c != null));
            foreach (var clip in new[] { bank.TerminalGranted, bank.TerminalHackDone, bank.ConsoleSolved, bank.VaultUnlocked }) Assert.IsNotNull(clip, "a terminal's work ends with a sound");
        }
    }
}
