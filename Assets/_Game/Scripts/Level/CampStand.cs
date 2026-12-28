using System.Collections.Generic;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// A building's place at its station in the bunker (prefab Level/Sewer/CampStand, put by <see cref="SewerLocation"/> where
    /// the camp's plan says: <see cref="SewerPlan.CampStands"/>): the point before the station one uses it at, and a paper
    /// notice taped on the wall beside the station (<see cref="Hang"/>) — a question mark until the building is built, its name
    /// after. E at a built one where something is picked (the crew rig: a class, the dispenser: a start item) opens its sheet
    /// on this peer (UI.CampPickScreen); the server checks the pick (<see cref="GameManager.CampPickAllowed"/>).
    /// Docs/Metaprogression.md.
    /// </summary>
    public class CampStand : Interactable
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static bool InRun => Run.Active;

        /// <summary>Every stand standing now (the server checks a pick against its stand's reach).</summary>
        static readonly List<CampStand> s_Stands = new();
        public static readonly Registry<CampStand> Stands = new(s_Stands);

        [Tooltip("The paper notice (a world canvas, its readable face toward its −Z): hung on the wall by Hang.")]
        [SerializeField] internal RectTransform Notice;
        [Tooltip("The notice's text: «?» until the building is built, its name after.")]
        [SerializeField] internal Text Title;
        [Tooltip("Under the «?» of a building not built yet: what builds it (the board's goal, «Исследуйте 1 дом»); empty once built.")]
        [SerializeField] internal Text Goal;

        /// <summary>Which building this is.</summary>
        public CampBuilding Building { get; private set; }

        int m_ShownLevel = -1;
        MetaProgress m_LevelOf;          // whose counters, at which version, it was taken from
        int m_LevelVersion;
        MetaSettings m_LevelRules;

        public override UseKind Kind => UseKind.CampStand;
        public override float Reach => 3.0f;
        public override float AimRadius => AimWide;
        public override Vector3 Point => transform.position + Vector3.up * 0.9f;
        /// <summary>
        /// How wide the aim at a station is: a tall capsule round the use point from the shins to above the head, so the
        /// crosshair takes the station anywhere on its front (the use point stands half a metre before it).
        /// </summary>
        public const float AimWide = 1.15f, AimLow = 0.35f, AimHigh = 1.75f;
        protected override (Vector3 from, Vector3 to, float radius) Span =>
            (transform.position + Vector3.up * AimLow, transform.position + Vector3.up * AimHigh, AimWide);

        /// <summary>Sets up the stand as <paramref name="building"/>'s place.</summary>
        public void Setup(CampBuilding building)
        {
            Building = building;
            m_ShownLevel = -1;
            Configure((int)building);
        }

        /// <summary>Tapes the notice on the wall: its middle at <paramref name="at"/>, its face along the pose's +Z (world).</summary>
        public void Hang(Pose at)
        {
            if (Notice != null) Notice.SetPositionAndRotation(at.position, at.rotation * Quaternion.Euler(0f, 180f, 0f));
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            s_Stands.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            s_Stands.Remove(this);
        }

        /// <summary>
        /// A stand of <paramref name="building"/> within reach of <paramref name="position"/> (flat, its reach and a little more),
        /// or null. (By the place, not the first of its kind: another camp's stand, still standing, failed every pick here.)
        /// </summary>
        public static CampStand Near(CampBuilding building, Vector3 position)
        {
            foreach (var s in Stands)
                if (s != null && s.isActiveAndEnabled && s.Building == building && ServerReach.WithinFlat(position, s.Point, s.Reach + PickSlack)) return s;
            return null;
        }

        /// <summary>How much farther than its reach a player may stand and still pick at a stand (the sheet stays open that far), metres.</summary>
        public const float PickSlack = 0.6f;

        /// <summary>What builds <paramref name="building"/>'s first level, as the board says it: «Исследуйте 1 дом».</summary>
        public static string GoalLine(CampBuilding building)
        {
            int target = MetaRules.CountFor(building, 1, GameManager.CampRules);
            return string.Format(Loc.Plural(MetaRules.GoalKey(building), target), target);
        }

        /// <summary>The building's level now (the host's camp; 0 with no game).</summary>
        int LevelNow => InRun ? MetaRules.Level(Building, Camp, GameManager.CampRules) : 0;

        /// <summary>The table key of a building's name (<c>camp.hr</c>, <c>camp.storehouse</c>…).</summary>
        public static string NameKey(CampBuilding building) => MetaRules.NameKey(building);

        public override bool Usable(PlayerController player) => MetaRules.HasSheet(Building) && LevelNow > 0;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = MetaRules.HasSheet(Building) && LevelNow > 0;
            return available ? Loc.T(NameKey(Building)) : null;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CampStand.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Title == null) return;
            var camp = InRun ? Camp : null;
            var rules = GameManager.CampRules;
            int version = camp != null ? camp.Version : -1;
            // the level follows the camp's counters alone: looked at again only when they have changed
            if (m_ShownLevel >= 0 && camp == m_LevelOf && version == m_LevelVersion && rules == m_LevelRules) return;
            m_LevelOf = camp;
            m_LevelVersion = version;
            m_LevelRules = rules;
            int level = MetaRules.Level(Building, camp, rules);
            if (level == m_ShownLevel) return;
            m_ShownLevel = level;
            Title.text = level > 0 ? Loc.T(NameKey(Building)) : "?";
            if (Goal != null) Goal.text = level > 0 ? "" : GoalLine(Building);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Stands.Clear();
        }
    }
}
