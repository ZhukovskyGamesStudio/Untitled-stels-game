using Stealth.Audio;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.PaperBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's audio (see <see cref="AssetBuilder"/>): BuildSoundBank, BuildAudioDirector.
    /// </summary>
    public static class AudioBuilder
    {
        internal const string AudioDir = Root + "/Art/Audio";

        internal static SoundBank Bank;

        internal static GameObject AudioDirectorPrefab;

        internal static AudioClip Clip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{path}.wav");
            if (clip == null) Debug.LogWarning($"[Builder] Missing sound {path}: run Tools/Audio/import_cc0_sounds.py or generate_sounds.py");
            return clip;
        }

        /// <summary>Import settings: short sounds decompressed in memory, loops and music streamed / compressed.</summary>
        static void ConfigureAudioImport()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not AudioImporter importer) continue;
                if (path == VoiceFlatPath) continue; // stays raw PCM (VoiceFlatClip)
                bool music = path.Contains("/Music/");
                bool longLoop = music || path.Contains("office_hum") || path.Contains("gas_wind");
                // short loops (the car's engine, robots' motors and rotors, hums) stay uncompressed: Vorbis pads a clip's
                // end, and the seam of a loop under a second long clicked at every wrap
                bool seamless = !longLoop && ShortLoop(path);
                var settings = importer.defaultSampleSettings;
                var wanted = longLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                var format = seamless ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
                // short sounds are loaded with the scene: played on demand, a clip whose data was not loaded yet failed
                // in the player ("Cannot create FMOD::Sound instance … Unsupported file or audio format")
                bool preload = !longLoop;
                if (settings.loadType == wanted && settings.compressionFormat == format && settings.preloadAudioData == preload && importer.forceToMono) continue;
                settings.loadType = wanted;
                settings.compressionFormat = format;
                settings.preloadAudioData = preload;
                settings.quality = music ? 0.6f : 0.8f;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = true;
                importer.loadInBackground = music;
                importer.SaveAndReimport();
            }
        }

        /// <summary>A clip that plays as a short loop (an engine, a motor, a rotor, a hum): kept as PCM for a seamless wrap.</summary>
        static bool ShortLoop(string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            return name == "car_engine" || name.StartsWith("motor_") || name == "robot_motor" || name == "robot_wheels" || name == "drone_rotor" || name.EndsWith("_hum") || name == "grind"
                || name.StartsWith("guard_") || name == "alarm";
        }

        internal static SoundBank BuildSoundBank()
        {
            ConfigureAudioImport();
            Bank = DataAsset<SoundBank>(DataDir + "/SoundBank.asset", b =>
            {
                b.Jump = Clip("Player/jump");
                b.Land = Clip("Player/land");
                b.Hurt = Clip("Player/hurt");
                b.Downed = Clip("Player/downed");
                b.Revive = Clip("Player/revive");
                b.Pickup = Clip("Items/pickup");
                b.Drop = Clip("Items/drop");
                b.Sell = Clip("Items/sell");
                b.Stash = Clip("Items/stash");
                b.Click = Clip("UI/ui_click");
                b.Hover = Clip("UI/ui_hover");
                b.BackpackOpen = Clip("UI/ui_open");
                b.Banner = Clip("UI/banner");
                b.RunFailed = Clip("UI/fail");
                b.LevelDone = Clip("UI/level_done");
                b.CampLevel = Clip("UI/camp_level");
                b.Ping = Clip("UI/ping");
                b.Mark = Clip("UI/mark");
                b.Suspicious = Clip("Robots/robot_suspicious");
                b.Alert = Clip("Robots/robot_alert");
                b.Lost = Clip("Robots/robot_lost");
                b.Hacked = Clip("Robots/robot_hacked");
                b.Radio = Clip("Robots/radio");
                b.TurretShot = Clip("Robots/turret_shot");
                b.RobotStep = Clip("Robots/robot_step");
                b.RobotMotor = Clip("Robots/robot_motor");
                b.DroneRotor = Clip("Robots/drone_rotor");
                b.SeismicThump = Clip("Robots/seismic_thump");
                b.CameraBeep = Clip("Robots/camera_beep");
                b.VoiceSpotted = Clip("Robots/voice_spotted");
                b.VoiceChase = Clip("Robots/voice_chase");
                b.VoiceLost = Clip("Robots/voice_lost");
                b.VoiceEliminated = Clip("Robots/voice_eliminated");
                b.DoorSlide = Clip("Environment/door_slide");
                b.OfficeHum = Clip("Environment/office_hum");
                b.GasWind = Clip("Environment/gas_wind");
                b.HandDryer = Clip("Environment/hand_dryer");
                b.MenuMusic = Clip("Music/music_menu");
                b.ExploreMusic = Clip("Music/music_explore");
                b.ChaseMusic = Clip("Music/music_chase");
                FillLateClips(b);
                FillRecordedClips(b);
                FillEnemyClips(b);
            });
            if (RecordedClipsMissing(Bank))
            {
                FillRecordedClips(Bank);
                EditorUtility.SetDirty(Bank);
            }
            // Clips added after the bank was created (the bank itself is never overwritten without FORCE).
            if (Bank.Ping == null || Bank.Mark == null)
            {
                Bank.Ping = Clip("UI/ping");
                Bank.Mark = Clip("UI/mark");
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.CarEngine == null || Bank.SpiderStep == null || Bank.DoorOpen == null || Bank.DoorShut == null)
            {
                FillLateClips(Bank);
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.GuardChase == null)
            {
                Bank.GuardChase = Clip("Robots/guard_chase");
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.RobotWheels == null)
            {
                Bank.RobotWheels = Clip("Robots/robot_wheels");
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.MotionBeep == null || Bank.NoticeCamera == null || Bank.SmotherStatic == null || Bank.FloorOn == null || Bank.SpiderCoil == null || Bank.SpiderLeap == null)
            {
                FillNoticeClips(Bank);
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.CampLevel == null)
            {
                Bank.CampLevel = Clip("UI/camp_level");
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.Grind == null)
            {
                Bank.Grind = Clip("Car/grind");
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.HandDryer == null)
            {
                Bank.HandDryer = Clip("Environment/hand_dryer");
                EditorUtility.SetDirty(Bank);
            }
            if (Bank.GasBreath == null || Bank.HostageVoice == null || Bank.HostageVoice.Length != 5)
            {
                Bank.GasBreath = Clip("Player/gas_breath");
                Bank.HostageVoice = new[] { "help", "key", "out", "quiet", "hurry" }.Select(n => Clip($"Voices/hostage_{n}")).ToArray();
                EditorUtility.SetDirty(Bank);
            }
            {
                // the camp chief's lines and the AI's over the car's terminal: every chief_*.wav, ai_*.wav (a clip per line and language)
                AudioClip[] Voices(string prefix) => AssetDatabase.FindAssets($"{prefix} t:AudioClip", new[] { $"{AudioDir}/Voices" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(c => c != null && c.name.StartsWith(prefix)).OrderBy(c => c.name).ToArray();
                var chief = Voices("chief_");
                if (Bank.ChiefVoice == null || Bank.ChiefVoice.Length != chief.Length || Bank.ChiefVoice.Any(c => c == null))
                {
                    Bank.ChiefVoice = chief;
                    EditorUtility.SetDirty(Bank);
                }
                var ai = Voices("ai_");
                if (Bank.AiVoice == null || Bank.AiVoice.Length != ai.Length || Bank.AiVoice.Any(c => c == null))
                {
                    Bank.AiVoice = ai;
                    EditorUtility.SetDirty(Bank);
                }
            }
            {
                // the loudspeakers' announcements: every alarm_floor_*.wav (a clip per floor and language)
                var floors = AssetDatabase.FindAssets("alarm_floor_ t:AudioClip", new[] { $"{AudioDir}/Alarm" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).OrderBy(c => c.name).ToArray();
                if (Bank.AlarmVoice == null || !Bank.AlarmVoice.SequenceEqual(floors))
                {
                    Bank.AlarmVoice = floors;
                    EditorUtility.SetDirty(Bank);
                }
            }
            if (new[] { Bank.GooSplat, Bank.GasHiss, Bank.Shriek, Bank.NetThrow, Bank.SalesPitch, Bank.DoorBreak, Bank.LockClack, Bank.GunShot, Bank.LureCall }.Any(c => c == null))
            {
                FillEnemyClips(Bank);
                EditorUtility.SetDirty(Bank);
            }
            return Bank;
        }

        /// <summary>The new robots' one-shots (Tools/Audio/generate_sounds.py).</summary>
        static void FillEnemyClips(SoundBank b)
        {
            b.GooSplat = Clip("Robots/goo_splat");
            b.GasHiss = Clip("Robots/gas_hiss");
            b.Shriek = Clip("Robots/shriek");
            b.NetThrow = Clip("Robots/net_throw");
            b.SalesPitch = Clip("Robots/sales_pitch");
            b.DoorBreak = Clip("Robots/door_break");
            b.LockClack = Clip("Robots/lock_clack");
            b.GunShot = Clip("Robots/gun_shot");
            b.LureCall = Clip("Robots/lure_call");
        }

        static AudioClip[] Takes(string path, int count) => Enumerable.Range(0, count).Select(i => Clip($"{path}_{i}")).ToArray();

        static bool RecordedClipsMissing(SoundBank b) =>
            new[] { b.StepConcrete, b.StepTile, b.StepWood, b.StepSoft, b.StepCarpet, b.StepMetal, b.StepWet, b.CrouchConcrete, b.CrouchTile, b.CrouchWood, b.CrouchSoft, b.CrouchCarpet, b.CrouchMetal, b.CrouchWet, b.GasCough, b.WorkHack, b.WorkPick, b.WorkScrew, b.WorkUnit, b.LadderFoot, b.LadderHand,
                     b.MuleStep, b.MulePack, b.MuleDuct, b.MuleChatter, b.Cassettes, b.GuardSteps, b.HeavySteps, b.StompSteps, b.LightSteps, b.SpiderSteps, b.SpiderStitch,
                     b.HauntChild, b.HauntGiggle, b.HauntLaugh, b.HauntWhisperRu, b.HauntWhisperEn }
                .Any(a => a == null || a.Length == 0 || a.Any(c => c == null))
            || new[] { b.UnlockUnit, b.DoorHeavyOpen, b.DoorHeavyShut, b.DrawerOpen, b.DrawerClose, b.SteelDrawerOpen, b.SteelDrawerClose, b.CupboardOpen, b.CupboardClose,
                b.SteelCupboardOpen, b.SteelCupboardClose, b.FurnitureHitWood, b.FurnitureHitSteel, b.SwitchOn, b.SwitchOff, b.HatchOpen, b.GrilleOff, b.SafeTick, b.Clank, b.Latch, b.TerminalKey, b.Bandage, b.Drink,
                b.TerminalGranted, b.TerminalHackDone, b.ConsoleSolved, b.VaultUnlocked,
                b.MuleHappy, b.MuleSnore, b.MuleSniff, b.MuleSqueak, b.MuleLeap, b.MuleDrop, b.MuleHop, b.HauntBreath, b.HauntRing, b.HauntCrowd }
                .Any(c => c == null);

        /// <summary>The clips cut from recordings (Tools/Audio/recorded.py) that have no older generated namesake.</summary>
        static void FillRecordedClips(SoundBank b)
        {
            b.StepConcrete = Takes("Player/step_concrete", 4);
            b.StepTile = Takes("Player/step_tile", 4);
            b.StepWood = Takes("Player/step_wood", 4);
            b.StepSoft = Takes("Player/step_soft", 4);
            b.StepCarpet = Takes("Player/step_carpet", 4);
            b.StepMetal = Takes("Player/step_metal", 4);
            b.StepWet = Takes("Player/step_wet", 4);
            b.CrouchConcrete = Takes("Player/crouch_concrete", 4);
            b.CrouchTile = Takes("Player/crouch_tile", 4);
            b.CrouchWood = Takes("Player/crouch_wood", 4);
            b.CrouchSoft = Takes("Player/crouch_soft", 4);
            b.CrouchCarpet = Takes("Player/crouch_carpet", 4);
            b.CrouchMetal = Takes("Player/crouch_metal", 4);
            b.CrouchWet = Takes("Player/crouch_wet", 4);
            b.GasCough = Takes("Player/gas_cough", 3);
            b.WorkHack = Takes("Items/work_hack", 4);
            b.WorkPick = Takes("Items/work_pick", 4);
            b.WorkScrew = Takes("Items/work_screw", 3);
            b.WorkUnit = Takes("Items/work_unit", 3);
            b.UnlockUnit = Clip("Items/unlock_unit");
            b.LadderFoot = Takes("Player/ladder_foot", 4);
            b.LadderHand = Takes("Player/ladder_hand", 4);
            b.Cassettes = Takes("Music/cassette", Stealth.Items.ItemCatalog.CassetteSongs);
            b.MuleStep = Takes("Mule/mule_step", 4);
            b.GuardSteps = Takes("Robots/guard_step", 4);
            b.HeavySteps = Takes("Robots/heavy_step", 4);
            b.StompSteps = Takes("Robots/stomp_step", 4);
            b.LightSteps = Takes("Robots/light_step", 4);
            b.SpiderSteps = Takes("Robots/spider_step", 4);
            b.SpiderStitch = Takes("Robots/spider_stitch", 3);
            b.MulePack = Takes("Mule/mule_pack", 3);
            b.MuleDuct = Takes("Mule/mule_duct", 3);
            b.MuleChatter = Takes("Mule/mule_chatter", 3);
            b.MuleHappy = Clip("Mule/mule_happy");
            b.MuleSnore = Clip("Mule/mule_snore");
            b.MuleSniff = Clip("Mule/mule_sniff");
            b.MuleSqueak = Clip("Mule/mule_squeak");
            b.MuleLeap = Clip("Mule/mule_leap");
            b.MuleDrop = Clip("Mule/mule_drop");
            b.MuleHop = Clip("Mule/mule_hop");
            b.HauntChild = Takes("Haunt/haunt_child", 2);
            b.HauntGiggle = Takes("Haunt/haunt_giggle", 3);
            b.HauntLaugh = Takes("Haunt/haunt_laugh", 4);
            b.HauntBreath = Clip("Haunt/haunt_breath");
            b.HauntWhisperRu = Enumerable.Range(0, 5).Select(i => Clip($"Haunt/haunt_whisper_{i}_ru")).ToArray();
            b.HauntWhisperEn = Enumerable.Range(0, 5).Select(i => Clip($"Haunt/haunt_whisper_{i}_en")).ToArray();
            b.HauntRing = Clip("Haunt/haunt_ring");
            b.HauntCrowd = Clip("Haunt/haunt_crowd");
            b.TerminalGranted = Clip("Items/terminal_granted");
            b.TerminalHackDone = Clip("Items/terminal_hack_done");
            b.ConsoleSolved = Clip("Items/console_solved");
            b.VaultUnlocked = Clip("Items/vault_unlocked");
            b.DoorHeavyOpen = Clip("Environment/door_heavy_open");
            b.DoorHeavyShut = Clip("Environment/door_heavy_shut");
            b.DrawerOpen = Clip("Environment/drawer_open");
            b.DrawerClose = Clip("Environment/drawer_close");
            b.SteelDrawerOpen = Clip("Environment/steel_drawer_open");
            b.SteelDrawerClose = Clip("Environment/steel_drawer_close");
            b.CupboardOpen = Clip("Environment/cupboard_open");
            b.CupboardClose = Clip("Environment/cupboard_close");
            b.SteelCupboardOpen = Clip("Environment/steel_cupboard_open");
            b.SteelCupboardClose = Clip("Environment/steel_cupboard_close");
            b.FurnitureHitWood = Clip("Environment/furniture_hit_wood");
            b.FurnitureHitSteel = Clip("Environment/furniture_hit_steel");
            b.SwitchOn = Clip("Environment/switch_on");
            b.SwitchOff = Clip("Environment/switch_off");
            b.HatchOpen = Clip("Environment/hatch_open");
            b.GrilleOff = Clip("Environment/grille_off");
            b.SafeTick = Clip("Items/safe_tick");
            b.Clank = Clip("Items/clank");
            b.Latch = Clip("Items/latch");
            b.TerminalKey = Clip("Items/terminal_key");
            b.Bandage = Clip("Items/bandage");
            b.Drink = Clip("Items/drink");
        }

        static void FillLateClips(SoundBank b)
        {
            b.StepLight = Clip("Robots/step_light");
            b.SpiderStep = Clip("Robots/spider_step");
            b.MotorServo = Clip("Robots/motor_servo");
            b.GuardChase = Clip("Robots/guard_chase");
            b.RobotWheels = Clip("Robots/robot_wheels");
            b.MotorTurbine = Clip("Robots/motor_turbine");
            b.SpeakerMusic = Clip("Items/speaker_music");
            b.FuelGulp = Clip("Items/fuel_gulp");
            b.Heal = Clip("Items/heal");
            b.Craft = Clip("Items/craft");
            b.StunBlast = Clip("Items/stun_blast");
            b.CrateSearch = Clip("Items/crate_search");
            b.Unlock = Clip("Items/unlock");
            b.GateOpen = Clip("Environment/gate_open");
            b.CarEngine = Clip("Car/car_engine");
            b.CarStart = Clip("Car/car_start");
            b.CarStop = Clip("Car/car_stop");
            b.CarHorn = Clip("Car/car_horn");
            b.CarBump = Clip("Car/car_bump");
            b.DoorOpen = Clip("Environment/door_open");
            b.DoorShut = Clip("Environment/door_shut");
            FillNoticeClips(b);
        }

        static void FillNoticeClips(SoundBank b)
        {
            b.MotionBeep = Clip("Robots/motion_beep");
            b.SmotherStatic = Clip("Robots/smother_static");
            b.NoticeCamera = Clip("Robots/notice_camera");
            b.NoticeMotion = Clip("Robots/notice_motion");
            b.NoticeLidar = Clip("Robots/notice_lidar");
            b.NoticeFloor = Clip("Robots/notice_floor");
            b.FloorWarning = Clip("Robots/floor_warning");
            b.FloorOn = Clip("Robots/floor_on");
            b.FloorOff = Clip("Robots/floor_off");
            b.NoticeTurret = Clip("Robots/notice_turret");
            b.NoticeVacuum = Clip("Robots/notice_vacuum");
            b.NoticeSpider = Clip("Robots/notice_spider");
            b.SpiderCoil = Clip("Robots/spider_coil");
            b.SpiderLeap = Clip("Robots/spider_leap");
            b.NoticeRelay = Clip("Robots/notice_relay");
        }

        /// <summary>Music, ambience, alarm, a 2D voice and a pool of 3D voices; placed in the scene.</summary>
        internal static GameObject BuildAudioDirector(SoundBank bank) => Prefab(PrefabsDir + "/Audio/AudioDirector.prefab", () =>
        {
            var root = new GameObject("AudioDirector");
            var d = root.AddComponent<AudioDirector>();
            d.Bank = bank;
            AudioSource Source(string name) => Child(root.transform, name).AddComponent<AudioSource>();
            d.MusicA = Source("MusicA");
            d.MusicB = Source("MusicB");
            d.AmbienceInside = Source("AmbienceInside");
            d.AmbienceOutside = Source("AmbienceOutside");
            d.AlarmSource = Source("Alarm");
            d.Flat = Source("Flat");
            d.Voices = Enumerable.Range(0, 16).Select(i => Source($"Voice{i}")).ToArray();
            // the haunted ears (AudioDirector.UpdateHaunt): past the muffle at the ears — only the real world goes dull
            d.HauntVoice = Source("HauntVoice");
            d.HauntRing = Source("HauntRing");
            d.HauntCrowd = Source("HauntCrowd");
            d.SmotherStatic = Source("SmotherStatic");
            foreach (var s in new[] { d.HauntVoice, d.HauntRing, d.HauntCrowd, d.SmotherStatic }) { s.playOnAwake = false; s.bypassListenerEffects = true; }
            root.AddComponent<VoiceCapture>(); // this peer's microphone (voice chat)
            return root;
        });

        const string VoiceFlatPath = AudioDir + "/Voice/voice_flat.wav";

        /// <summary>
        /// A short loop of a constant full-scale signal (raw 16-bit PCM, not compressed): the voice of a player is
        /// multiplied into it on the audio thread (<see cref="VoicePlayback"/>), so Unity pans and spreads the voice in 3D
        /// as it does any clip.
        /// </summary>
        static AudioClip VoiceFlatClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFlatPath);
            if (clip != null) return clip;
            const int rate = 48000, samples = 4800;
            var full = System.IO.Path.GetFullPath(VoiceFlatPath);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full));
            using (var w = new System.IO.BinaryWriter(System.IO.File.Create(full)))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + samples * 2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                w.Write(samples * 2);
                for (int i = 0; i < samples; i++) w.Write(short.MaxValue);
            }
            AssetDatabase.ImportAsset(VoiceFlatPath);
            if (AssetImporter.GetAtPath(VoiceFlatPath) is AudioImporter importer)
            {
                var s = importer.defaultSampleSettings;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.PCM;
                s.preloadAudioData = true;
                importer.defaultSampleSettings = s;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(VoiceFlatPath);
        }

        /// <summary>The mouth of a player: plays their voice chat in 3D with the filters that place it in the house.</summary>
        internal static VoicePlayback AddVoice(Transform parent)
        {
            var go = Child(parent, "Voice", new Vector3(0f, 1.5f, 0.12f));
            var source = VoiceSource(go);
            var voice = go.AddComponent<VoicePlayback>(); // before the filters: they process what it writes
            voice.Source = source;
            (voice.LowPass, voice.Echo, voice.Reverb) = VoiceFilters(go);
            return voice;
        }

        /// <summary>The second place an echoing radio is heard from (off until its player carries one): a mouth of its own.</summary>
        internal static VoiceTwin AddVoiceTwin(Transform parent)
        {
            var go = Child(parent, "VoiceTwin", new Vector3(0f, 1.5f, 0f));
            var source = VoiceSource(go);
            var twin = go.AddComponent<VoiceTwin>();
            twin.Source = source;
            (twin.LowPass, twin.Echo, twin.Reverb) = VoiceFilters(go);
            go.SetActive(false);
            return twin;
        }

        /// <summary>A 3D source of the flat clip a voice is multiplied into.</summary>
        static AudioSource VoiceSource(GameObject go)
        {
            var source = go.AddComponent<AudioSource>();
            source.clip = VoiceFlatClip();
            source.loop = true;
            source.playOnAwake = false; // VoicePlayback starts it once it can multiply the voice in
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.spread = 0f;
            source.priority = 16; // voices are never the ones Unity drops
            source.rolloffMode = AudioRolloffMode.Custom; // the distance gain is VoiceAcoustics.DistanceGain
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            source.minDistance = 1f;
            source.maxDistance = 60f;
            return source;
        }

        /// <summary>What places the voice in the house: the walls' muffling, the room's echo and reverb.</summary>
        static (AudioLowPassFilter, AudioEchoFilter, AudioReverbFilter) VoiceFilters(GameObject go)
        {
            var low = go.AddComponent<AudioLowPassFilter>();
            low.cutoffFrequency = 22000f;
            low.lowpassResonanceQ = 1f;
            var echo = go.AddComponent<AudioEchoFilter>();
            echo.enabled = false;
            var reverb = go.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.Off;
            reverb.enabled = false;
            return (low, echo, reverb);
        }

        /// <summary>
        /// A talking robot's mouth (<see cref="RobotMouth"/>): a 3D source at its head with a flat rolloff (the line's gain is
        /// the mouth's) and the filters that place it in the house.
        /// </summary>
        internal static RobotMouth AddRobotMouth(Transform parent, Stealth.Enemies.Detector robot)
        {
            var go = Child(parent, "Mouth", new Vector3(0f, 1.6f, 0f));
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.spread = 0f;
            source.priority = 32;
            source.rolloffMode = AudioRolloffMode.Custom; // the distance gain is RobotVoiceSettings.Gain
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
            source.minDistance = 1f;
            source.maxDistance = 60f;
            var mouth = go.AddComponent<RobotMouth>();
            var low = go.AddComponent<AudioLowPassFilter>();
            low.cutoffFrequency = 22000f;
            low.lowpassResonanceQ = 1f;
            var echo = go.AddComponent<AudioEchoFilter>();
            echo.enabled = false;
            var reverb = go.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.Off;
            reverb.enabled = false;
            mouth.Source = source;
            mouth.LowPass = low;
            mouth.Echo = echo;
            mouth.Reverb = reverb;
            mouth.Robot = robot;
            return mouth;
        }

        /// <summary>
        /// A looping 3D sound on a prefab (configured at runtime by <see cref="LoopSound"/>); <paramref name="fullSpeed"/> > 0:
        /// heard only while it moves, full at that speed.
        /// </summary>
        internal static void AddLoop(GameObject root, AudioClip clip, float pitch = 1f, float fullSpeed = 0f)
        {
            var source = root.AddComponent<AudioSource>();
            source.clip = clip;
            source.pitch = pitch;
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            var loop = root.AddComponent<LoopSound>();
            loop.Source = source;
            loop.FullSpeed = fullSpeed;
        }
    }
}
