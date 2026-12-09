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
        public Loadable<GameObject> Prefab;
    }
}
