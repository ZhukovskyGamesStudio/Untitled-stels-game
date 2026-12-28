using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A furniture prefab of a kind (<see cref="LevelArt.RoomProps"/>), loaded only for a house that places it (P27: a
    /// loadable reference, not a link — the themed rooms' pieces of every house kind are not all in memory at once).
    /// </summary>
    [System.Serializable]
    public struct PropPrefab
    {
        public PropKind Kind;
        /// <summary>Another model of the kind (<see cref="PropLooks"/>), 0: the kind's own.</summary>
        public byte Look;
        public Loadable<GameObject> Prefab;
    }
}
