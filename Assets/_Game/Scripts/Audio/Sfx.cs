using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// What game code calls to make a sound: <c>Sfx.At(Sfx.Bank?.Pickup, position)</c>. Plays through the scene's
    /// <see cref="AudioDirector"/>; without one (tests, tools) every call is a no-op.
    /// </summary>
    public static class Sfx
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static AudioDirector TheAudioDirector => AudioDirector.Instance;

        public enum Group { Robots, Items, Footsteps, Ui }

        public static SoundBank Bank => TheAudioDirector != null ? TheAudioDirector.Bank : null;

        /// <summary>How much of a sound at this point the listener hears through the walls and floors, 0–1 (1 without audio).</summary>
        public static float Muffle(Vector3 position) => TheAudioDirector != null ? TheAudioDirector.Muffle(position) : 1f;

        /// <summary>A one-shot in the world (3D).</summary>
        public static void At(AudioClip clip, Vector3 position, float volume = 1f, Group group = Group.Robots, float pitch = 1f)
        {
            if (clip != null && TheAudioDirector != null) TheAudioDirector.PlayAt(clip, position, volume, group, pitch);
        }

        /// <summary>A device's spoken line (its earlier one is cut; the robots wait for it and the siren drops under it).</summary>
        public static void Line(RobotMouth mouth, AudioClip clip)
        {
            if (clip != null && mouth != null && TheAudioDirector != null) TheAudioDirector.SayLine(mouth, clip);
        }

        /// <summary>A one-shot without a position (interface, things that happen to you).</summary>
        public static void Ui(AudioClip clip, float volume = 1f, Group group = Group.Ui)
        {
            if (clip != null && TheAudioDirector != null) TheAudioDirector.PlayFlat(clip, volume, group);
        }
    }
}
