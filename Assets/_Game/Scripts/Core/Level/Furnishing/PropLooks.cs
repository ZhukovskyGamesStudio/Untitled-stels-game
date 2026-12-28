using System.Collections.Generic;

namespace Stealth.Level
{
    /// <summary>
    /// The other models of a container (pure): broken ones, whose doors and drawers are torn off, jammed or boarded up, and
    /// look-alikes made whole with nothing to open (a desk without drawers, an open rack for a cupboard). Both stand in the
    /// kind's own footprint with its top at the same height, so whatever the furnisher knows of the kind holds for them too;
    /// neither opens, holds loot or is searched (no Items.Storage on their prefabs). <see cref="PropPlacement.Look"/> says
    /// which one stands there; which pieces wear them is <see cref="ContainerLooks"/>.
    /// </summary>
    public static class PropLooks
    {
        /// <summary>The kind's own model: it opens.</summary>
        public const byte Works = 0;
        /// <summary>The look-alikes are numbered from here (the broken ones from 1).</summary>
        internal const byte FirstPlain = 16;

        /// <summary>How many broken models and look-alikes a kind has (Tools/Blender/broken_furniture.py, plain_furniture.py).</summary>
        static readonly Dictionary<PropKind, (byte broken, byte plain)> Table = new()
        {
            // offices, records
            [PropKind.Desk] = (4, 2), [PropKind.Cabinet] = (4, 2), [PropKind.FilePedestal] = (4, 1), [PropKind.FilingCabinet] = (4, 1),
            [PropKind.Credenza] = (4, 1), [PropKind.AvCredenza] = (3, 1), [PropKind.ExecutiveDesk] = (3, 1),
            // stores, changing rooms, workshops
            [PropKind.PartsCabinet] = (4, 2), [PropKind.Lockers] = (4, 1),
            // clinics
            [PropKind.MedicationCart] = (4, 2), [PropKind.DentalCart] = (4, 1), [PropKind.IcuCrashCart] = (4, 1), [PropKind.DoctorDesk] = (4, 1),
            [PropKind.MedicineCabinet] = (4, 1), [PropKind.LouvredCupboard] = (4, 1), [PropKind.DentalCounter] = (3, 1), [PropKind.DentalLabBench] = (3, 1),
            [PropKind.MedFridge] = (4, 0), [PropKind.FumeHood] = (3, 0),
            // flats, kitchens, washrooms
            [PropKind.NightTable] = (3, 1), [PropKind.Dresser] = (4, 1), [PropKind.Wardrobe] = (4, 1), [PropKind.ShoeCabinet] = (3, 1), [PropKind.TvStand] = (3, 1),
            [PropKind.KitchenCounter] = (4, 1), [PropKind.KitchenSink] = (3, 1), [PropKind.WallCabinet] = (4, 1), [PropKind.PantryCabinet] = (4, 1),
            [PropKind.Fridge] = (4, 0), [PropKind.MirrorSink] = (3, 1),
        };

        /// <summary>
        /// The models with something in the way where loot lies on or in the kind's own: a fallen screen or lamp on the top, a
        /// shelf come down, a top gone aside, at another height or not there (LookPropsTests tries every spot on every model). A piece with a thing on it never wears them.
        /// </summary>
        static readonly HashSet<(PropKind, byte)> s_NoRoom = new()
        {
            (PropKind.Desk, 2), (PropKind.DoctorDesk, 2), (PropKind.NightTable, 1), (PropKind.NightTable, 2),
            (PropKind.PantryCabinet, 1), (PropKind.PantryCabinet, 3), (PropKind.PantryCabinet, 4), (PropKind.PantryCabinet, FirstPlain), (PropKind.MedicineCabinet, FirstPlain),
            (PropKind.FilingCabinet, 4), (PropKind.PartsCabinet, FirstPlain),
        };

        /// <summary>A thing can lie on this model where one lies on the kind's own.</summary>
        internal static bool HasRoom(PropKind kind, byte look) => !s_NoRoom.Contains((kind, look));

        /// <summary>The kinds with other models, in the enum's order.</summary>
        public static List<PropKind> Kinds()
        {
            var list = new List<PropKind>(Table.Keys);
            list.Sort();
            return list;
        }

        internal static int BrokenOf(PropKind kind) => Table.TryGetValue(kind, out var n) ? n.broken : 0;
        internal static int PlainOf(PropKind kind) => Table.TryGetValue(kind, out var n) ? n.plain : 0;

        public static bool IsBroken(byte look) => look > Works && look < FirstPlain;
        public static bool IsPlain(byte look) => look >= FirstPlain;

        /// <summary>The <paramref name="n"/>-th broken model (from 0), the <paramref name="n"/>-th look-alike.</summary>
        internal static byte Broken(int n) => (byte)(1 + n);
        internal static byte Plain(int n) => (byte)(FirstPlain + n);

        /// <summary>Every other model of the kind, broken ones first.</summary>
        public static IEnumerable<byte> Of(PropKind kind)
        {
            for (int n = 0; n < BrokenOf(kind); n++) yield return Broken(n);
            for (int n = 0; n < PlainOf(kind); n++) yield return Plain(n);
        }

        /// <summary>The end of its model's and its prefab's name: "_broken2", "_plain1" (counted from 1), nothing for the kind's own.</summary>
        public static string Suffix(byte look) =>
            look == Works ? "" : IsBroken(look) ? $"_broken{look}" : $"_plain{look - FirstPlain + 1}";

        /// <summary>A model's or a prefab's name without the <see cref="Suffix"/>.</summary>
        public static string BaseName(string name)
        {
            int end = name.Length;
            while (end > 0 && char.IsDigit(name[end - 1])) end--;
            if (end == name.Length) return name;
            foreach (string s in s_Suffixes)
                if (end > s.Length && string.CompareOrdinal(name, end - s.Length, s, 0, s.Length) == 0) return name.Substring(0, end - s.Length);
            return name;
        }

        static readonly string[] s_Suffixes = { "_broken", "_plain" };
    }
}
