using UnityEngine;

namespace Stealth.Player
{
    /// <summary>The players are IT people; the departments' four people are the character editor's templates (looks only).</summary>
    public enum Department { Backend, Qa, Sysadmin, Designer }

    /// <summary>
    /// How a player looks (pure): the person of a slot before the player makes their own and the colour of every part of
    /// the player model. The team colour is kept to small things — the backpack, an armband, the lanyard or the scarf (part
    /// "Accent"); the clothes wear the colour of the top worn ("Body", <see cref="ClothesColor"/>), the face is skin
    /// ("AccentHead"), hair, glasses and headphones are dark ("EyeGlasses"). The class a player picks changes none of it.
    /// </summary>
    public static class PlayerLooks
    {
        public const int Slots = 4;

        public static readonly Color[] TeamColors =
        {
            new(0.95f, 0.55f, 0.2f), new(0.3f, 0.7f, 0.95f), new(0.6f, 0.9f, 0.3f), new(0.9f, 0.4f, 0.8f),
        };

        /// <summary>The colour of each top, in <c>HumanLookRules.WearItems[0]</c> order (the departments' own): a dark hoodie, a white shirt, a khaki vest, a warm beige jumper.</summary>
        public static readonly Color[] DepartmentColors =
        {
            new(0.22f, 0.24f, 0.3f), new(0.85f, 0.87f, 0.9f), new(0.45f, 0.43f, 0.32f), new(0.62f, 0.52f, 0.46f),
        };

        public static readonly Color[] SkinTones =
        {
            new(0.93f, 0.76f, 0.62f), new(0.78f, 0.58f, 0.44f), new(0.96f, 0.82f, 0.7f), new(0.55f, 0.38f, 0.28f),
        };

        public static readonly Color Dark = new(0.06f, 0.06f, 0.07f);

        /// <summary>The departments' names for the player (table <c>department.&lt;n&gt;</c>, by <see cref="Department"/>).</summary>
        public static string[] DepartmentNames => new[] { Loc.T("department.0"), Loc.T("department.1"), Loc.T("department.2"), Loc.T("department.3") };

        public static int SlotOf(ulong clientId) => (int)(clientId % Slots);

        public static Department DepartmentOf(int slot) => (Department)(((slot % Slots) + Slots) % Slots);

        /// <summary>The class a slot starts with before it picks one (gameplay only: the class gives the main tool, not a look).</summary>
        public static int DefaultClass(int slot) => ((slot % Slots) + Slots) % Slots;

        public static Color TeamColor(int slot) => TeamColors[((slot % Slots) + Slots) % Slots];

        /// <summary>The colour of a part of the player model (by the part's name), or false to keep the material's own.</summary>
        public static bool PartColor(string part, int slot, out Color color) => PartColor(part, slot, DepartmentOf(slot), out color);

        /// <summary>The colour of the clothes under a top (an item of <c>HumanLookRules.WearItems[0]</c>; another — the first's).</summary>
        public static Color ClothesColor(string top)
        {
            int i = System.Array.IndexOf(HumanLookRules.WearItems[0], top);
            return DepartmentColors[i >= 0 && i < DepartmentColors.Length ? i : 0];
        }

        /// <summary>The colour of a part for the slot (team colour, skin) dressed as a department (clothes).</summary>
        public static bool PartColor(string part, int slot, Department department, out Color color) =>
            PartColor(part, slot, DepartmentColors[(int)department], out color);

        /// <summary>The colour of a part for the slot (team colour, skin) with clothes of <paramref name="clothes"/>.</summary>
        public static bool PartColor(string part, int slot, Color clothes, out Color color)
        {
            int s = ((slot % Slots) + Slots) % Slots;
            if (part.StartsWith("AccentHead")) { color = SkinTones[s]; return true; }
            if (part.StartsWith("Accent")) { color = TeamColors[s]; return true; }
            if (part.StartsWith("Eye")) { color = Dark; return true; }
            if (part.StartsWith("Body")) { color = clothes; return true; }
            color = default;
            return false;
        }

        /// <summary>Colours every part of a player model for the slot (a material property block per renderer).</summary>
        public static void Paint(Transform model, int slot) => Paint(model, slot, DepartmentOf(slot));

        /// <summary>Colours every part of a player model for the slot, dressed as a department.</summary>
        public static void Paint(Transform model, int slot, Department department) => Paint(model, slot, DepartmentColors[(int)department]);

        /// <summary>Colours every part of a player model for the slot, with clothes of <paramref name="clothes"/>.</summary>
        public static void Paint(Transform model, int slot, Color clothes)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!PartColor(r.gameObject.name, slot, clothes, out var c)) continue;
                r.GetPropertyBlock(block);                                  // (its own colour only: the skin's paint stays — HumanRig.ApplyLook)
                block.SetColor("_BaseColor", c);
                r.SetPropertyBlock(block);
            }
        }
    }
}
