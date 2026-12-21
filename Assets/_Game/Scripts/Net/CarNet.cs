using System.Collections.Generic;
using Stealth.Vehicles;
using Unity.Netcode;
using Unity.Netcode.Components;

namespace Stealth.Net
{
    /// <summary>
    /// Network twin of <see cref="Car"/>: replicates who sits where (and which of the van's doors stand open) and hands the car to its driver — the driver's peer
    /// owns the NetworkObject and moves it (owner-authoritative <see cref="CarTransform"/>), with no driver it goes back to the
    /// server. Carries the horn to everyone.
    /// </summary>
    public class CarNet : NetworkBehaviour, ICarLink, INetSync
    {
        NetworkList<ulong> m_Seats;   // who sits on each seat (as many as the car has: the pickup 4, the van 8)
        readonly NetworkVariable<byte> m_Doors = new();
        readonly List<ulong> m_Buffer = new();
        Car m_Car;
        CarTransform m_Transform;
        ulong m_Owner = ulong.MaxValue;

        void Awake()
        {
            m_Car = GetComponent<Car>();
            m_Transform = GetComponent<CarTransform>();
            // as many empty seats as the car has from the start: the spawn's first push writes nothing (a list written
            // before its NetworkObject spawns only warns)
            var empty = new ulong[m_Car.SeatCount];
            System.Array.Fill(empty, Car.Nobody);
            m_Seats = new NetworkList<ulong>(empty);
        }

        public override void OnNetworkSpawn()
        {
            m_Car.Bind(this, IsServer);
            if (IsServer) { PushState(); return; }
            Pull();
            m_Seats.OnListChanged += _ => Pull();
            m_Doors.OnValueChanged += (_, _) => Pull();
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarNet.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (IsSpawned) m_Car.HasAuthority = IsOwner;
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("CarNet.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            if (IsSpawned && IsServer) PushState();
        }

        public void PushState()
        {
            var seats = m_Car.Occupants;
            // only a changed seat is written (no traffic otherwise)
            while (m_Seats.Count > seats.Count) m_Seats.RemoveAt(m_Seats.Count - 1);
            for (int i = 0; i < seats.Count; i++)
                if (i >= m_Seats.Count) m_Seats.Add(seats[i]);
                else if (m_Seats[i] != seats[i]) m_Seats[i] = seats[i];
            NetSync.Set(m_Doors, m_Car.DoorsOpen);
            // the driver's peer moves the car; nobody at the wheel — the server holds it
            ulong driver = m_Car.Driver;
            ulong owner = driver != Car.Nobody && NetworkManager.ConnectedClients.ContainsKey(driver) ? driver : NetworkManager.ServerClientId;
            if (owner == m_Owner || NetworkObject.OwnerClientId == owner) { m_Owner = owner; return; }
            m_Owner = owner;
            if (owner == NetworkManager.ServerClientId) NetworkObject.RemoveOwnership();
            else NetworkObject.ChangeOwnership(owner);
        }

        void Pull()
        {
            m_Buffer.Clear();
            foreach (var seat in m_Seats) m_Buffer.Add(seat);
            m_Car.ApplySeats(m_Buffer);
            m_Car.ApplyDoors(m_Doors.Value);
        }

        public void PlaceCar() => m_Transform.Place();

        public void SendHorn() => HornRpc();

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Everyone)]
        void HornRpc() => m_Car.PlayHorn();
    }
}
