using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The people of the camp of survivors (M9, pure, unit tested): who each one is — a person of the character editor
    /// made from its own stream, the same every run and on every peer (they live there) — and how its head turns to a
    /// player who comes near.
    /// </summary>
    public static class CampResidentRules
    {
        /// <summary>How near a player must come for a resident to look at it, metres.</summary>
        public const float LookReach = 6f;
        /// <summary>How far a resident's head turns to look, degrees (sideways; up and down).</summary>
        public const float MaxYaw = 75f, MaxPitch = 30f;
        /// <summary>A player further round than this (behind it) is not looked at, degrees.</summary>
        public const float SeesAround = 120f;
        /// <summary>How fast the head turns, degrees a second.</summary>
        public const float TurnRate = 120f;

        /// <summary>The <paramref name="index"/>-th person of the camp (CampPlan.Residents' order): looks, outfit and its template.</summary>
        public static HumanLook LookOf(int index)
        {
            var rng = new System.Random(LevelRandom.Mix(Salt.CampPeople, index, 0));
            var look = HumanLookRules.Random(() => (float)rng.NextDouble());
            look.Person = (byte)(1 + rng.Next(PlayerLooks.Slots));
            // they live down here: most wear a knitted beanie or a cap (a stream of its own: the rest of the look stays)
            var wear = new System.Random(LevelRandom.Mix(Salt.CampPeople, index, 1));
            double hat = wear.NextDouble();
            string item = hat < BeanieShare ? "beanie" : hat < BeanieShare + CapShare ? "cap" : null;
            int head = System.Array.IndexOf(HumanLookRules.WearSlots, "head");
            if (item != null) look.Wear[head] = (byte)(System.Array.IndexOf(HumanLookRules.WearItems[head], item) + 1);
            return look;
        }

        /// <summary>The camp's people's hats: who wears a beanie, who a cap (the others whatever their look rolled).</summary>
        public const double BeanieShare = 0.4, CapShare = 0.25;
        /// <summary>How many of the camp's people carry a rucksack.</summary>
        public const double PackShare = 0.4;

        /// <summary>Does the <paramref name="index"/>-th person of the camp carry a rucksack (the same every run).</summary>
        public static bool CarriesPack(int index) =>
            new System.Random(LevelRandom.Mix(Salt.CampPeople, index, 2)).NextDouble() < PackShare;

        /// <summary>
        /// The head's turn (yaw + right, pitch + down, degrees) of a resident whose eyes are at <paramref name="eyes"/> and body
        /// turned <paramref name="body"/>, to look at <paramref name="target"/>: nothing beyond <see cref="LookReach"/> or behind it.
        /// </summary>
        public static Vector2 HeadTurn(Vector3 eyes, Quaternion body, Vector3 target)
        {
            var d = Quaternion.Inverse(body) * (target - eyes);
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat > LookReach || flat < 0.2f) return Vector2.zero;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(yaw) > SeesAround) return Vector2.zero;
            float pitch = -Mathf.Atan2(d.y, flat) * Mathf.Rad2Deg;
            return new Vector2(Mathf.Clamp(yaw, -MaxYaw, MaxYaw), Mathf.Clamp(pitch, -MaxPitch, MaxPitch));
        }
    }
}
