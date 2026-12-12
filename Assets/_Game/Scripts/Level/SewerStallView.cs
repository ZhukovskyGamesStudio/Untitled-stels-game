using System.Collections.Generic;
using Stealth.Game;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A stall of the camp's barracks in a sewer under a house (prefab Level/Sewer/Stall, put by <see cref="SewerLocation"/>
    /// where <see cref="SewerPlan.Stall"/> says, its back to the hall's wall, +Z into the hall; M10): a counter of crates
    /// under a tarp, its keeper behind it and what the kind of stall shows. Whether it stands and of which kind follows the
    /// host's camp (<see cref="MetaRules.StallHere"/>: hidden with none), every frame like the camp; the draftsman lays its
    /// two blueprints on the counter, the collector waits for a coloured thing in a player's hand. One deal: then the offers
    /// go (<see cref="OpenKeys.Stall"/>), the keeper stays. The server finds it by its sewer's depth (<see cref="Of"/>).
    /// </summary>
    public class SewerStallView : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static MetaProgress Camp => Run.Camp;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        /// <summary>Every stall standing now.</summary>
        static readonly List<SewerStallView> s_All = new();
        public static readonly Registry<SewerStallView> All = new(s_All);

        [Tooltip("Everything that shows when a stall stands here (the counter, the tarp, the light); hidden with none.")]
        public GameObject Body;
        [Tooltip("What each kind of stall shows besides (SewerStall's order: draftsman, collector, stranger).")]
        [SerializeField] internal GameObject[] Kinds = System.Array.Empty<GameObject>();
        [Tooltip("The offers on the counter, in SewerStallRules' slots: the draftsman's two blueprints, the collector's trade, the stranger.")]
        [SerializeField] internal SewerStallOffer[] Offers = System.Array.Empty<SewerStallOffer>();
        [Tooltip("Where the keeper stands, behind the counter (its face +Z).")]
        [SerializeField] internal Transform KeeperSpot;
        [Tooltip("A person living down here (Level/Sewer/Camp/CampPerson).")]
        [SerializeField] internal Resident Person;
        [Tooltip("The items' models and pictures (Data/ItemVisuals): the draftsman's blueprints lie on the counter as they do in a house.")]
        public ItemVisuals Visuals;

        int m_RunSeed, m_Depth = -1;
        float m_Roll, m_Pick;
        int m_Kind = -2, m_Recipes = -1;
        bool m_Used;
        Resident m_Keeper;
        readonly GameObject[] m_Sheets = new GameObject[2];

        /// <summary>The sewer's depth (its house's index) this stall is in.</summary>
        public int Depth => m_Depth;

        /// <summary>The kind of stall standing now (-1: none), from the host's camp.</summary>
        public int Kind => InRun ? MetaRules.StallHere(m_Roll, m_Pick, Camp, GameManager.CampRules) : -1;

        /// <summary>Sets the stall up in the sewer under house <paramref name="depth"/> of run <paramref name="runSeed"/>, with the plan's rolls.</summary>
        public void Setup(int runSeed, int depth, float roll, float pick)
        {
            m_RunSeed = runSeed;
            m_Depth = depth;
            m_Roll = roll;
            m_Pick = pick;
            m_Kind = -2;
            for (int slot = 0; slot < Offers.Length; slot++)
                if (Offers[slot] != null) Offers[slot].Configure(SewerStallRules.Index(depth, slot));
            Refresh();
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>The stall in the sewer under house <paramref name="depth"/>, or null.</summary>
        public static SewerStallView Of(int depth)
        {
            foreach (var v in All) if (v != null && v.m_Depth == depth) return v;
            return null;
        }

        /// <summary>The recipe on the draftsman's offer <paramref name="slot"/> (-1: none).</summary>
        public int Offer(int slot) => SewerStallRules.Offer(m_RunSeed, m_Depth, CraftBook.Current.Recipes.Count, slot);

        /// <summary>Where the collector puts down what it gives (world), the <paramref name="i"/>-th thing.</summary>
        public Vector3 GivePoint(int i) =>
            Offers.Length > SewerStallRules.Collector && Offers[SewerStallRules.Collector] != null
                ? Offers[SewerStallRules.Collector].transform.position + transform.right * (i - 0.5f) * 0.5f + Vector3.up * 0.3f
                : transform.position + transform.forward * 2f + Vector3.up * 1f;

        void Update() => Refresh();

        void Refresh()
        {
            if (m_Depth < 0) return;
            int kind = Kind;
            bool used = World.IsOpened(OpenKeys.Stall(m_Depth));
            int recipes = CraftBook.Current.Recipes.Count;
            if (kind == m_Kind && used == m_Used && recipes == m_Recipes) return;
            bool kindChanged = kind != m_Kind;
            m_Kind = kind;
            m_Used = used;
            m_Recipes = recipes;
            if (Body != null) Body.SetActive(kind >= 0);
            for (int i = 0; i < Kinds.Length; i++)
                if (Kinds[i] != null) Kinds[i].SetActive(i == kind);
            for (int slot = 0; slot < Offers.Length; slot++)
                if (Offers[slot] != null) Offers[slot].gameObject.SetActive(kind >= 0 && !used && SewerStallRules.Belongs((SewerStall)kind, slot));
            if (kind >= 0 && kindChanged && Person != null && KeeperSpot != null)
            {
                if (m_Keeper == null)
                {
                    m_Keeper = Instantiate(Person, KeeperSpot);
                    m_Keeper.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                }
                m_Keeper.Dress(SewerStallRules.KeeperLook((SewerStall)kind), (int)kind);
            }
            ShowBlueprints(kind == (int)SewerStall.Draftsman && !used);
        }

        /// <summary>The draftsman's two blueprints lying on the counter, drawn as in a house (their recipe on the sheet).</summary>
        void ShowBlueprints(bool show)
        {
            for (int i = 0; i < m_Sheets.Length; i++)
            {
                if (m_Sheets[i] != null) { Destroy(m_Sheets[i]); m_Sheets[i] = null; }
                if (!show || Visuals == null || Visuals.Models == null || ItemCatalog.Blueprint >= Visuals.Models.Length) continue;
                var model = Visuals.Models[ItemCatalog.Blueprint];
                var spot = i < Offers.Length ? Offers[i] : null;
                int recipe = Offer(i);
                if (model == null || spot == null || recipe < 0) continue;
                var go = Instantiate(model, spot.transform);
                go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
                if (go.TryGetComponent(out BlueprintSheet sheet))
                    sheet.Show(recipe, Visuals.Icons, InRun && BenchRules.IsKnown(View.KnownRecipes, recipe));
                VisualStyles.Dress(go);
                m_Sheets[i] = go;
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
        }
    }
}
