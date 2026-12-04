using Stealth.Game;
using Stealth.Player;
using Stealth.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.Level
{
    /// <summary>
    /// The camp's chief (prefab Level/Sewer/Camp/CampChief, put by <see cref="SewerLocation"/> where
    /// <see cref="CampPlan.Chief"/> says, beside the HR tent): while he has an errand to give — none taken, something left
    /// to build — an exclamation mark hangs over his head and every few seconds he calls the team over in a speech bubble
    /// (<see cref="CampChiefRules"/>, to one player or to several). E talks to him: the server gives the team the camp's
    /// nearest goal (<see cref="MetaRules.ChiefErrand"/>, GameManager.ChiefServer), shown to everyone under the tasks in the
    /// top left until it is done; he says what to do.
    /// </summary>
    public class CampChief : Interactable
    {
        [Tooltip("The chief himself (a person living down here).")]
        public Resident Body;
        [Tooltip("The exclamation mark over his head (shown while he has an errand to give; it turns to the camera and bobs).")]
        public Transform Mark;
        [Tooltip("The speech bubble over his head (turns to the camera).")]
        public Transform Bubble;
        [Tooltip("The bubble's line.")]
        public Text Line;

        /// <summary>How far the mark bobs up and down, and how fast.</summary>
        const float BobHeight = 0.06f, BobSpeed = 2.2f;

        Vector3 m_MarkRest;
        int m_LastErrand = -1, m_Call = -1;
        float m_GiveUntil = -1f, m_Clock;
        string m_Said;

        public override UseKind Kind => UseKind.Chief;
        public override float Reach => 2.4f;
        public override float AimRadius => 0.6f;
        public override Vector3 Point => transform.position + Vector3.up * 1.1f;

        /// <summary>Sets him up in the camp: the only one (index 0), dressed as himself.</summary>
        public void Setup()
        {
            Configure(0);
            if (Body != null) Body.Dress(CampChiefRules.Look(), 3);
            if (Mark != null) m_MarkRest = Mark.localPosition;
            if (Bubble != null) Bubble.gameObject.SetActive(false);
            var gm = GameManager.Instance;
            m_LastErrand = gm != null ? gm.Errand : -1;
        }

        /// <summary>He has an errand to give now: the team in the camp, none taken, something left to build.</summary>
        static bool Offers
        {
            get
            {
                var gm = GameManager.Instance;
                return gm != null && gm.InCamp && gm.Errand < 0 && MetaRules.ChiefErrand(gm.Camp, GameManager.CampRules).building >= 0;
            }
        }

        public override bool Usable(PlayerController player) => Offers;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Offers;
            return available ? Loc.T("use.chief") : null;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool offers = Offers;
            if (Mark != null)
            {
                Ui.Show(Mark.gameObject, offers);
                if (offers) Mark.localPosition = m_MarkRest + Vector3.up * (BobHeight * Mathf.Sin(Time.time * BobSpeed));
            }
            if (gm == null || Bubble == null) return;

            int players = Mathf.Max(1, PlayerController.All.Count);
            // the errand given: what to do, for a few seconds
            if (gm.Errand >= 0 && m_LastErrand < 0 && gm.InCamp)
            {
                m_GiveUntil = Time.time + CampChiefRules.GiveFor;
                Say(CampChiefRules.Line(CampChiefRules.GiveKey((CampBuilding)gm.Errand), players));
            }
            m_LastErrand = gm.Errand;
            if (Time.time < m_GiveUntil) return;

            // calling the team over while he has an errand and someone is near enough to hear
            var me = PlayerController.Local;
            bool near = me != null && (me.transform.position - transform.position).sqrMagnitude < CampChiefRules.CallReach * CampChiefRules.CallReach;
            m_Clock = offers && near ? m_Clock + Time.deltaTime : 0f;
            int call = offers && near ? CampChiefRules.CallAt(m_Clock) : -1;
            if (call < 0) { m_Call = -1; Say(null); return; }
            if (call == m_Call) return;
            m_Call = call;
            bool first = gm.Camp.Count(CampBuilding.Hr) == 0;
            Say(CampChiefRules.Line(CampChiefRules.CallKey(call, first), players));
        }

        void Say(string key)
        {
            if (key == m_Said) return;
            m_Said = key;
            Ui.Show(Bubble.gameObject, key != null);
            if (key != null && Line != null) Line.text = Loc.T(key);
        }

        void LateUpdate()
        {
            // the mark and the bubble turn about the vertical to whoever looks at them
            var cam = PlayerController.Local != null ? PlayerController.Local.Camera : Camera.main;
            if (cam == null) return;
            foreach (var t in new[] { Mark, Bubble })
            {
                if (t == null || !t.gameObject.activeSelf) continue;
                var to = t.position - cam.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(to);
            }
        }
    }
}
