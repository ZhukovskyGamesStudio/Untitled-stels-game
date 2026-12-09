using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>A sound the server tells every peer to play (<see cref="Stealth.Game.IGameLink.BroadcastSound"/>): what is heard of something only it decides.</summary>
    public enum GameSound : byte { Craft, Heal, Bandage, Drink, Stun }
}
