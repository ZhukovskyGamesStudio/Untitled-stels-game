using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A camp stand's sheet, open (E at a built HR tent or food storehouse: <see cref="PlayerController.AtCamp"/>): a card per
    /// class or start item (<see cref="CampPickCardView"/>) — the ones the building's level has opened with their picture and
    /// name, the rest as question marks (Docs/Metaprogression.md: what comes next is a riddle). A click picks it (again:
    /// takes nothing), the server checks (<see cref="PlayerController.RequestCampPick"/>); the tick shows the pick the server
    /// holds. Everything is pre-built in the prefab: this fills it.
    /// </summary>
    public class CampPickScreen : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static bool InRun => Run.Active;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [SerializeField] internal GameObject Root;
        [SerializeField] internal Text Title;
        [Tooltip("As many cards as the most things a stand picks from (the start items).")]
        [SerializeField] internal CampPickCardView[] Cards;
        [SerializeField] internal Button Close;
        [Tooltip("The things' pictures (Data/ItemVisuals Icons).")]
        public ItemVisuals Visuals;

        bool m_Wired;

        void Wire()
        {
            if (m_Wired) return;
            m_Wired = true;
            for (int i = 0; i < Cards.Length; i++)
            {
                int k = i;
                if (Cards[i] != null && Cards[i].Button != null) Cards[i].Button.onClick.AddListener(() => Pick(k));
            }
            if (Close != null) Close.onClick.AddListener(() => LocalPlayer?.CampStands.CloseCamp());
        }

        /// <summary>The picture of a stall's card: what it deals in (the stranger has nothing yet: no picture).</summary>
        static int StallPicture(SewerStall stall) => stall switch
        {
            SewerStall.Draftsman => ItemCatalog.Blueprint,
            SewerStall.Collector => ItemCatalog.Diamond,
            _ => -1,
        };

        static void Pick(int k)
        {
            var me = LocalPlayer;
            if (me == null || me.AtCamp == null) return;
            me.CampStands.RequestCampPick(me.AtCamp.Building, k);
            Audio.Sfx.Ui(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Pickup : null, 0.6f, Audio.Sfx.Group.Items);
        }

        void Update()
        {
            var me = LocalPlayer;
            bool on = InRun && me != null && me.AtCamp != null && !GameMenu.IsOpen;
            Ui.Show(Root, on);
            if (!on) return;
            Wire();
            var building = me.AtCamp.Building;
            Ui.Set(Title, Loc.T(CampStand.NameKey(building)), UiPalette.Ink);
            // the barracks: the kinds of stall they have opened in the sewers, to see (nothing to pick)
            bool stalls = building == CampBuilding.Barracks;
            int count = stalls ? MetaRules.StallKinds : MetaRules.PickCount(building), mine = me.CampStands.PickOf(building);
            for (int k = 0; k < Cards.Length; k++)
            {
                var v = Cards[k];
                if (v == null) continue;
                Ui.Show(v, k < count);
                if (k >= count) continue;
                bool open = stalls ? MetaRules.StallOpen((SewerStall)k, Camp, GameManager.CampRules) : MetaRules.PickOpen(building, k, Camp, GameManager.CampRules);
                int shape = stalls ? StallPicture((SewerStall)k) : building == CampBuilding.Hr ? ItemCatalog.ClassTools[k] : ItemCatalog.StartItems[k];
                var sprite = open && shape >= 0 && Visuals != null && Visuals.Icons != null && shape < Visuals.Icons.Length ? Visuals.Icons[shape] : null;
                Ui.Show(v.Icon, sprite != null);
                if (sprite != null && v.Icon.sprite != sprite) v.Icon.sprite = sprite;
                Ui.Show(v.Unknown, !open);
                Ui.Show(v.Name, open);
                if (open) Ui.Set(v.Name, stalls ? Loc.T(MetaRules.StallKey((SewerStall)k)) : building == CampBuilding.Hr ? Loc.T($"start.class.{k}") : Loc.T(ItemCatalog.NameKey((byte)shape)), UiPalette.Ink);
                bool picked = !stalls && open && k == mine;
                Ui.Show(v.Picked, picked);
                if (v.PickedStamp != null && v.PickedStamp.activeSelf != picked) v.PickedStamp.SetActive(picked);
                if (v.Paper != null) v.Paper.color = picked ? UiPalette.NoteYellow : open ? UiPalette.Paper : UiPalette.PaperShade;
                if (v.Button != null) v.Button.interactable = open && !stalls;
            }
        }
    }
}
