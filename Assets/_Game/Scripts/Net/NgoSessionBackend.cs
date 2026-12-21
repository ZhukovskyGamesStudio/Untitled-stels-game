using System;
using System.Collections.Generic;
using Stealth.Game;
using Unity.Netcode;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Stealth.Net
{
    /// <summary>
    /// A network twin that mirrors its game component into network variables. The authority calls
    /// <see cref="PushState"/> every frame (cheap: only changed values are written) and in its OnNetworkSpawn on the server:
    /// the server runs that before it sends the spawn, so the first values ride in it. Not before the spawn — a
    /// NetworkVariable written then logs a warning with its stack (hundreds at a house start's loot).
    /// </summary>
    public interface INetSync
    {
        void PushState();
    }

    /// <summary>Helpers for network twins.</summary>
    public static class NetSync
    {
        /// <summary>Writes only when the value changed (no dirty flag, no traffic otherwise).</summary>
        public static void Set<T>(NetworkVariable<T> variable, T value)
        {
            if (!EqualityComparer<T>.Default.Equals(variable.Value, value)) variable.Value = value;
        }

        /// <summary>
        /// Brings a list to <paramref name="items"/> when its source changed (its <paramref name="version"/> is not the one
        /// last pushed): only the places that differ are written and sent (cleared and filled again, one changed thing
        /// sent them all, and the other peers took the list anew at each of them).
        /// </summary>
        public static void SetList<TItem, TNet>(NetworkList<TNet> list, ref int pushed, int version, IEnumerable<TItem> items, Func<TItem, TNet> convert)
            where TNet : unmanaged, IEquatable<TNet>
        {
            if (pushed == version) return;
            pushed = version;
            int i = 0;
            foreach (var item in items)
            {
                var value = convert(item);
                if (i >= list.Count) list.Add(value);
                else if (!list[i].Equals(value)) list[i] = value;
                i++;
            }
            while (list.Count > i) list.RemoveAt(list.Count - 1);
        }
    }

    /// <summary><see cref="ISessionBackend"/> on top of Netcode for GameObjects.</summary>
    public sealed class NgoSessionBackend : ISessionBackend
    {
        readonly NetworkManager m_Manager;

        public NgoSessionBackend(NetworkManager manager) => m_Manager = manager;

        public bool IsRunning => m_Manager != null && (m_Manager.IsServer || m_Manager.IsClient);
        public bool IsServer => m_Manager.IsServer;
        public ulong LocalClientId => m_Manager.LocalClientId;
        public double ServerTime => m_Manager.ServerTime.Time;

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Action<GameObject> configure)
        {
            var go = Object.Instantiate(prefab, position, rotation);
            configure?.Invoke(go);
            go.GetComponent<NetworkObject>().Spawn(true);
            return go;
        }

        public void Despawn(GameObject instance)
        {
            if (instance == null) return;
            var no = instance.GetComponent<NetworkObject>();
            if (no != null && no.IsSpawned) no.Despawn();
            else if (no == null) Object.Destroy(instance);
        }
    }
}
