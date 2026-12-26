using Stealth.Game;
using Stealth.Player;

namespace Stealth.Level
{
    /// <summary>
    /// The camp's chief (<see cref="CampChief"/>, Docs/Metaprogression.md): who he is, what he calls out (aloud: his voice, no text) to bring
    /// the team over while he has an errand to give, and what he says giving it. Pure: the time, the team's size and the camp come
    /// as parameters.
    /// </summary>
    public static class CampChiefRules
    {
        /// <summary>Seconds from one call to the next, the moment within them a call is heard, and how near a player must be for him to call.</summary>
        public const float CallEvery = 11f, CallFor = 4.5f, CallReach = 26f;
        /// <summary>Seconds after the errand is given before he calls again (his line about it is heard out).</summary>
        public const float GiveFor = 5f;

        /// <summary>His calls: the first only before the team's first sortie (no house cleared yet).</summary>
        static readonly string[] Calls = { "chief.call.first", "chief.call.talk", "chief.call.deal", "chief.call.here", "chief.call.wait" };

        /// <summary>
        /// The key of his <paramref name="n"/>-th call (n counts the calls in a row): before the first sortie every other
        /// call asks whether the team is ready for it, later the others take turns.
        /// </summary>
        public static string CallKey(int n, bool firstSortie)
        {
            if (n < 0) n = -n;
            if (firstSortie && n % 2 == 0) return Calls[0];
            return Calls[1 + (firstSortie ? n / 2 : n) % (Calls.Length - 1)];
        }

        /// <summary>Which call is on at <paramref name="time"/> (seconds) and whether it is shown then (-1: between calls).</summary>
        public static int CallAt(float time)
        {
            if (time < 0f) return -1;
            int n = (int)(time / CallEvery);
            return time - n * CallEvery < CallFor ? n : -1;
        }

        /// <summary>What he says giving the errand at <paramref name="building"/>.</summary>
        public static string GiveKey(CampBuilding building) => "chief.give." + building.ToString().ToLowerInvariant();

        /// <summary>The clip of a line (<c>chief.call.first.one</c>) in a language: <c>chief_call_first_one_ru</c> (SoundBank.ChiefVoice).</summary>
        public static string ClipName(string key, Language language) =>
            "chief_" + (key.StartsWith("chief.") ? key.Substring(6) : key).Replace('.', '_') + (language == Language.Ru ? "_ru" : "_en");

        /// <summary>A line's key spoken to one player («айтишник, ты…») or to several («айтишники, вы…»).</summary>
        public static string Line(string key, int players) => key + (players > 1 ? ".many" : ".one");

        /// <summary>
        /// The chief's look: the same person every run and on every peer (index −2 of the camp's people stream: the courier
        /// is −1, the residents 0…), an old man, grey, bearded, in glasses, a vest, boots and a cap — not like anyone else down here.
        /// </summary>
        public static HumanLook Look()
        {
            var rng = new System.Random(LevelRandom.Mix(Salt.CampPeople, -2, 0));
            var look = HumanLookRules.Set(HumanLookRules.Random(() => (float)rng.NextDouble()), HumanLookRules.Sex, 0f);
            look = HumanFaces.Put(look, HumanFaces.Man("old"));
            look.Person = (byte)(1 + rng.Next(PlayerLooks.Slots));
            look.Hair = (byte)(System.Array.IndexOf(HumanLookRules.HairStyles, "crop") + 1);
            look.HairTone = (byte)HumanLookRules.HairColours.Length; // grey: the last
            Wear(look, "top", "vest");
            Wear(look, "feet", "boots");
            Wear(look, "head", "cap");
            Wear(look, "eyes", "glasses");
            Wear(look, "beard", "beard");
            return look;
        }

        static void Wear(HumanLook look, string slot, string item)
        {
            int s = System.Array.IndexOf(HumanLookRules.WearSlots, slot);
            look.Wear[s] = (byte)(System.Array.IndexOf(HumanLookRules.WearItems[s], item) + 1);
        }
    }
}
