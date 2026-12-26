using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// What a rigged human wears, slot by slot (<see cref="WardrobeRules.Slots"/>): the person's own outfit comes in their
    /// model (renderers named "&lt;part&gt;.&lt;slot&gt;"), any other item is a <see cref="WearPiece"/> made for their build
    /// (a <see cref="WearItem"/> of the wardrobe, held while worn), instantiated under the model and bound to its skeleton by
    /// the bones' names. Swap an item with <see cref="Wear"/>,
    /// dress a whole outfit with <see cref="Dress"/>; <see cref="Changed"/> tells the owner to paint the new parts.
    /// </summary>
    public class HumanWardrobe : MonoBehaviour
    {
        [Tooltip("The person whose build this is (backend, qa, sysadmin, designer): items made for them fit")]
        [SerializeField] internal string Who;
        [Tooltip("The model: its skeleton and the renderers of the person's own outfit")]
        [SerializeField] internal Transform Model;
        [Tooltip("The person's own items, slot by slot, and their renderers in the model")]
        [SerializeField] internal Worn[] Own = new Worn[0];

        /// <summary>An item of the person's own outfit: its slot, its name, its renderers.</summary>
        [System.Serializable]
        public class Worn
        {
            public string Slot, Item;
            [SerializeField] internal Renderer[] Renderers = new Renderer[0];
        }

        /// <summary>The wardrobe changed: new renderers to colour, shadow and dress.</summary>
        public event System.Action Changed;

        /// <summary>How a hairstyle's one cut for any of the hats is named, after the style.</summary>
        public const string AnyHat = "@hat";

        readonly Dictionary<string, (WearItem item, WearPiece piece)> m_Swapped = new();
        readonly HashSet<string> m_Bare = new();

        /// <summary>The item worn in a slot (null: none).</summary>
        public string ItemIn(string slot)
        {
            if (m_Bare.Contains(slot)) return null;
            if (m_Swapped.TryGetValue(slot, out var worn) && worn.piece != null) return worn.item.Item;
            return Own.FirstOrDefault(w => w.Slot == slot)?.Item;
        }

        /// <summary>Wears an item made for this person in its slot instead of what was there.</summary>
        public void Wear(WearItem item)
        {
            if (item == null) return;
            if (item.Who != Who) Debug.LogWarning($"[Wardrobe] {item.Item} is made for {item.Who}, worn by {Who}: it will not fit");
            var prefab = item.Take();                                        // (before the old one goes: the same item again is not loaded anew)
            if (prefab == null) { Debug.LogError($"[Wardrobe] {item.Item} could not be loaded: what was worn stays"); return; }
            Clear(item.Slot);
            ShowOwn(item.Slot, false);
            var piece = Instantiate(prefab, Model != null ? Model : transform);
            piece.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            piece.transform.localScale = Vector3.one;
            int missing = piece.Bind(Model != null ? Model : transform);
            if (missing > 0) Debug.LogWarning($"[Wardrobe] {item.Item}: {missing} bones not found on {Who}");
            m_Swapped[item.Slot] = (item, piece);
            m_Bare.Remove(item.Slot);
            Changed?.Invoke();
        }

        /// <summary>Wears the person's own item of the slot again.</summary>
        public void WearOwn(string slot)
        {
            Clear(slot);
            ShowOwn(slot, true);
            m_Bare.Remove(slot);
            Changed?.Invoke();
        }

        /// <summary>Leaves the slot bare.</summary>
        public void TakeOff(string slot)
        {
            Clear(slot);
            ShowOwn(slot, false);
            m_Bare.Add(slot);
            Changed?.Invoke();
        }

        /// <summary>
        /// The character editor's hairstyle (<see cref="HumanLookRules.HairItem"/>; null — the person's own) out of
        /// <paramref name="library"/>. Under a hat the style's own file for it ("&lt;hair&gt;@&lt;hat&gt;"), else its one
        /// for any of the hats ("&lt;hair&gt;@hat"): the hair pressed flat where the hat is (human_pilot/under.py) — a
        /// whole hairstyle would show through it. Call again after the hat changes.
        /// </summary>
        public void WearHair(string item, IEnumerable<WearItem> library)
        {
            const string hair = "hair", head = "head";
            string own = Own.FirstOrDefault(w => w.Slot == hair)?.Item;
            string want = item ?? own;
            if (want == null) return;
            var mine = (library ?? Enumerable.Empty<WearItem>()).Where(p => p != null && p.Who == Who).ToList();
            string hat = ItemIn(head);
            var cut = hat != null ? mine.FirstOrDefault(p => p.Item == want + "@" + hat) : null;
            // (what else is worn on the head, headphones or a torch, lies over the whole hairstyle: no hair is cut for it)
            if (cut == null && hat != null && mine.Any(p => p.Slot == hair && p.Item.EndsWith("@" + hat)))
                cut = mine.FirstOrDefault(p => p.Item == want + AnyHat);
            string target = cut != null ? cut.Item : want;
            if (ItemIn(hair) == target) return;
            if (cut != null) Wear(cut);
            else if (want == own) WearOwn(hair);
            else if (mine.FirstOrDefault(p => p.Item == want) is { } piece) Wear(piece);
        }

        /// <summary>The hairstyle worn, whatever hat it is cut for ("bun@beret" → "bun"; null: none).</summary>
        public string HairStyle => ItemIn("hair") is { } h ? h.Split('@')[0] : null;

        /// <summary>
        /// Dresses an outfit — item names, a slot each; a slot not named is left bare — out of <paramref name="library"/>
        /// (items made for every person; this one's are taken). <paramref name="hairstyle"/> (null: the outfit's) goes on
        /// last, cut for the outfit's hat: the outfit's own hair is not loaded for nothing. An empty outfit keeps what is worn.
        /// </summary>
        public void Dress(IReadOnlyList<string> outfit, IEnumerable<WearItem> library, string hairstyle = null)
        {
            if (outfit == null || outfit.Count == 0)
            {
                if (hairstyle != null) WearHair(hairstyle, library);
                return;
            }
            var mine = (library ?? Enumerable.Empty<WearItem>()).Where(p => p != null && p.Who == Who).ToDictionary(p => p.Item, p => p);
            var own = Own.Where(w => w.Slot != null).ToDictionary(w => w.Slot, w => w.Item);
            string SlotOf(string item) => mine.TryGetValue(item, out var p) ? p.Slot : Own.FirstOrDefault(w => w.Item == item)?.Slot;
            string hair = hairstyle;
            foreach (var (slot, (action, item)) in WardrobeRules.Plan(own, outfit, SlotOf))
            {
                if (slot == "hair" && (hair ??= item) != null) continue;
                if (action == WearAction.Own) { if (ItemIn(slot) != item || m_Swapped.ContainsKey(slot)) WearOwn(slot); }
                else if (action == WearAction.Bare) { if (ItemIn(slot) != null) TakeOff(slot); }
                else if (ItemIn(slot) != item) Wear(mine[item]);
            }
            if (hair != null) WearHair(hair, library);
        }

        void Clear(string slot)
        {
            if (!m_Swapped.TryGetValue(slot, out var worn)) return;
            m_Swapped.Remove(slot);
            if (worn.piece != null)
            {
                if (Application.isPlaying) Destroy(worn.piece.gameObject);
                else DestroyImmediate(worn.piece.gameObject);
            }
            worn.item.GiveBack();
        }

        void OnDestroy()
        {
            foreach (var (item, _) in m_Swapped.Values) item.GiveBack();
            m_Swapped.Clear();
        }

        void ShowOwn(string slot, bool shown)
        {
            foreach (var w in Own)
                if (w.Slot == slot)
                    foreach (var r in w.Renderers)
                        if (r != null) r.gameObject.SetActive(shown);
        }
    }
}
