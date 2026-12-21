using System.Collections.Generic;
using Stealth.Items;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The safe minigame on screen (prefab UI/HUD): a chrome-bezelled combination dial that turns with the mouse (a tick
    /// for every number, numbers every five, a fluted knob turning with it, a fixed gold pointer, the number on the knob's
    /// cap), three recessed code windows that light up with the numbers found (a LED under each: waiting, listening,
    /// found), and an oscilloscope — every click of the dial is a pulse running across it, as tall and as green as the
    /// dial is close. The panel pops in; a wrong try shakes it red, a right one rings green (kept for a dial with nothing
    /// in the world to turn). At a safe the dial turns on the safe's own door (<see cref="SafeBox"/>, its lamps show the
    /// numbers found), at a vault panel on the panel (<see cref="Level.VaultConsole"/>, its LEDs), and the screen shows only
    /// the recorder — a strip of graph paper low in the middle (<see cref="ScopeRoot"/>).
    /// Rules: <see cref="SafeLock"/>; input: <see cref="PlayerController.Cracking"/>; this only shows it.
    /// </summary>
    public class SafeCrackView : MonoBehaviour
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [SerializeField] internal GameObject Root;
        [Tooltip("What shakes on a wrong try and pops in on opening (the panel with its shadow).")]
        [SerializeField] internal RectTransform Panel;
        [Tooltip("Rotates with the dial: ticks, numbers and the knob are its children.")]
        [SerializeField] internal RectTransform Dial;
        [SerializeField] internal Image TickPrefab;
        [SerializeField] internal Text NumberPrefab;
        [SerializeField] internal float TickRadius = 126f;
        [SerializeField] internal float NumberRadius = 82f;
        [Tooltip("A red flash over the panel / over the dial's face on a wrong try.")]
        [SerializeField] internal Image Flash, FaceFlash;
        [Tooltip("A ring around the dial that pulses green when a number is found.")]
        [SerializeField] internal Image Ring;
        [SerializeField] internal Image[] Slots, SlotGlows, SlotLeds;
        [SerializeField] internal Text[] SlotTexts;
        [SerializeField] internal Text Readout;
        [SerializeField] internal Image ReadoutGlow;
        [Tooltip("The oscilloscope's drawing area and its trace: the pen's line and its bleed into the paper under it.")]
        [SerializeField] internal RectTransform Trace;
        [SerializeField] internal InkLine TraceLine, TraceGlow;
        [SerializeField] internal Text Hint;

        [Header("At a safe: the recorder alone")]
        [SerializeField] internal GameObject ScopeRoot;
        [Tooltip("What shakes on a wrong try (the strip with its shadow).")]
        [SerializeField] internal RectTransform ScopePanel;
        [SerializeField] internal RectTransform ScopeTrace;
        [SerializeField] internal InkLine ScopeLine, ScopeGlow;
        [SerializeField] internal Image ScopeFlash;

        // on steel: numbers lit amber, a yellow glow over the well being listened for, green once found, the recorder's
        // trace the blueprint's cyan far off and red close by
        static readonly Color Gold = UiPalette.Amber, Mark = UiPalette.MarkYellow, Green = UiPalette.Ready, Red = UiPalette.Alert,
            LedOff = UiPalette.SteelDeep, TraceCold = UiPalette.Glow;

        /// <summary>How fast a pulse runs across the scope (its widths per second), and how many are remembered.</summary>
        const float ScopeSpeed = 0.55f;
        const int Pulses = 10;

        readonly List<GameObject> m_Marks = new();
        readonly float[] m_PulseTime = new float[Pulses], m_PulseAmp = new float[Pulses];
        int m_PulseNext;
        int m_Built = -1, m_LastNumber = -1;
        int m_HintControls = -1, m_HintLoc = -1;
        float m_OpenedAt = -10f;
        Vector2 m_PanelHome, m_ScopeHome;
        bool m_Home, m_WasShown;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("SafeCrackView.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var me = LocalPlayer;
            var dial = me != null ? me.Cracking : null;
            // at a safe and at a vault panel's dial alike the dial turns on the thing itself: only the recorder here
            bool atSafe = dial != null && (me.CrackingSafe != null || me.CrackingConsole != null) && ScopeRoot != null;
            Ui.Show(Root, dial != null && !atSafe);
            if (ScopeRoot != null) Ui.Show(ScopeRoot, atSafe);
            if (dial == null) { m_WasShown = false; return; }
            float now = Time.time;
            if (!m_Home) { m_PanelHome = Panel.anchoredPosition; m_ScopeHome = ScopePanel != null ? ScopePanel.anchoredPosition : Vector2.zero; m_Home = true; }
            if (!m_WasShown)
            {
                m_WasShown = true;
                m_OpenedAt = now;
                m_LastNumber = dial.Number;
                for (int i = 0; i < Pulses; i++) m_PulseTime[i] = -100f;
            }
            if (atSafe)
            {
                ShowRecorder(me, dial, now);
                return;
            }
            Build(dial.DialSize);

            // Opening: the panel pops in.
            float open = Mathf.Clamp01((now - m_OpenedAt) / 0.18f);
            Panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - (1f - open) * (1f - open));

            // The dial turns (the knob with it), the pointer stays on top.
            Dial.localRotation = Quaternion.Euler(0, 0, dial.Dial / dial.DialSize * 360f);
            Readout.text = dial.Number.ToString("00");

            // The scope: every click of the dial is a pulse as tall as the dial is close.
            float close = dial.Closeness();
            if (dial.Number != m_LastNumber)
            {
                m_LastNumber = dial.Number;
                m_PulseTime[m_PulseNext] = now;
                m_PulseAmp[m_PulseNext] = SafeScope.PulseHeight(close);
                m_PulseNext = (m_PulseNext + 1) % Pulses;
            }
            DrawScope(now, close, Trace, TraceLine, TraceGlow);
            ReadoutGlow.color = Mark.A(0.08f + 0.3f * close);

            // The code windows: the numbers found so far; the one being listened for blinks its LED.
            for (int i = 0; i < Slots.Length; i++)
            {
                bool used = i < dial.Digits;
                Ui.Show(Slots[i], used);
                if (!used) continue;
                bool found = i < dial.Found, current = i == dial.Found;
                SlotTexts[i].text = found ? dial.CodeAt(i).ToString("00") : current ? "--" : "";
                SlotTexts[i].color = found ? Green : new Color(Gold.r, Gold.g, Gold.b, 0.35f + 0.25f * Mathf.Sin(now * 5f));
                SlotGlows[i].color = found ? UiPalette.MarkGreen.A(0.6f) : current ? Mark.A(0.55f) : Color.clear;
                SlotLeds[i].color = found ? UiPalette.MarkGreen : current ? Color.Lerp(LedOff, Mark, 0.5f + 0.5f * Mathf.Sin(now * 7f)) : LedOff;
            }

            // A try: red shake for a wrong number, a green ring for a right one.
            float age = now - me.LastTryTime;
            bool wrong = me.LastTry == SafeLock.Result.Wrong && age < 0.45f;
            bool right = me.LastTry == SafeLock.Result.Digit && age < 0.6f;
            Panel.anchoredPosition = m_PanelHome + (wrong ? new Vector2(Mathf.Sin(age * 90f) * 9f * (1f - age / 0.45f), 0f) : Vector2.zero);
            Ui.Show(Flash, wrong);
            Ui.Show(FaceFlash, wrong);
            if (wrong)
            {
                Flash.color = new Color(Red.r, Red.g, Red.b, 0.3f * (1f - age / 0.45f));
                FaceFlash.color = new Color(Red.r, Red.g, Red.b, 0.35f * (1f - age / 0.45f));
            }
            Ui.Show(Ring, right);
            if (right)
            {
                float k = age / 0.6f;
                Ring.rectTransform.localScale = Vector3.one * (1f + 0.2f * k);
                Ring.color = new Color(Green.r, Green.g, Green.b, 0.85f * (1f - k));
            }

            if (m_HintControls != Controls.Version || m_HintLoc != Loc.Version || Hint.text.Length == 0)
            {
                m_HintControls = Controls.Version;
                m_HintLoc = Loc.Version;
                Hint.text = Loc.F("safe.hint", Loc.T("key.mouse"), Loc.T("key.lmb"), Controls.Label(GameAction.Interact), Loc.T("key.esc"));
            }
        }

        /// <summary>
        /// At a safe: only the recorder (the dial and the lamps of the numbers found are on the door) — the trace, a red flash
        /// and a shake for a wrong try.
        /// </summary>
        void ShowRecorder(PlayerController me, SafeLock dial, float now)
        {
            float open = Mathf.Clamp01((now - m_OpenedAt) / 0.18f);
            ScopePanel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, 1f - (1f - open) * (1f - open));
            float close = dial.Closeness();
            if (dial.Number != m_LastNumber)
            {
                m_LastNumber = dial.Number;
                m_PulseTime[m_PulseNext] = now;
                m_PulseAmp[m_PulseNext] = SafeScope.PulseHeight(close);
                m_PulseNext = (m_PulseNext + 1) % Pulses;
            }
            DrawScope(now, close, ScopeTrace, ScopeLine, ScopeGlow);
            float age = now - me.LastTryTime;
            bool wrong = me.LastTry == SafeLock.Result.Wrong && age < 0.45f;
            ScopePanel.anchoredPosition = m_ScopeHome + (wrong ? new Vector2(Mathf.Sin(age * 90f) * 9f * (1f - age / 0.45f), 0f) : Vector2.zero);
            if (ScopeFlash != null)
            {
                Ui.Show(ScopeFlash, wrong);
                if (wrong) ScopeFlash.color = new Color(Red.r, Red.g, Red.b, 0.3f * (1f - age / 0.45f));
            }
        }

        /// <summary>Points along the trace (one every couple of canvas units: smooth at any size).</summary>
        const int TracePoints = 140;
        static readonly List<Vector2> s_Points = new();

        /// <summary>
        /// The trace across the scope: a faint hum, and each remembered click a damped ripple that entered at the right edge
        /// and runs to the left. Its colour warms from cold teal to bright green as the dial gets close.
        /// </summary>
        void DrawScope(float now, float close, RectTransform trace, InkLine line, InkLine glow)
        {
            if (line == null) return;
            var size = trace.rect.size;
            var ink = Color.Lerp(TraceCold, Red, close * close);
            s_Points.Clear();
            for (int i = 0; i <= TracePoints; i++)
            {
                float x = i / (float)TracePoints;
                s_Points.Add(new Vector2((x - 0.5f) * size.x, Mathf.Clamp(ScopeY(x, now), -1f, 1f) * size.y * 0.47f));
            }
            line.color = ink;
            line.SetPoints(s_Points);
            if (glow == null) return;
            glow.color = ink.A(0.06f + 0.12f * close); // ink does not glow: just a little bleed into the paper
            glow.SetPoints(s_Points);
        }

        /// <summary>The trace's height at <paramref name="x"/> (0 left .. 1 right), about -1..1.</summary>
        float ScopeY(float x, float now)
        {
            float y = (Mathf.PerlinNoise(x * 18f, now * 2.3f) - 0.5f) * 0.08f;
            for (int k = 0; k < Pulses; k++)
            {
                float age = now - m_PulseTime[k];
                if (age < 0f || age > 2.5f) continue;
                float u = 1f - age * ScopeSpeed - x;                 // how far behind the pulse's front this point is
                if (u < -0.01f || u > 0.16f) continue;
                u = Mathf.Max(0f, u);
                y += m_PulseAmp[k] * SafeScope.Ripple(u);
            }
            return y;
        }

        /// <summary>A tick for every number, a longer one with the number every fifth (instances of the prefabs).</summary>
        void Build(int size)
        {
            if (m_Built == size) return;
            m_Built = size;
            foreach (var go in m_Marks) Destroy(go);
            m_Marks.Clear();
            for (int n = 0; n < size; n++)
            {
                float a = -n / (float)size * Mathf.PI * 2f + Mathf.PI / 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float rot = -n / (float)size * 360f;
                bool major = n % 5 == 0;
                var tick = Instantiate(TickPrefab, Dial, false);
                tick.rectTransform.anchoredPosition = dir * (TickRadius - (major ? 8f : 4.5f));
                tick.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
                tick.rectTransform.sizeDelta = major ? new Vector2(3f, 16f) : new Vector2(1.5f, 9f);
                tick.color = major ? UiPalette.Etch : UiPalette.EtchSoft.A(0.8f);
                tick.transform.SetAsFirstSibling();                       // under the knob
                m_Marks.Add(tick.gameObject);
                if (!major) continue;
                var t = Instantiate(NumberPrefab, Dial, false);
                t.rectTransform.anchoredPosition = dir * NumberRadius;
                t.rectTransform.localRotation = Quaternion.Euler(0, 0, rot);
                t.text = n.ToString();
                t.transform.SetAsFirstSibling();
                m_Marks.Add(t.gameObject);
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Points.Clear();
        }
    }
}
