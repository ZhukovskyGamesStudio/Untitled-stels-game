using Stealth.Audio;
using Stealth.Level;

namespace Stealth.Player
{
    /// <summary>
    /// How far robots hear a thing being used (pure): whatever makes a sound for the players makes a noise for the robots with
    /// ears (the play of 2026-12-24). Metres, by <see cref="NoiseSettings"/>; 0 — nothing to hear, or its noise is made elsewhere.
    /// </summary>
    public static class UseNoise
    {
        public static float Radius(UseKind kind, NoiseSettings s) => kind switch
        {
            UseKind.StoragePart or UseKind.Clothes or UseKind.CarSeat => s.FurnitureRadius,
            UseKind.Door or UseKind.DoorLock or UseKind.KeyDoor or UseKind.Safe or UseKind.VaultConsole or UseKind.CarDoor or UseKind.CarOut => s.DoorRadius,
            UseKind.LightSwitch or UseKind.Lamp or UseKind.ExitButton or UseKind.LiftCall or UseKind.LiftFloor or UseKind.Overload => s.SwitchRadius,
            UseKind.Crate => s.RummageRadius,
            UseKind.VaultDoor or UseKind.Cage or UseKind.ShaftHatch or UseKind.VentGrille or UseKind.VentGrate or UseKind.GateLever or UseKind.CarHopper => s.HeavyRadius,
            UseKind.CarCargo => s.ItemRadius,
            UseKind.FurnitureHit => s.FurnitureHitRadius,
            // the med table and the panic button are heard by their GameSound, a keypad by its keys, a dryer by its own roar;
            // the car's terminal speaks to whoever asks it, the robots do not come for it (it tells the team what to do next: asking
            // must cost nothing); the rest is a menu, a camp's or no sound at all
            _ => 0f,
        };

        public static float Radius(GameSound sound, NoiseSettings s) => sound switch
        {
            GameSound.Craft => s.RummageRadius,
            GameSound.Stun => s.HeavyRadius,
            _ => s.ItemRadius,
        };
    }
}
