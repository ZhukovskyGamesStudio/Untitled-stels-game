using Stealth.Game;
using Stealth.Level;

namespace Stealth.Player
{
    /// <summary>
    /// The camp's stands, the owner's side (Docs/Metaprogression.md, M4): E at a built HR tent or food storehouse opens its
    /// sheet here (UI.CampPickScreen) — the classes or the start items, the closed ones as question marks; a pick goes to
    /// the server (<see cref="IPlayerLink.SendLoadout"/>), which checks it (<see cref="GameManager.CampPickAllowed"/>). The
    /// picks stay with the player; the server puts them into the backpack when the car leaves the camp.
    /// </summary>
    public partial class PlayerController
    {
        /// <summary>Owner: the stand whose sheet is open (null: none). The cursor is free, the player stands.</summary>
        public CampStand AtCamp { get; private set; }
        bool m_CampOpenedNow;

        /// <summary>Owner: E at a stand — its sheet opens.</summary>
        void OpenCamp(CampStand stand) => AtCamp = stand;

        /// <summary>Owner, every frame: the sheet closes on E or Tab again, the menu, a fall, a seat, or walking away from the stand.</summary>
        void UpdateCamp(bool menu)
        {
            if (AtCamp == null) { m_CampOpenedNow = false; AtCamp = null; return; }
            var gm = GameManager.Instance;
            bool shut = menu || Downed || gm == null || !gm.InCamp || SeatIndex >= 0
                        || !ServerReach.WithinFlat(transform.position, AtCamp.Point, AtCamp.Reach + 0.6f);
            // (the press that opened it is not the press that shuts it)
            bool pressed = Controls.Pressed(GameAction.Interact);
            if (m_CampOpenedNow && (pressed || Controls.Pressed(GameAction.Hands))) shut = true;
            m_CampOpenedNow = true;
            if (!shut) return;
            CloseCamp();
            if (pressed) m_UseWaitRelease = true; // (the press that shut it does not open it again)
        }

        /// <summary>Owner: the sheet's own close button, or the stand is gone.</summary>
        public void CloseCamp()
        {
            AtCamp = null;
            m_CampOpenedNow = false;
        }

        /// <summary>The pick of <paramref name="building"/>'s kind this player has (a class at the HR tent, a start item at the storehouse).</summary>
        public int PickOf(CampBuilding building) => building == CampBuilding.Hr ? LoadoutClass : building == CampBuilding.Storehouse ? LoadoutItem : MetaRules.NoPick;

        /// <summary>Owner: pick <paramref name="pick"/> at the open stand (<see cref="MetaRules.NoPick"/>, or the one picked again: take nothing).</summary>
        public void RequestCampPick(CampBuilding building, int pick)
        {
            if (pick == PickOf(building)) pick = MetaRules.NoPick;
            int cls = building == CampBuilding.Hr ? pick : LoadoutClass;
            int item = building == CampBuilding.Storehouse ? pick : LoadoutItem;
            Link.SendLoadout((byte)MetaRules.PackPick(cls), (byte)MetaRules.PackPick(item), false);
        }
    }
}
