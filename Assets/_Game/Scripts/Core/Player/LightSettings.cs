using UnityEngine;

namespace Stealth.Player
{
    /// <summary>How many room lamps may have shadows at once (Settings → Graphics): the more, the further the house is lit.</summary>
    public enum LightBudgetLevel { Low = 0, Medium = 1, High = 2, Unlimited = 3 }

    /// <summary>How far from the camera lamps are lit at all (Settings → Graphics).</summary>
    public enum LightReach { Near = 0, Medium = 1, Far = 2, Unlimited = 3 }

    /// <summary>
    /// The lamp settings' rules (pure): the shadow budget of each choice (in units of one 1024² map, as
    /// <see cref="Stealth.Level.LightBudget"/> counts them), the distance lamps are lit to, and the menu's names. "Unlimited"
    /// is not without a limit: the shadow atlas still holds only so many maps — past it the pipeline shrinks every map, and
    /// the player once crashed right then — so it is the whole atlas, less a margin, and the pipeline's and the shadow cache's
    /// own limits (<see cref="MaxFaces"/>, <see cref="MaxCacheCells"/>) still hold; its one switch keeps unseen rooms dark.
    /// </summary>
    public static class LightSettingsRules
    {
        public const LightBudgetLevel DefaultBudget = LightBudgetLevel.High;
        public const LightReach DefaultReach = LightReach.Unlimited;

        /// <summary>Choices of each list (the menu's lines).</summary>
        public const int Count = 4;

        /// <summary>
        /// The budgets of Low, Medium and High (High is the one measured on the bench, LightBudget's history: eight lamps,
        /// the own room's three and five seen rooms'). Low is for weak machines: at 16 and below a lobby open to many rooms
        /// goes dark beyond its nearest neighbours — the price of the frame rate.
        /// </summary>
        public static readonly float[] Budgets = { 14f, 17.5f, 21.5f };

        /// <summary>The share of the atlas "Unlimited" fills (the rest — slack, so the pipeline never shrinks anything).</summary>
        public const float AtlasShare = 0.9f;

        /// <summary>Kept out of the unlimited budget: the small lights' own share and the player's flashlight (a whole 1024² map).</summary>
        public const float Reserved = 2f;

        /// <summary>The shadow atlas's side (pixels: the pipeline asset's).</summary>
        public const int Atlas = 8192;

        /// <summary>
        /// Shadow faces drawn at most (a point lamp has six): URP draws no more than it has visible lights (256 on PC) and
        /// drops the rest — lit, then, through walls. Less a margin for lights the budget does not see.
        /// </summary>
        public const int MaxFaces = 240;

        /// <summary>
        /// The shadow cache's cells a frame may use (its 8192² grid of 512² cells is 256; a sharp face takes four, a medium
        /// or low one a cell): a face with no cell loses its walls' shadows. Less a margin. The atlas budget and these cells stop
        /// an unlimited budget at about the same point — 31–34 room lamps; a smaller map for far lamps or a bigger atlas would
        /// add at most the cache's few more (tried and dropped, 2026-12-05).
        /// </summary>
        public const int MaxCacheCells = 240;

        /// <summary>Units of one 1024² map an atlas of this side holds.</summary>
        public static float AtlasUnits(int side) => (side / 1024f) * (side / 1024f);

        /// <summary>The shadow budget of a choice.</summary>
        public static float Budget(LightBudgetLevel level) =>
            level == LightBudgetLevel.Unlimited ? AtlasUnits(Atlas) * AtlasShare - Reserved : Budgets[Mathf.Clamp((int)level, 0, Budgets.Length - 1)];

        /// <summary>How far lamps are lit at all (metres; infinity: no limit). The lamps of the camera's own room always are.</summary>
        public static float Reach(LightReach r) => r switch
        {
            LightReach.Near => 15f,
            LightReach.Medium => 25f,
            LightReach.Far => 40f,
            _ => float.PositiveInfinity,
        };

        public static LightBudgetLevel ClampBudget(int v) => v < 0 || v >= Count ? DefaultBudget : (LightBudgetLevel)v;
        public static LightReach ClampReach(int v) => v < 0 || v >= Count ? DefaultReach : (LightReach)v;

        /// <summary>The switch of "Unlimited" (only rooms in view) can be changed, and takes effect, only under it.</summary>
        public static bool SwitchesApply(LightBudgetLevel level) => level == LightBudgetLevel.Unlimited;

        /// <summary>The list's line keys.</summary>
        public static string Key(LightBudgetLevel l) => l switch
        {
            LightBudgetLevel.Low => "menu.light_budget_low",
            LightBudgetLevel.Medium => "menu.light_budget_medium",
            LightBudgetLevel.Unlimited => "menu.light_budget_unlimited",
            _ => "menu.light_budget_high",
        };

        public static string Key(LightReach r) => r switch
        {
            LightReach.Near => "menu.light_reach_near",
            LightReach.Medium => "menu.light_reach_medium",
            LightReach.Far => "menu.light_reach_far",
            _ => "menu.light_reach_unlimited",
        };
    }
}
