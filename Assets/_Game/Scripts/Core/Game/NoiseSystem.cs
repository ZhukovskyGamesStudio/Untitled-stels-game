using System;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>
    /// Server-side noise events. Robots with microphones subscribe to them.
    /// Footsteps and laughing (gas) emit noise; the voice chat (VoiceHub) emits <see cref="EmitVoiceServer"/> with a
    /// radius from the speaker's microphone level.
    /// </summary>
    public static class NoiseSystem
    {
        /// <summary>position, radius (meters), source client id</summary>
        public static readonly Signal<Vector3, float, ulong> OnNoise = new();

        public const ulong NoSource = ulong.MaxValue;

        /// <summary>A player's voice in the chat (VoiceHub): devices with microphones listen only to these.</summary>
        public static readonly Signal<Vector3, float, ulong> OnVoice = new();

        /// <summary>An alarm's siren or speaker (position, radius): robots with ears hear it, but it does not pull one off a check or a chase.</summary>
        public static readonly Signal<Vector3, float> OnSiren = new();

        /// <summary>An alarm sounding at <paramref name="position"/> (<see cref="OnSiren"/>).</summary>
        public static void EmitSirenServer(Vector3 position, float radius)
        {
            if (radius <= 0f) return;
            OnSiren.Raise(position, radius);
        }

        public static void EmitServer(Vector3 position, float radius, ulong sourceClientId = NoSource)
        {
            if (radius <= 0f) return;
            OnNoise.Raise(position, radius, sourceClientId);
        }

        /// <summary>A talking player: a noise for the robots like any other, and a voice for the devices' microphones.</summary>
        public static void EmitVoiceServer(Vector3 position, float radius, ulong sourceClientId)
        {
            if (radius <= 0f) return;
            OnNoise.Raise(position, radius, sourceClientId);
            OnVoice.Raise(position, radius, sourceClientId);
        }
    }
}
