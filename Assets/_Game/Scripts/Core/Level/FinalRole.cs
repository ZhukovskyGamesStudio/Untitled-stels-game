namespace Stealth.Level
{
    /// <summary>
    /// What a room of the final house is for (Docs/FinalHouse.md): its type says what stands in it, its role what the run's last
    /// job needs of it. Append only.
    /// </summary>
    public enum FinalRole : byte
    {
        None,
        /// <summary>The top storey: where the tunnel ends and the car stands, the apron to the freight shaft; who guarded and staffed it.</summary>
        Dock, Security, Staff, Store, Bench,
        /// <summary>The people's storey: offices, the canteen, the control room of the cameras and the turrets.</summary>
        Office, Canteen, Cameras,
        /// <summary>The storey that still runs: server halls, batteries, the three rooms of the laser gates' consoles.</summary>
        Servers, Batteries, Console,
        /// <summary>The plant storey round the hub's upper half: cooling, generators, the room of the power dials.</summary>
        Cooling, Generators, Power,
        /// <summary>The bottom: the hub, two storeys high round the shaft's foot, and the rooms the AI rebuilt for itself.</summary>
        Hub, Rebuilt,
    }
}
