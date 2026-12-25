using Stealth.Game;
using Stealth.Player;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The bunker AI's terminal in the ops room (prefab Level/Sewer/Bunker/BunkerTerminal, put by <see cref="SewerLocation"/>
    /// where <see cref="CampPlan.Chief"/> says; the AI has no body): while it has an errand to give — none taken, something
    /// left to build — an exclamation mark hangs over the console and every few seconds it calls the team over aloud
    /// (<see cref="CampChiefRules"/>, to one player or to several; its voice only, no text). E at the console: the server gives
    /// the team the camp's nearest goal (<see cref="MetaRules.ChiefErrand"/>, GameManager.ChiefServer), shown to everyone
    /// under the tasks in the top left until it is done; it says what to do.
    /// </summary>
    public class CampChief : Interactable
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [Tooltip("The exclamation mark over his head (an icon: shown while he has an errand to give; it turns to the camera and bobs).")]
        [SerializeField] internal Transform Mark;

        /// <summary>How far the mark bobs up and down, and how fast.</summary>
        const float BobHeight = 0.06f, BobSpeed = 2.2f;
        /// <summary>Where its voice comes from (the console's loudspeaker, over the root).</summary>
        static readonly Vector3 Mouth = new(0f, 1.6f, 0f);
        /// <summary>Where one uses it: at the console's keyboard (its front +Z).</summary>
        static readonly Vector3 Keyboard = new(0f, 1.0f, 0.55f);

        Vector3 m_MarkRest;
        int m_LastErrand = -1, m_Call = -1;
        float m_QuietUntil = -1f, m_Clock;
        System.Collections.Generic.Dictionary<string, AudioClip> m_Voice;

        public override UseKind Kind => UseKind.Chief;
        public override float Reach => 3.0f;
        public override float AimRadius => 0.9f;
        public override Vector3 Point => transform.TransformPoint(Keyboard);
        /// <summary>The aim takes the whole console: from its keyboard up over its screens, wide as the desk.</summary>
        protected override (Vector3 from, Vector3 to, float radius) Span =>
            (Point, transform.TransformPoint(Keyboard + new Vector3(0f, 0.75f, -0.25f)), AimRadius);

        /// <summary>Sets it up in the camp: the only one (index 0).</summary>
        public void Setup()
        {
            Configure(0);
            if (Mark != null) m_MarkRest = Mark.localPosition;
            m_LastErrand = InRun ? View.Errand : -1;
        }

        /// <summary>He has an errand to give now: the team in the camp, none taken, something left to build.</summary>
        bool Offers => InRun && View.InCamp && View.Errand < 0 && SomethingToBuild(Camp);

        MetaProgress m_ErrandOf;          // whose counters, at which version, the errand was looked for in
        int m_ErrandVersion;
        MetaSettings m_ErrandRules;
        bool m_ErrandKnown, m_HasErrand;

        /// <summary>The camp has a goal left to give (<see cref="MetaRules.ChiefErrand"/>): looked for again only when its counters change.</summary>
        bool SomethingToBuild(MetaProgress camp)
        {
            var rules = GameManager.CampRules;
            int version = camp != null ? camp.Version : -1;
            if (m_ErrandKnown && camp == m_ErrandOf && version == m_ErrandVersion && rules == m_ErrandRules) return m_HasErrand;
            m_ErrandKnown = true;
            m_ErrandOf = camp;
            m_ErrandVersion = version;
            m_ErrandRules = rules;
            return m_HasErrand = MetaRules.ChiefErrand(camp, rules).building >= 0;
        }

        public override bool Usable(PlayerController player) => Offers;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Offers;
            return available ? Loc.T("use.chief") : null;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CampChief.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            bool offers = Offers;
            if (Mark != null)
            {
                if (Mark.gameObject.activeSelf != offers) Mark.gameObject.SetActive(offers);
                if (offers) Mark.localPosition = m_MarkRest + Vector3.up * (BobHeight * Mathf.Sin(Time.time * BobSpeed));
            }
            if (!InRun) return;

            int players = Mathf.Max(1, PlayerController.All.Count);
            // the errand given: what to do (asked of the car's terminal, its AI says it)
            if (View.Errand >= 0 && m_LastErrand < 0 && View.InCamp && !View.ErrandFromCar)
            {
                m_QuietUntil = Time.time + CampChiefRules.GiveFor;
                Say(CampChiefRules.Line(CampChiefRules.GiveKey((CampBuilding)View.Errand), players));
            }
            m_LastErrand = View.Errand;
            if (Time.time < m_QuietUntil) return;

            // calling the team over while he has an errand and someone is near enough to hear
            var me = LocalPlayer;
            bool near = me != null && (me.transform.position - transform.position).sqrMagnitude < CampChiefRules.CallReach * CampChiefRules.CallReach;
            m_Clock = offers && near ? m_Clock + Time.deltaTime : 0f;
            int call = offers && near ? CampChiefRules.CallAt(m_Clock) : -1;
            if (call < 0) { m_Call = -1; return; }
            if (call == m_Call) return;
            m_Call = call;
            Say(CampChiefRules.Line(CampChiefRules.CallKey(call, Camp.Count(CampBuilding.Hr) == 0), players));
        }

        /// <summary>Says a line aloud from where he stands (the clip of the game's language).</summary>
        void Say(string key)
        {
            var bank = Stealth.Audio.Sfx.Bank;
            if (bank == null || bank.ChiefVoice == null) return;
            if (m_Voice == null)
            {
                m_Voice = new System.Collections.Generic.Dictionary<string, AudioClip>();
                foreach (var c in bank.ChiefVoice) if (c != null) m_Voice[c.name] = c;
            }
            if (m_Voice.TryGetValue(CampChiefRules.ClipName(key, Loc.Language), out var clip))
                Stealth.Audio.Sfx.At(clip, transform.TransformPoint(Mouth), 1f, Stealth.Audio.Sfx.Group.Items);
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("CampChief.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            // the mark turns about the vertical to whoever looks at it
            if (Mark == null || !Mark.gameObject.activeSelf) return;
            var cam = SceneQuery.ViewCamera();
            if (cam == null) return;
            var to = Mark.position - cam.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-4f) Mark.rotation = Quaternion.LookRotation(to);
        }
    }
}
