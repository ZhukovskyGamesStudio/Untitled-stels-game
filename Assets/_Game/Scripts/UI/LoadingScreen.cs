using Stealth.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The loading screen: where to, a bar and its percents over everything. Two of them, one look: the menu's while the
    /// game comes in (<see cref="Boot"/>), the HUD's while the team is taken to another place (<see cref="HudLoadingFade"/>).
    /// Whoever holds it calls <see cref="Show"/> every frame; the bar glides and never goes back (<see cref="LoadingSteps"/>).
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        [SerializeField] internal CanvasGroup Group;
        [Tooltip("Where to: the game's name, the house's kind")]
        [SerializeField] internal Text Title;
        [Tooltip("«Loading…», or that it failed")]
        [SerializeField] internal Text Word;
        [SerializeField] internal BarView Bar;
        [SerializeField] internal Text Percent;
        [Tooltip("Out of the game: only when the loading failed")]
        [SerializeField] internal Button Quit;

        /// <summary>Seconds it takes to go once the place is there.</summary>
        const float FadeOut = 0.35f;

        /// <summary>A long frame moves the bar no further than this one would.</summary>
        const float LongestStep = 0.05f;

        bool m_Up;
        float m_Shown;
        int m_Percent = -1;

        void Awake() => Quit.onClick.AddListener(Application.Quit);

        /// <summary>Up with this title and share of the way, or going away.</summary>
        public void Show(bool on, string title = null, float share = 0f, bool failed = false)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, LongestStep);
            if (on)
            {
                if (!m_Up) (m_Up, m_Shown, Group.alpha) = (true, 0f, 1f);
                Ui.Show(this, true);
                Title.text = title;
                Word.text = Loc.T(failed ? "loading.failed" : "boot.loading");
                Ui.Show(Quit, failed);
            }
            else
            {
                if (!gameObject.activeSelf) return;
                m_Up = false;
                share = 1f;
                m_Shown = 1f;
                Group.alpha -= Time.unscaledDeltaTime / FadeOut;
                if (Group.alpha <= 0f) Ui.Show(this, false);
            }
            Group.blocksRaycasts = on;
            m_Shown = LoadingSteps.Glide(m_Shown, share, dt);
            Bar.Set(m_Shown, UiPalette.Amber);
            int percent = Mathf.FloorToInt(m_Shown * 100f + 0.5f);
            if (percent == m_Percent) return;
            m_Percent = percent;
            Percent.text = percent + "%";
        }

        /// <summary>Gone at once (the session is over).</summary>
        public void Hide()
        {
            m_Up = false;
            Ui.Show(this, false);
        }
    }
}
