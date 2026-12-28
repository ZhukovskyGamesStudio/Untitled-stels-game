using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// A camp stand's sheet, open (E at a built crew room's rig or Supplies (the dispenser): <see cref="PlayerController.AtCamp"/>): a card per
    /// class, start item or radio (<see cref="CampPickCardView"/>) — the ones the building's level has opened with their picture and
    /// name, the rest as question marks (Docs/Metaprogression.md: what comes next is a riddle). A click picks it (again:
    /// takes nothing, but a radio stays), the server checks (<see cref="PlayerController.RequestCampPick"/>); the tick shows the pick the server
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
        [Tooltip("The line under the cards: the fault of the radio pointed at or picked (hidden at the other stands).")]
        [SerializeField] internal Text Effect;
        [SerializeField] internal Button Close;
        [Tooltip("The things' pictures (Data/ItemVisuals Icons).")]
        public ItemVisuals Visuals;
        [Tooltip("The radios' pictures, one per RadioKind.")]
        [SerializeField] internal Sprite[] RadioIcons = System.Array.Empty<Sprite>();

        bool m_Wired;
        // the sheet's words, made again only when the stand, the card's thing or the language changes
        readonly LabelCache m_Title = new();
        LabelCache[] m_Names = System.Array.Empty<LabelCache>();
        readonly LabelCache m_Effect = new();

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

        /// <summary>The shape a card pictures (−1: none): the thing picked, or what a stall deals in.</summary>
        static int Shape(CampBuilding building, int k) => building switch
        {
            CampBuilding.Barracks => StallPicture((SewerStall)k),
            CampBuilding.Hr => ItemCatalog.ClassTools[k],
            CampBuilding.Storehouse => ItemCatalog.StartItems[k],
            _ => -1,
        };

        static string NameOf(CampBuilding building, int k) => Loc.T(building switch
        {
            CampBuilding.Barracks => MetaRules.StallKey((SewerStall)k),
            CampBuilding.Hr => $"start.class.{k}",
            CampBuilding.Radio => Audio.RadioRules.NameKey((Audio.RadioKind)k),
            _ => ItemCatalog.NameKey(ItemCatalog.StartItems[k]),
        });

        Sprite Picture(CampBuilding building, int k)
        {
            if (building == CampBuilding.Radio) return k < RadioIcons.Length ? RadioIcons[k] : null;
            int shape = Shape(building, k);
            return shape >= 0 && Visuals != null && Visuals.Icons != null && shape < Visuals.Icons.Length ? Visuals.Icons[shape] : null;
        }

        /// <summary>The card under the cursor, −1 for none.</summary>
        int PointedAt(int count)
        {
            if (!Controls.HasPointer) return -1;
            for (int k = 0; k < Cards.Length && k < count; k++)
                if (Cards[k] != null && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)Cards[k].transform, Controls.PointerPosition, null)) return k;
            return -1;
        }

        static void Pick(int k)
        {
            var me = LocalPlayer;
            if (me == null || me.AtCamp == null) return;
            me.CampStands.RequestCampPick(me.AtCamp.Building, k);
            Audio.Sfx.Ui(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Pickup : null, 0.6f, Audio.Sfx.Group.Items);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CampPickScreen.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var me = LocalPlayer;
            bool on = InRun && me != null && me.AtCamp != null && !GameMenu.IsOpen;
            Ui.Show(Root, on);
            if (!on) return;
            Wire();
            var building = me.AtCamp.Building;
            Ui.Set(Title, m_Title.Track((long)building) ? m_Title.Keep(Loc.T(CampStand.NameKey(building))) : m_Title.Text, UiPalette.Etch);
            // the barracks: the kinds of stall they have opened in the sewers, to see (nothing to pick)
            bool stalls = building == CampBuilding.Barracks;
            int count = stalls ? MetaRules.StallKinds : MetaRules.PickCount(building), mine = me.CampStands.PickOf(building);
            // the radios: under the cards, what is wrong with the one pointed at, else with the picked one
            bool radios = building == CampBuilding.Radio;
            Ui.Show(Effect, radios);
            if (radios && Effect != null)
            {
                int told = PointedAt(count);
                if (told < 0 || !MetaRules.PickOpen(building, told, Camp, GameManager.CampRules)) told = mine;
                Ui.Set(Effect, m_Effect.Track(told) ? m_Effect.Keep(Loc.T(Audio.RadioRules.EffectKey((Audio.RadioKind)told))) : m_Effect.Text, UiPalette.EtchSoft);
            }
            if (m_Names.Length != Cards.Length)
            {
                m_Names = new LabelCache[Cards.Length];
                for (int i = 0; i < m_Names.Length; i++) m_Names[i] = new LabelCache();
            }
            for (int k = 0; k < Cards.Length; k++)
            {
                var v = Cards[k];
                if (v == null) continue;
                Ui.Show(v, k < count);
                if (k >= count) continue;
                bool open = stalls ? MetaRules.StallOpen((SewerStall)k, Camp, GameManager.CampRules) : MetaRules.PickOpen(building, k, Camp, GameManager.CampRules);
                var sprite = open ? Picture(building, k) : null;
                Ui.Show(v.Icon, sprite != null);
                if (sprite != null && v.Icon.sprite != sprite) v.Icon.sprite = sprite;
                Ui.Show(v.Unknown, !open);
                Ui.Show(v.Name, open);
                if (open)
                {
                    var name = m_Names[k];
                    Ui.Set(v.Name, !name.Track((long)building) ? name.Text : name.Keep(NameOf(building, k)), UiPalette.Etch);
                }
                bool picked = !stalls && open && k == mine;
                Ui.Show(v.Picked, picked);
                if (v.PickedStamp != null && v.PickedStamp.activeSelf != picked) v.PickedStamp.SetActive(picked);
                if (v.Plate != null) v.Plate.color = picked ? UiPalette.PickedSteel : open ? Color.white : UiPalette.ClosedSteel;
                if (v.Button != null) v.Button.interactable = open && !stalls;
            }
        }
    }
}
