using Stealth.Configs;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// The dynamo radio's charge, on the speaker's own peer: each press of Space gives a little talking time, every frame sent
    /// uses its own length of it, and with none left nothing is sent. What is not used stays.
    /// </summary>
    public sealed class RadioDynamo
    {
        /// <summary>Seconds of talk left.</summary>
        public float Charge { get; private set; }

        public void Crank(RadioSettings s) => Charge = Mathf.Min(s.ChargeMost, Charge + s.CrankSeconds);

        /// <summary>A frame of <paramref name="seconds"/> wants to go out: whether the charge carries it.</summary>
        public bool Spend(float seconds)
        {
            if (Charge <= 0f) return false;
            Charge = Mathf.Max(0f, Charge - seconds);
            return true;
        }

        public void Clear() => Charge = 0f;
    }
}
