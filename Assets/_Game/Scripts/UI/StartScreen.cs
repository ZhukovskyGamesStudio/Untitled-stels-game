using Stealth.Game;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The camp's start screen (prefab UI/HUD, outside its content): while the local player is <see cref="PlayerController.Choosing"/>
    /// (just joined the camp) they sit on their seat round the common room's rug (<see cref="PickingRules"/>), pick which of their saved
    /// characters they come as (the arrows on their card, or ←/→) and go into the camp (the button, Space or Enter). Teammates
    /// choosing at the same moment stand on their spots with a card of their own; nobody waits for anybody. Everything is
    /// pre-built in the prefab; this only places, fills and wires it.
    /// </summary>
    public class StartScreen : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [SerializeField] internal GameObject Root;
        [SerializeField] internal RectTransform Canvas;
        [SerializeField] internal StartSlotView[] Slots;
        [SerializeField] internal Button DoneButton;

        bool m_Wired;

        void Wire()
        {
            if (m_Wired) return;
            m_Wired = true;
            foreach (var slot in Slots)
            {
                if (slot.LookPrev != null) slot.LookPrev.onClick.AddListener(() => ChangeLook(-1));
                if (slot.LookNext != null) slot.LookNext.onClick.AddListener(() => ChangeLook(1));
            }
            if (DoneButton != null) DoneButton.onClick.AddListener(Done);
        }

        /// <summary>The previous / next saved character (the figure changes at once, for everyone).</summary>
        static void ChangeLook(int by)
        {
            var me = LocalPlayer;
            if (me == null || !me.Choosing) return;
            s_CharactersAt = -1f;
            if (me.BodyView.StepOwnCharacter(by)) Audio.Sfx.Ui(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Pickup : null, 0.6f, Audio.Sfx.Group.Items);
        }

        static void Done() => LocalPlayer?.Loadout.FinishChoosing();

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("StartScreen.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var me = LocalPlayer;
            bool on = InRun && me != null && me.Choosing && !GameMenu.IsOpen;
            Ui.Show(Root, on);
            if (!on) return;
            Wire();
            Keys();
            var cam = me.Camera;
            var size = Canvas.rect.size;
            foreach (var slot in Slots) Ui.Show(slot, false);
            foreach (var p in PlayerController.All)
            {
                if (!p.IsSpawned || !p.Choosing) continue;
                int s = PlayerLooks.SlotOf(p.ClientId);
                if (s < 0 || s >= Slots.Length) continue;
                var view = Slots[s];
                Ui.Show(view, true);
                // under the figure's feet
                if (cam != null)
                {
                    var vp = cam.WorldToViewportPoint(p.transform.position);
                    // (kept whole on the screen: on a narrow screen the figures at the ends stand near its edges)
                    var half = view.Rect.rect.size;
                    if (vp.z > 0f) view.Rect.anchoredPosition = UiMath.KeepOnScreen(new Vector2(vp.x * size.x, vp.y * size.y), size,
                        new Vector2(half.x * 0.5f, half.y), new Vector2(half.x * 0.5f, 0f), 8f);
                }
                Fill(view, p, p == me);
            }
        }

        static void Fill(StartSlotView v, PlayerController p, bool mine)
        {
            var team = PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.ClientId));
            Ui.Set(v.Name, p.Nick, UiPalette.EtchOf(team));
            // the look: only on the local player's own card (the characters' names are their own, not on the wire)
            bool look = mine && v.LookName != null;
            Ui.Show(v.LookName, look);
            if (look) Ui.Set(v.LookName, CharacterName(), UiPalette.Amber);
            bool arrows = look && s_Characters > 1;
            Ui.Show(v.LookPrev, arrows);
            Ui.Show(v.LookNext, arrows);
            Ui.Show(v.Status, !mine);
            if (!mine) Ui.Set(v.Status, Loc.T("start.choosing"), UiPalette.EtchFaint);
        }

        static int s_Characters;
        static float s_CharactersAt = -1f;
        static string s_CharacterName = "";

        /// <summary>The name of the character the local player comes as ("Character N" when unnamed; the slot's person when none is saved).</summary>
        static string CharacterName()
        {
            if (Time.unscaledTime - s_CharactersAt > 0.5f || s_CharactersAt < 0f)
            {
                var roster = HumanLookPrefs.LoadRoster();
                s_Characters = roster.Count;
                s_CharactersAt = Time.unscaledTime;
                int at = roster.Current;
                s_CharacterName = at < 0 ? Loc.T("start.look_none")
                    : !string.IsNullOrEmpty(roster.Characters[at].Name) ? roster.Characters[at].Name : Loc.F("look.char_n", at + 1);
            }
            return s_CharacterName;
        }

        /// <summary>The keys: ←/→ the character, Space or Enter — into the camp.</summary>
        static void Keys()
        {
            if (Controls.KeyPressed(UnityEngine.InputSystem.Key.LeftArrow)) ChangeLook(-1);
            if (Controls.KeyPressed(UnityEngine.InputSystem.Key.RightArrow)) ChangeLook(1);
            if (Controls.KeyPressed(UnityEngine.InputSystem.Key.Space) || Controls.KeyPressed(UnityEngine.InputSystem.Key.Enter)) Done();
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Characters = default;
            s_CharactersAt = -1f;
            s_CharacterName = "";
        }
    }
}
