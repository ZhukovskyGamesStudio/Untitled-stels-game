using System;
using System.Collections.Generic;
using Stealth.Items;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>A thing in a grid (a backpack, a stash, a crate) as a save keeps it: the kind by its id, not its number, so a build that adds kinds reads it.</summary>
    [Serializable]
    public struct SavedItem
    {
        [SerializeField] internal string Id;
        [SerializeField] internal int Color, X, Y, Rot;
    }

    /// <summary>A thing lying in the car as a save keeps it (<see cref="CargoItem"/>).</summary>
    [Serializable]
    public struct SavedCargo
    {
        [SerializeField] internal string Id;
        [SerializeField] internal int Color, X, Z, Yaw, Up;
    }

    /// <summary>One of the car's crates in a save.</summary>
    [Serializable]
    public sealed class SavedCrate
    {
        public List<SavedItem> Items = new();
    }

    /// <summary>One of the run's team in a save: who they are, their place, what they carry and how they are.</summary>
    [Serializable]
    public sealed class SavedMember
    {
        public int Slot;
        public string Id = "", Name = "";
        /// <summary>The one whose game it is: they continue it in this place, whatever their id is now.</summary>
        public bool Host;
        public List<SavedItem> Items = new();
        /// <summary>The hurt legs and lungs (<see cref="Trauma"/>).</summary>
        public int Traumas;
        /// <summary>The radio they picked in the camp (Audio.RadioKind).</summary>
        public int Radio;
        /// <summary>The class and the start item they picked there, for the next run's camp.</summary>
        public int Class = MetaRules.NoPick, StartItem = MetaRules.NoPick;
    }

    /// <summary>
    /// A run as it is saved when the team arrives at a house (pure data, its text is JSON by field name: RunSaves): everything
    /// that outlives a house — the seeds, the team with its things, the car with all in it, the fuel. The house itself is not
    /// in it: it is built again from its seed, as the team found it. The camp is not either, it is the host's (MetaSave).
    /// </summary>
    [Serializable]
    public sealed class RunSave
    {
        /// <summary>The format this build writes; a file of another build is read for what it has.</summary>
        internal const int FormatVersion = 1;

        [SerializeField] internal int Format = FormatVersion;
        /// <summary>The run's own name among the saves: every house of one run is saved over the last.</summary>
        public string Id = "";
        /// <summary>When, in seconds of the Unix clock.</summary>
        public long SavedAt;
        /// <summary>Played over Steam (else over the local network): the team's ids are of that kind, so it is continued the same way.</summary>
        public bool Steam;

        public int RunSeed, HouseSeed;
        /// <summary>The house the team has arrived at (0-based), its row on the route, the team size it was built for.</summary>
        public int House, Lane, Players;
        [SerializeField] internal int PackedTerms;

        public int Collected, RunTotal, Penalties, FuelSpent;
        /// <summary>The workbench: the recipes made (bits), how many times something was put together (its luck goes on from there).</summary>
        public int Recipes, Combines;
        /// <summary>The car: the upgrades (<see cref="CarUpgrades.Pack"/>), the teleport's charge, the radio's cassette (−1: none).</summary>
        public uint Upgrades;
        public int TeleportCharge, Cassette = -1;
        /// <summary>The house the reactor part about first lay in (−1: none); the camp chief's errand (−1: none).</summary>
        public int PartHouse = -1, Errand = -1, ErrandTarget;
        public bool ErrandFromCar;

        public List<SavedCargo> Cargo = new();
        /// <summary>Linus's backpack, the workbench.</summary>
        public List<SavedItem> Stash = new(), Bench = new();
        public List<SavedCrate> Crates = new();
        public List<SavedMember> Team = new();

        /// <summary>What the host chose for the run.</summary>
        public RunTerms Terms
        {
            get => RunTerms.Unpack((byte)PackedTerms);
            set => PackedTerms = value.Pack();
        }

        /// <summary>It has what a run cannot be continued without.</summary>
        public bool Valid => Format > 0 && Id.Length > 0 && Array.TrueForAll(Id.ToCharArray(), char.IsLetterOrDigit) && RunSeed != 0 && HouseSeed != 0 && House >= 0 && Lane >= 0
                             && Team.Count is > 0 and <= LobbyState.MaxPlayers && Team.TrueForAll(m => m.Slot is >= 0 and < LobbyState.MaxPlayers);

        // ------------------------------------------------------------------ things

        /// <summary>A grid's things for the save.</summary>
        public static List<SavedItem> Keep(IEnumerable<InventoryEntry> things)
        {
            var kept = new List<SavedItem>();
            foreach (var e in things)
                if (e.Shape < ItemCatalog.Shapes.Length) kept.Add(new SavedItem { Id = ItemCatalog.Shapes[e.Shape].Id, Color = e.Color, X = e.X, Y = e.Y, Rot = e.Rot });
            return kept;
        }

        /// <summary>The car's things for the save.</summary>
        public static List<SavedCargo> Keep(IEnumerable<CargoItem> things)
        {
            var kept = new List<SavedCargo>();
            foreach (var c in things)
                if (c.Shape < ItemCatalog.Shapes.Length) kept.Add(new SavedCargo { Id = ItemCatalog.Shapes[c.Shape].Id, Color = c.Color, X = c.X, Z = c.Z, Yaw = c.Yaw, Up = c.Up });
            return kept;
        }

        /// <summary>
        /// The things of a grid back from the save. Left out: a kind this build does not have, and a reactor part the camp
        /// has got since (the camp keeps what it was given, so a run gone back to an earlier house must not give it again:
        /// <paramref name="partsDelivered"/>).
        /// </summary>
        public static List<InventoryEntry> Back(List<SavedItem> kept, int partsDelivered)
        {
            var things = new List<InventoryEntry>();
            foreach (var s in kept)
                if (ShapeOf(s.Id, s.Color, partsDelivered) is byte shape)
                    things.Add(new InventoryEntry { Shape = shape, Color = (byte)s.Color, X = (byte)s.X, Y = (byte)s.Y, Rot = (byte)s.Rot });
            return things;
        }

        /// <summary>The car's things back from the save, packed as they travel (<see cref="Vehicles.Cargo.ApplyReplicated"/>); left out — as in <see cref="Back(List{SavedItem}, int)"/>.</summary>
        public static List<ulong> Back(List<SavedCargo> kept, int partsDelivered)
        {
            var things = new List<ulong>();
            foreach (var s in kept)
                if (ShapeOf(s.Id, s.Color, partsDelivered) is byte shape)
                    things.Add(new CargoItem { Shape = shape, Color = (byte)s.Color, X = (short)s.X, Z = (short)s.Z, Yaw = (byte)s.Yaw, Up = (byte)s.Up }.Pack());
            return things;
        }

        static byte? ShapeOf(string id, int color, int partsDelivered)
        {
            int shape = Array.FindIndex(ItemCatalog.Shapes, s => s.Id == id);
            return shape < 0 || shape == ItemCatalog.Reactor && color < partsDelivered ? null : (byte)shape;
        }
    }
}
