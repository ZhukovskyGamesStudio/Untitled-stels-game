using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// The echoing radio's second voice (a child of the Player prefab, off for every other radio): plays what
    /// <see cref="VoicePlayback"/> plays, at the same moment, from another place — one room of the house, the same for the whole
    /// house and on every peer (<see cref="RadioRules.EchoRoom"/>); with no house round, a few steps aside of the speaker.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoiceTwin : MonoBehaviour
    {
        /// <summary>Metres over the room's floor, and how far aside of the speaker where there are no rooms.</summary>
        const float Height = 1.5f, Aside = 12f;

        [SerializeField] internal AudioSource Source;
        [SerializeField] internal AudioLowPassFilter LowPass;
        [SerializeField] internal AudioEchoFilter Echo;
        [SerializeField] internal AudioReverbFilter Reverb;

        VoiceOutlet m_Outlet;

        void Awake() => m_Outlet = new VoiceOutlet(Source, LowPass, Echo, Reverb, AudioSettings.outputSampleRate);

        void OnEnable() => m_Outlet.Play();

        void OnDisable() => m_Outlet.Stop();

        internal void Write(float[] src, int count) => m_Outlet.Write(src, count);

        /// <summary>Once a frame, while its player carries the echoing radio.</summary>
        internal void Step(ulong player, Vector3 speaker, VoiceSettings s, RadioSettings radio, float dt)
        {
            transform.position = Place(player, speaker);
            m_Outlet.Step(transform.position, s, radio, dt);
        }

        static Vector3 Place(ulong player, Vector3 speaker)
        {
            var layout = ActiveLevel.Layout;
            var rooms = layout?.Plan?.Rooms;
            int room = rooms == null ? -1 : RadioRules.EchoRoom(layout.Seed, player, rooms.Count);
            return room >= 0 ? rooms[room].Center + Vector3.up * Height
                : speaker + Quaternion.Euler(0f, player % 360 * 137f, 0f) * Vector3.forward * Aside;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Outlet == null) System.Array.Clear(data, 0, data.Length);
            else m_Outlet.Fill(data, channels);
        }
    }
}
