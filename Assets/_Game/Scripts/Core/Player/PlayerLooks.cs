using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How a player looks (pure): the person of a slot before the player makes their own and the colour of every part of
    /// the player model. The team colour is kept to small things — the shirt's lanyard, the cargo trousers' cable, the headphones' tape (part
    /// "Accent"); the clothes wear the colour of the top worn ("Body", <see cref="ClothesColor"/>), the skin ("AccentHead") has the
    /// look's own tone (<see cref="HumanLookRules.SkinTone"/>), hair, glasses and headphones are dark ("EyeGlasses"). The class a player picks changes none of it.
    /// </summary>
    public static class PlayerLooks
    {
        /// <summary>The template people (a department each) the slots go round.</summary>
        public const int Slots = 4;

        /// <summary>One for each of the team's places (<see cref="Stealth.Game.LobbyState.MaxPlayers"/>).</summary>
        public static readonly Color[] TeamColors =
        {
            new(0.95f, 0.55f, 0.2f), new(0.3f, 0.7f, 0.95f), new(0.6f, 0.9f, 0.3f), new(0.9f, 0.4f, 0.8f),
            new(1f, 0.9f, 0.35f), new(0.6f, 0.5f, 1f),
        };

        /// <summary>The colour of each top, in <c>HumanLookRules.WearItems[0]</c> order (the departments' own): a dark hoodie, a white shirt, a khaki vest, a warm beige jumper.</summary>
        public static readonly Color[] DepartmentColors =
        {
            new(0.22f, 0.24f, 0.3f), new(0.85f, 0.87f, 0.9f), new(0.45f, 0.43f, 0.32f), new(0.62f, 0.52f, 0.46f),
        };

        /// <summary>The template people's skin, as the skin slider's value (<see cref="HumanLookRules.Skin"/>), by <see cref="Department"/>.</summary>
        public static readonly float[] DepartmentSkin = { 0f, 0.4f, -0.5f, 0.75f };

        public static readonly Color Dark = new(0.06f, 0.06f, 0.07f);

        /// <summary>The departments' names for the player (table <c>department.&lt;n&gt;</c>, by <see cref="Department"/>).</summary>
        public static string[] DepartmentNames => new[] { Loc.T("department.0"), Loc.T("department.1"), Loc.T("department.2"), Loc.T("department.3") };

        public static Department DepartmentOf(int slot) => (Department)(((slot % Slots) + Slots) % Slots);

        public static Color TeamColor(int slot) => TeamColors[((slot % TeamColors.Length) + TeamColors.Length) % TeamColors.Length];

        /// <summary>The colour of a part of the player model (by the part's name), or false to keep its own (the skin: the look's, HumanRig.ApplyLook).</summary>
        public static bool PartColor(string part, int slot, out Color color) => PartColor(part, slot, DepartmentOf(slot), out color);

        /// <summary>The colour of the clothes under a top (an item of <c>HumanLookRules.WearItems[0]</c>; another — the first's).</summary>
        public static Color ClothesColor(string top)
        {
            int i = System.Array.IndexOf(HumanLookRules.WearItems[0], top);
            return DepartmentColors[i >= 0 && i < DepartmentColors.Length ? i : 0];
        }

        /// <summary>The colour of a part for the slot (team colour) dressed as a department (clothes).</summary>
        public static bool PartColor(string part, int slot, Department department, out Color color) =>
            PartColor(part, slot, DepartmentColors[(int)department], out color);

        /// <summary>The colour of a part for the slot (team colour) with clothes of <paramref name="clothes"/>.</summary>
        public static bool PartColor(string part, int slot, Color clothes, out Color color)
        {
            color = default;
            if (part.StartsWith("AccentHead")) return false;
            if (part.StartsWith("Accent")) { color = TeamColor(slot); return true; }
            if (part.StartsWith("Eye")) { color = Dark; return true; }
            if (part.StartsWith("Body")) { color = clothes; return true; }
            return false;
        }
    }
}
