using System.Collections.Generic;

namespace Stealth.Player
{
    /// <summary>
    /// A condition the HUD's status row shows as an icon (in this order; the icon of each is status_&lt;name&gt;, tired arms —
    /// tired_arms): the traumas that stay until healed, then what wears off by itself.
    /// </summary>
    public enum Condition : byte
    {
        Legs, Lungs, Stunned, Netted, Gas, Coffee, Espresso, TiredArms, Muddle, Dizzy, Backwards, Haunted, Colours,
    }

    /// <summary>What a player is in, as plain values (the component fills it in from the replicated state).</summary>
    public struct ConditionState
    {
        public Trauma Traumas;
        public bool Stunned, Netted, Gas, Coffee, Espresso, TiredArms, Muddle, Dizzy, Backwards, Haunted, Colours;
    }

    /// <summary>The HUD's status row: which conditions show, in the row's order (traumas first: they do not wear off).</summary>
    public static class StatusRules
    {
        /// <summary>How many kinds of condition there are (the row's slots built in the HUD).</summary>
        public const int Kinds = (int)Condition.Colours + 1;

        /// <summary>Whether a condition lasts until it is healed (drawn red) rather than wearing off (drawn amber).</summary>
        public static bool Lasting(Condition c) => c is Condition.Legs or Condition.Lungs;

        /// <summary>The conditions to show, in order, into <paramref name="into"/> (cleared); none while downed — the knockout says it all.</summary>
        public static void Active(in ConditionState s, bool downed, List<Condition> into)
        {
            into.Clear();
            if (downed) return;
            if (TraumaRules.Has(s.Traumas, Trauma.Legs)) into.Add(Condition.Legs);
            if (TraumaRules.Has(s.Traumas, Trauma.Lungs)) into.Add(Condition.Lungs);
            if (s.Stunned) into.Add(Condition.Stunned);
            if (s.Netted) into.Add(Condition.Netted);
            if (s.Gas) into.Add(Condition.Gas);
            if (s.Coffee) into.Add(Condition.Coffee);
            if (s.Espresso) into.Add(Condition.Espresso);
            if (s.TiredArms) into.Add(Condition.TiredArms);
            if (s.Muddle) into.Add(Condition.Muddle);
            if (s.Dizzy) into.Add(Condition.Dizzy);
            if (s.Backwards) into.Add(Condition.Backwards);
            if (s.Haunted) into.Add(Condition.Haunted);
            if (s.Colours) into.Add(Condition.Colours);
        }
    }
}
