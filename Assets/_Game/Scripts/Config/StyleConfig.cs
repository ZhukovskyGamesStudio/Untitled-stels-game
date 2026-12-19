using System;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Stealth.Configs
{
    /// <summary>
    /// The visual styles to choose from (Data/Styles/Styles.asset) and the materials of the world sorted by kind, so that a
    /// style can recolour them. The material lists are filled by the asset builder from the material folders. The house
    /// kinds' looks and the model families are loadable (P27 step 4): a house loads its own look and the families it is
    /// furnished with (<see cref="LoadSteps"/>), the rest stays on the disk.
    /// </summary>
    public class StyleConfig : ScriptableObject
    {
        [Tooltip("The styles, in the order the F8 picker lists them")]
        [SerializeField] internal VisualStyle[] Styles = new VisualStyle[0];
        [Tooltip("The look of the game: applied when the game starts (none = the plain look). the F8 picker and -style still switch it")]
        [SerializeField] internal VisualStyle Default;

        [Tooltip("How each kind of house differs from the style (Data/Styles/Houses; index = HouseKind): loaded with a house of that kind")]
        [SerializeField] internal Loadable<HouseLook>[] Houses = new Loadable<HouseLook>[0];

        [Tooltip("What each family of models brings (Data/Styles/Families/<family>.asset; index = ModelFamily, None empty): loaded while a house or the style shows it")]
        [SerializeField] internal Loadable<FamilyContent>[] Families = new Loadable<FamilyContent>[0];

        /// <summary>The look of a kind of house, or null (loaded on demand when the house's list missed it).</summary>
        public HouseLook LookOf(Stealth.Level.HouseKind kind) => Resolve(At(Houses, (int)kind), "the look of " + kind);

        /// <summary>What a family of models brings, or null (None, or none made; loaded on demand when nothing loaded it).</summary>
        public FamilyContent FamilyOf(ModelFamily family) => family == ModelFamily.None ? null : Resolve(At(Families, (int)family), "the family " + family);

        /// <summary>Every family's content, each loaded (tools and tests: the game loads only those on screen).</summary>
        public IEnumerable<FamilyContent> AllFamilies()
        {
            foreach (ModelFamily f in Enum.GetValues(typeof(ModelFamily)))
            {
                var c = FamilyOf(f);
                if (c != null) yield return c;
            }
        }

        /// <summary>Every house kind's look, each loaded (tools and tests: the game loads the one of the house standing).</summary>
        public IEnumerable<HouseLook> AllLooks()
        {
            foreach (Stealth.Level.HouseKind k in Enum.GetValues(typeof(Stealth.Level.HouseKind)))
            {
                var look = LookOf(k);
                if (look != null) yield return look;
            }
        }

        [Header("Materials by kind (filled by the asset builder)")]
        [SerializeField] internal Material[] Building = new Material[0];
        [SerializeField] internal Material[] Furniture = new Material[0];
        [SerializeField] internal Material[] Robots = new Material[0];
        [SerializeField] internal Material[] Players = new Material[0];
        [SerializeField] internal Material[] Loot = new Material[0];

        [Header("Geometry (filled by the asset builder)")]
        [Tooltip("The plain architecture kit (a family's own is in its FamilyContent)")]
        [SerializeField] internal StyleKit Kit;
        [Tooltip("Models designed for one style (Art/Models/Styles/PerStyle/<style>, Styles/Players)")]
        [SerializeField] internal StyleMeshes[] StyleModels = new StyleMeshes[0];
        [Tooltip("The models' own baked maps (rounded edges, detail, occlusion): whatever mesh a part shows is told its slice of them.")]
        [SerializeField] internal Stealth.Level.ShapeLibrary Shapes;
        [Tooltip("Draws a merged mesh of the house (style architecture, furniture): MeshFilter + MeshRenderer, nothing else")]
        [SerializeField] internal GameObject Batch;
        [Tooltip("Draws the merged houses' shadow meshes (MeshBatcher.BakeShadows): a plain solid material, both faces; null = every merged mesh casts its own shadows, a draw per material")]
        [SerializeField] internal Material ShadowCaster;
        [Tooltip("The same casting by both faces (what casts TwoSided: walls of a single quad)")]
        [SerializeField] internal Material ShadowCasterTwoSided;
        [Tooltip("The players as rigged humans, one per department (PlayerLooks.Department; Tools/Blender/human.py): shown in every style that has no rigged human of its own (StyleGeometry.PlayerRig)")]
        [SerializeField] internal GameObject[] PlayerHumans = new GameObject[0];
        [Tooltip("Items the rigged humans can wear (Prefabs/Player/Wear/<who>/<item>, Tools/Blender/human.py item=…): every item made for every person's build; the hairstyles are loaded while worn")]
        [SerializeField] internal Stealth.Player.WearItem[] Wardrobe = new Stealth.Player.WearItem[0];
        [Tooltip("What each department's person wears (PlayerLooks.Department order): the character editor's template outfits — a character's untouched slot wears its template's item (HumanLookRules.Outfit); item names, a slot each")]
        [SerializeField] internal HumanOutfit[] PlayerOutfits = new HumanOutfit[0];

        /// <summary>The outfit of a department (empty: the person's own).</summary>
        public string[] OutfitFor(int department) =>
            PlayerOutfits != null && department >= 0 && department < PlayerOutfits.Length && PlayerOutfits[department] != null
                ? PlayerOutfits[department].Items : System.Array.Empty<string>();

        /// <summary>The architecture kit of a family (its own, else the plain one).</summary>
        public StyleKit KitFor(ModelFamily family)
        {
            var own = FamilyOf(family);
            return own != null && own.Kit != null ? own.Kit : Kit;
        }

        // ------------------------------------------------------------------ loading per house (P27 step 4)

        /// <summary>A loadable held by this config while playing, and how to tell it is still loading.</summary>
        sealed class Held
        {
            public Action Release { get; init; }
            public Func<bool> Loading { get; init; }
        }

        [NonSerialized] readonly Dictionary<object, Held> m_Held = new();
        [NonSerialized] readonly HashSet<object> m_Wanted = new();
        [NonSerialized] readonly HashSet<object> m_Warned = new();
        [NonSerialized] readonly HashSet<object> m_Kept = new();

        static Loadable<T> At<T>(Loadable<T>[] list, int i) where T : Object => list != null && i >= 0 && i < list.Length ? list[i] : null;

        static bool Set<T>(Loadable<T> l) where T : Object => l != null && l.LoadableObjectId.IsValid;

        /// <summary>
        /// The target of a loadable: at once if loaded; else (outside play mode — tools, tests — on demand; playing, a piece
        /// the house's list missed) loaded now — never a hole — and, playing, said once, so the list can be put right.
        /// </summary>
        T Resolve<T>(Loadable<T> l, string what) where T : Object
        {
            if (!Set(l)) return null;
            if (l.Status == LoadableStatus.Loaded && l.Target != null) return l.Target;
            if (Application.isPlaying)
            {
                if (m_Warned.Add(l)) Debug.LogWarning($"[Content] {what} was not loaded with the house ({l.Status}): loaded now");
                Hold(l);
                m_Wanted.Add(l);
            }
            return l.Load();
        }

        /// <summary>A scan or another whole-model replacement: its prefab (loaded with the house that places it).</summary>
        public GameObject PrefabOf(PropReplacement p) => p == null ? null : Resolve(p.Prefab, "the replacement of " + (p.Key != null ? p.Key.name : "?"));

        void Hold<T>(Loadable<T> l) where T : Object
        {
            if (!m_Held.ContainsKey(l)) m_Held[l] = new Held { Release = () => l.Release(), Loading = () => l.Status == LoadableStatus.Loading };
        }

        void Want<T>(Loadable<T> l, bool canWait) where T : Object
        {
            if (!Set(l)) return;
            m_Wanted.Add(l);
            if (m_Held.ContainsKey(l) && l.Status is LoadableStatus.Loaded or LoadableStatus.Loading) return; // (held from the house before)
            Hold(l);
            if (canWait) _ = l.LoadAsync();
            else l.Load();
        }

        IEnumerable<bool> Wait(bool canWait)
        {
            if (!canWait) yield break;
            while (true)
            {
                bool loading = false;
                foreach (var o in m_Wanted)
                    if (m_Held.TryGetValue(o, out var h) && h.Loading()) { loading = true; break; }
                if (!loading) yield break;
                yield return true;
            }
        }

        /// <summary>
        /// Keeps a family loaded for good (the style's own: what is not in a house — players, loot, the car — wears it
        /// too); loaded now if it is not.
        /// </summary>
        public FamilyContent Keep(ModelFamily family)
        {
            var l = family == ModelFamily.None ? null : At(Families, (int)family);
            if (!Set(l)) return null;
            if (Application.isPlaying) { m_Kept.Add(l); Want(l, false); }
            return FamilyOf(family);
        }

        /// <summary>As <see cref="Keep"/>, over frames: the family is in when the steps end (Boot, behind the menu).</summary>
        internal IEnumerable<bool> KeepSteps(ModelFamily family)
        {
            var l = family == ModelFamily.None ? null : At(Families, (int)family);
            if (!Set(l) || !Application.isPlaying) yield break;
            m_Kept.Add(l);
            Want(l, true);
            foreach (var s in Wait(true)) yield return s;
        }

        /// <summary>
        /// Loads what a house of <paramref name="kind"/> needs of the styles before it is built: its look, the families it
        /// shows (the style's <paramref name="style"/> and the one its look furnishes it with) and their replacements of
        /// the furniture kinds it places. <paramref name="canWait"/>: over frames, asynchronously (the drive); else in this frame.
        /// </summary>
        public IEnumerable<bool> LoadSteps(Stealth.Level.HouseKind kind, ModelFamily style, ICollection<Stealth.Level.PropKind> kinds, bool canWait)
        {
            if (!Application.isPlaying) yield break; // (outside play mode they load on demand)
            m_Wanted.Clear();
            foreach (var k in m_Kept) m_Wanted.Add(k);
            Want(At(Houses, (int)kind), canWait);
            foreach (var s in Wait(canWait)) yield return s;
            var look = LookOf(kind);
            var house = look != null ? look.FurnitureFor(style) : ModelFamily.None;
            foreach (var f in new[] { style, house })
                if (f != ModelFamily.None) Want(At(Families, (int)f), canWait);
            foreach (var s in Wait(canWait)) yield return s;
            foreach (var f in new[] { style, house })
            {
                var content = FamilyOf(f);
                if (content == null || content.Props == null) continue;
                foreach (var p in content.Props)
                    if (p != null && Places(p, kinds)) Want(p.Prefab, canWait);
            }
            foreach (var s in Wait(canWait)) yield return s;
        }

        /// <summary>A replacement the house needs: it places a kind that carries the key (or the key is in something always there).</summary>
        public static bool Places(PropReplacement p, ICollection<Stealth.Level.PropKind> kinds)
        {
            if (p.Kinds == null || p.Kinds.Length == 0) return true;
            foreach (var k in p.Kinds) if (kinds.Contains(k)) return true;
            return false;
        }

        /// <summary>Lets go of what the house now standing does not need (once the house before is gone); how many.</summary>
        public int ReleaseUnwanted()
        {
            s_Drop.Clear();
            foreach (var o in m_Held.Keys) if (!m_Wanted.Contains(o)) s_Drop.Add(o);
            foreach (var o in s_Drop)
            {
                m_Held[o].Release();
                m_Held.Remove(o);
            }
            return s_Drop.Count;
        }

        static readonly List<object> s_Drop = new();

        /// <summary>A play starts: nothing is held yet (the asset outlives a play in the editor, its loadables do not).</summary>
        public void ForgetHeld()
        {
            m_Held.Clear();
            m_Wanted.Clear();
            m_Warned.Clear();
            m_Kept.Clear();
            foreach (var item in Wardrobe) item.Forget();
        }

        /// <summary>How many looks, families and replacements are held loaded now (the scenario "texmem").</summary>
        public int HeldCount => m_Held.Count;

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Drop.Clear();
        }
    }
}
