using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// What the house does to a voice between a mouth and the listener's ears (<see cref="VoiceAcoustics"/>): duller and
    /// quieter through walls and slabs, ringing with the speaker's room (a tiled toilet, a hall, the sewer). Held by a
    /// voice's source — a player's (<see cref="VoicePlayback"/>) or a talking robot's (<see cref="RobotMouth"/>) — with
    /// its filters; the gain and the low-pass are the owner's to glide.
    /// </summary>
    public sealed class PlaceAcoustics
    {
        readonly AudioEchoFilter m_Echo;
        readonly AudioReverbFilter m_Reverb;
        VoiceSpace m_Space = (VoiceSpace)255;
        float m_Decay = -1f;

        public PlaceAcoustics(AudioEchoFilter echo, AudioReverbFilter reverb)
        {
            m_Echo = echo;
            m_Reverb = reverb;
        }

        /// <summary>
        /// What the walls and slabs between <paramref name="mouth"/> and <paramref name="ears"/> leave of a voice: its
        /// volume share and low-pass cutoff (Hz). Furniture does not muffle a voice.
        /// </summary>
        public static void Through(Vector3 mouth, Vector3 ears, VoiceSettings s, out float volume, out float cutoff)
        {
            var hearing = Tuning.Perception.Hearing;
            float transmission = Vector3.Distance(mouth, ears) < 0.3f ? 1f : Perception.SoundTransmission(mouth, ears, hearing, furniture: false);
            transmission *= SoundMufflers.Source(mouth); // (a voice in a thumper's field dies there; the listener's own field is the ears' muffle)
            VoiceAcoustics.Blocked(transmission, s, out volume, out cutoff, hearing.Wall);
        }

        /// <summary>No ring: the filters off (a voice over the radio, at the ear); the room's ring comes back with <see cref="Ring"/>.</summary>
        public void Dry()
        {
            if (m_Reverb != null) m_Reverb.enabled = false;
            if (m_Echo != null) m_Echo.enabled = false;
            m_Space = (VoiceSpace)255;
        }

        /// <summary>The ring of the room <paramref name="mouth"/> is in, by its kind and size (unchanged: nothing is set).</summary>
        public void Ring(Vector3 mouth, VoiceSettings s)
        {
            VoiceSpace space;
            float area = 20f, height = LevelMetrics.FloorHeight;
            var layout = ActiveLevel.Layout;
            if (mouth.y < LevelLayout.Underground) { space = VoiceSpace.Tunnel; area = 60f; height = 4f; }
            else if (layout == null) space = VoiceSpace.Outdoors;
            else
            {
                var room = layout.RoomAt(mouth + Vector3.up * 0.3f);
                if (room == null) space = VoiceSpace.Outdoors;
                else
                {
                    space = VoiceAcoustics.SpaceOf(room.Type);
                    area = room.Area;
                    height = Mathf.Max(1, room.Levels) * LevelMetrics.FloorHeight;
                }
            }
            var r = VoiceAcoustics.ReverbOf(space, area, height, s.Reverb);
            if (space == m_Space && Mathf.Abs(r.Decay - m_Decay) < 0.05f) return;
            m_Space = space;
            m_Decay = r.Decay;
            Apply(r);
        }

        void Apply(VoiceReverb r)
        {
            if (m_Reverb != null)
            {
                m_Reverb.enabled = !r.IsDry;
                if (!r.IsDry)
                {
                    m_Reverb.reverbPreset = AudioReverbPreset.User;
                    m_Reverb.dryLevel = 0f;
                    m_Reverb.room = r.Room;
                    m_Reverb.roomHF = r.RoomHF;
                    m_Reverb.roomLF = 0f;
                    m_Reverb.decayTime = r.Decay;
                    m_Reverb.decayHFRatio = 0.6f;
                    m_Reverb.reflectionsLevel = r.Reflections;
                    m_Reverb.reflectionsDelay = 0.01f;
                    m_Reverb.reverbLevel = r.Reverb;
                    m_Reverb.reverbDelay = 0.02f;
                    m_Reverb.diffusion = r.Diffusion;
                    m_Reverb.density = r.Density;
                }
            }
            if (m_Echo != null)
            {
                m_Echo.enabled = r.EchoDelay > 0f;
                if (m_Echo.enabled)
                {
                    m_Echo.delay = r.EchoDelay * 1000f;
                    m_Echo.decayRatio = r.EchoDecay;
                    m_Echo.wetMix = r.EchoWet;
                    m_Echo.dryMix = 1f;
                }
            }
        }
    }
}
