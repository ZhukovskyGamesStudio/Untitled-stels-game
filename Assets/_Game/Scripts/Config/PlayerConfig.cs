using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>Everything about how the player moves, survives and makes noise. Edit Data/Config/Player.asset.</summary>
    [CreateAssetMenu(menuName = "Stealth/Config/Player", fileName = "Player")]
    public class PlayerConfig : ScriptableObject
    {
        [SerializeField] internal MovementSettings Movement = new();
        public StaminaSettings Stamina = new();
        [SerializeField] internal HealthSettings Health = new();
        [Tooltip("Hurt legs and lungs: what they do to the body.")]
        [SerializeField] internal TraumaSettings Traumas = new();
        [Tooltip("Knocked out and held: freeing a teammate, a lone player's way back, the carriers.")]
        [SerializeField] internal CaptiveSettings Captive = new();
        [Tooltip("Nets, stuns, the muddled head, goo, smoke.")]
        [SerializeField] internal AilmentSettings Ailments = new();
        [SerializeField] internal NoiseSettings Noise = new();
        [SerializeField] internal GasSettings Gas = new();
        [Tooltip("Holding E: reviving teammates and hacking.")]
        [SerializeField] internal InteractionSettings Interaction = new();
        [Tooltip("The hands on the things used: how fast they go to a door or a key, how long a use waits for them.")]
        [SerializeField] internal HandWorkSettings HandWork = new();
        [Tooltip("Knocking a piece of furniture open with one blow (its own key): how long it takes, how far what lay inside flies.")]
        [SerializeField] internal FurnitureHitSettings FurnitureHit = new();
        [Tooltip("Pings, marking robots, how far the map reveals.")]
        [SerializeField] internal TeamSettings Team = new();
        [Tooltip("Smoothing of edges over time (temporal anti-aliasing).")]
        [SerializeField] internal SmoothingSettings Picture = new();
        [Tooltip("How far the head turns with the body held: on the shaft's ladder, in a seat of the car.")]
        [SerializeField] internal LookSettings Look = new();
    }
}
