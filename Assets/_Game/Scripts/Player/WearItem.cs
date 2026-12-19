using Unity.Loading;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// An entry of the wardrobe (<see cref="Stealth.Configs.StyleConfig"/>): whose build an item is made for, its slot and
    /// name, known without loading it. Clothes are linked and always in memory; a hairstyle is loadable — there are dozens,
    /// and only those on someone's head are loaded: <see cref="Take"/> with every wearer, <see cref="GiveBack"/> when it is
    /// taken off; the last one lets it go.
    /// </summary>
    [System.Serializable]
    public sealed class WearItem
    {
        [Tooltip("The person whose build it is made for")]
        [SerializeField] internal string Who;
        [Tooltip("The wardrobe slot (WardrobeRules.Slots)")]
        public string Slot;
        [Tooltip("The item's name in the wardrobe")]
        [SerializeField] internal string Item;
        [Tooltip("An item always in memory (empty: a loadable one)")]
        [SerializeField] internal WearPiece Linked;
        [Tooltip("An item loaded while someone wears it")]
        [SerializeField] internal Loadable<GameObject> Prefab;

        [System.NonSerialized] int m_Wearers;

        /// <summary>How many wear it now.</summary>
        public int Wearers => m_Wearers;

        /// <summary>The item itself, loaded now if it is not (null: none). Tools and tests look at it so; a wearer takes it.</summary>
        internal WearPiece Piece
        {
            get
            {
                if (Linked != null) return Linked;
                if (Prefab == null || !Prefab.LoadableObjectId.IsValid) return null;
                var go = Prefab.Status == LoadableStatus.Loaded && Prefab.Target != null ? Prefab.Target : Prefab.Load();
                return go != null ? go.GetComponent<WearPiece>() : null;
            }
        }

        /// <summary>The item for one more wearer (null: it could not be loaded, nobody took it).</summary>
        internal WearPiece Take()
        {
            var piece = Piece;
            if (piece != null) m_Wearers++;
            return piece;
        }

        /// <summary>One wearer less: after the last a loadable item leaves the memory.</summary>
        internal void GiveBack()
        {
            if (m_Wearers == 0 || --m_Wearers > 0) return;
            if (Linked == null && Application.isPlaying) Prefab.Release();   // (outside play mode it is the project's own asset)
        }

        /// <summary>A play starts: nobody wears anything yet (the config outlives a play in the editor).</summary>
        internal void Forget() => m_Wearers = 0;
    }
}
