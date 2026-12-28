using System.Collections.Generic;
using Stealth.Audio;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The van's terminal, the AI of the Bunker on its line (Tools/Blender/van_interior.py terminal()): it speaks from the
    /// terminal's loudspeaker when something has happened (<see cref="CarAiRules.Next"/>: every peer hears it, each from the
    /// replicated run), and its tube shows the errand and the fuel (UI.CarTerminalView). E standing at it: in the camp the
    /// errand it has for the team is taken (as from the camp's chief, <see cref="GameCamp.ChiefServer"/>: then every peer hears it given),
    /// else it says what to do now — to whoever asked. Under the car's body, not its model: a mirrored model would mirror the words.
    /// </summary>
    public class CarTerminal : Interactable
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IRunView View => Run.View;
        static MetaProgress Camp => Run.Camp;

        [SerializeField] internal Car Car;
        [Tooltip("The loudspeaker the AI speaks from.")]
        [SerializeField] internal AudioSource Voice;

        CarAiState m_Now;
        CarAiMemory m_Memory;
        bool m_Watched;
        Dictionary<string, AudioClip> m_Clips;

        public override UseKind Kind => UseKind.CarTerminal;
        public override float Reach => 2f;
        public override float AimRadius => 0.4f;
        public override Vector3 Point => transform.position;
        public override Transform ReachRoot => Car != null ? Car.transform : transform;

        /// <summary>The line said last and when it began (<see cref="Time.time"/>): the tube types it.</summary>
        public CarAiLine Said { get; private set; }
        public float SaidAt { get; private set; } = float.NegativeInfinity;

        int m_SaidLetters;

        void Awake() => Index = 0;

        public override bool Usable(PlayerController player) => InRun && Car != null && player != null && player.InCar;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Usable(player);
            return available ? Loc.T(m_Now.Errand < 0 && m_Now.Offers ? "use.chief" : "use.car_terminal") : null;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarTerminal.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (!InRun || Car == null) { m_Watched = false; m_Memory = default; return; }
            var was = m_Now;
            m_Now = Read();
            // (the first look at the run is not news: a player who has just joined)
            if (m_Watched) Say(CarAiRules.Next(was, m_Now, Speaking, ref m_Memory));
            m_Watched = true;
        }

        bool Speaking => Voice != null && Voice.isPlaying || CarAiRules.Speaking(Time.time - SaidAt, m_SaidLetters);

        CarAiState Read() => new()
        {
            Phase = View.Phase,
            InCamp = View.InCamp,
            Driving = Car.Scripted,
            Results = View.ResultsFresh,
            Errand = View.Errand,
            AskedHere = View.ErrandFromCar,
            Offers = View.InCamp && View.Errand < 0 && ErrandLeft(Camp),
            Chosen = View.ChosenLane >= 0,
            Fuel = View.Collected,
            Need = View.FuelNeeded,
        };

        MetaProgress m_LeftOf;            // whose counters, at which version, an errand was looked for in
        int m_LeftVersion = int.MinValue;
        bool m_Left;

        /// <summary>The camp has an errand left to give: looked for again only when its counters change.</summary>
        bool ErrandLeft(MetaProgress camp)
        {
            int version = camp != null ? camp.Version : -1;
            if (camp == m_LeftOf && version == m_LeftVersion) return m_Left;
            m_LeftOf = camp;
            m_LeftVersion = version;
            return m_Left = MetaRules.ChiefErrand(camp, GameManager.CampRules).building >= 0;
        }

        /// <summary>
        /// The local player asked it (E): it answers here; true — it has an errand, which the server is to give the team
        /// (it says so on every peer once it is given).
        /// </summary>
        internal bool Ask()
        {
            var line = CarAiRules.Answer(m_Now);
            if (line == CarAiLine.Give) return true;
            Say(line);
            return false;
        }

        /// <summary>Says a line aloud and types it on the tube.</summary>
        void Say(CarAiLine line)
        {
            if (line == CarAiLine.None) return;
            Said = line;
            SaidAt = Time.time;
            m_SaidLetters = Loc.T(CarAiRules.Key(line)).Length;
            var bank = Sfx.Bank;
            if (bank == null || bank.AiVoice == null || Voice == null) return;
            if (m_Clips == null)
            {
                m_Clips = new Dictionary<string, AudioClip>();
                foreach (var c in bank.AiVoice) if (c != null) m_Clips[c.name] = c;
            }
            // (a language it has no voice in hears the English one; the tube is written in the player's)
            if (!m_Clips.TryGetValue(CarAiRules.ClipName(line, Loc.Language), out var clip)
                && !m_Clips.TryGetValue(CarAiRules.ClipName(line, Language.En), out clip)) return;
            Voice.Stop(); // (a new line cuts the old one: it is one voice)
            Voice.clip = clip;
            Voice.volume = Mathf.Clamp01(Tuning.Audio.Mix.Items * Sfx.Muffle(transform.position));
            Voice.Play();
        }
    }
}
