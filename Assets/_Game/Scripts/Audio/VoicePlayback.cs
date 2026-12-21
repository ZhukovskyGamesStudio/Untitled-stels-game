using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// Plays one player's voice from their mouth (a child of the Player prefab): the jitter buffer puts the frames in
    /// order, Opus decodes them (and rebuilds lost ones), and the audio thread multiplies a looping flat clip by the voice —
    /// so Unity pans it in 3D like any sound — then the low-pass, echo and reverb filters after it make it sound where it
    /// is: duller and quieter behind walls and slabs, ringing in a tiled toilet, booming in the sewer
    /// (<see cref="VoiceAcoustics"/>). The owner never hears their own voice. A listener who hears backwards (the nurse's
    /// sedative, <see cref="PlayerController.HearsBackwards"/>) gets every voice phrase by phrase from its end
    /// (<see cref="VoiceReverser"/>).
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class VoicePlayback : MonoBehaviour
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [Tooltip("Plays the flat clip the voice is multiplied into (3D, flat rolloff: the gain is ours).")]
        [SerializeField] internal AudioSource Source;
        [Tooltip("Dulls the voice behind walls.")]
        [SerializeField] internal AudioLowPassFilter LowPass;
        [Tooltip("Slap-back echo in tunnels.")]
        [SerializeField] internal AudioEchoFilter Echo;
        [Tooltip("The ring of the speaker's room.")]
        [SerializeField] internal AudioReverbFilter Reverb;
        [SerializeField] internal PlayerController Owner;

        VoiceJitter m_Jitter;
        readonly VoiceCushion m_Cushion = new();
        VoiceDecoder m_Decoder;
        VoiceRing m_Ring;
        VoiceResampler m_Resampler;
        // heard backwards: the decoded voice goes through the reverser; how much of it real playback would still hold
        // (samples) paces the decoding, since the ring is fed with the turned phrases instead
        VoiceReverser m_Reverser;
        bool m_Backwards;
        float m_Paced;
        readonly float[] m_Pcm = new float[VoiceNative.Frame];
        float[] m_Out;
        readonly byte[] m_Packet = new byte[VoicePacket.MaxPayload];
        int m_OutRate, m_DspBuffer;
        float m_NextAcoustics;
        // what the acoustics last measured, and the gain and muffling gliding towards it (VoiceSettings.Smoothing)
        float m_TargetGain, m_TargetCutoff = 22000f, m_SmoothGain, m_SmoothCutoff = 22000f;
        volatile float m_Gain;
        float m_GainNow; // audio thread
        PlaceAcoustics m_Place; // the walls and the room's ring


        /// <summary>Loudness of what is playing now (0..1, smoothed): the HUD shows who is talking.</summary>
        public float Level { get; private set; }

        void Awake()
        {
            if (!VoiceNative.Available)
            {
                if (Source != null) Source.enabled = false; // the flat clip must never reach the speakers on its own
                enabled = false;
                return;
            }
            m_OutRate = AudioSettings.outputSampleRate;
            AudioSettings.GetDSPBufferSize(out m_DspBuffer, out _);
            m_Jitter = new VoiceJitter();
            m_Decoder = new VoiceDecoder();
            m_Ring = new VoiceRing(m_OutRate / 2);
            m_Resampler = new VoiceResampler(VoiceNative.SampleRate, m_OutRate);
            m_Out = new float[m_Resampler.MaxOut(VoiceNative.Frame)];
        }

        void OnEnable()
        {
            if (Source != null && m_Ring != null) { Source.enabled = true; if (!Source.isPlaying) Source.Play(); }
        }

        void OnDisable()
        {
            if (Source != null) Source.enabled = false; // without this filter the flat clip would play as is
        }

        void OnDestroy() => m_Decoder?.Dispose();

        /// <summary>A frame of this player's voice arrived.</summary>
        public void Push(ushort sequence, byte[] buffer, int offset, int length)
        {
            if (!enabled || m_Jitter == null || (Owner != null && Owner.IsOwner)) return;
            m_Jitter.Push(sequence, buffer, offset, length);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("VoicePlayback.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var s = Tuning.Audio.Voice;
            float dt = Time.unscaledDeltaTime;
            // Decode only as much as the audio thread will play before the next frame (and a frame's worth more): the rest of
            // the cushion waits in the jitter buffer, where a late packet still has its turn. A frame that has not come is
            // given up on (concealed) only when what is decoded would run out before the next Update.
            int frame = m_OutRate / 50;
            int low = Mathf.Max(m_DspBuffer * 2, (int)(m_OutRate * Mathf.Min(dt, 0.1f) * 1.5f));
            int want = low + frame;
            m_Cushion.Update(m_Jitter.Late, dt, s.JitterCalm, s.JitterGrow);
            int cushion = m_Cushion.Frames(s.JitterFrames, s.JitterMax);
            var me = LocalPlayer;
            bool backwards = me != null && me != Owner && me.HearsBackwards; // (the lure relay's faked voice too: it has no owner)
            if (backwards != m_Backwards)
            {
                m_Backwards = backwards;
                m_Paced = backwards ? m_Ring.Count : 0f; // (what straight playback still holds: the jitter cushion is not drained at the switch)
                if (backwards) m_Reverser ??= new VoiceReverser(m_OutRate);
                m_Reverser?.Clear(); // (what was held is dropped: a phrase half heard one way does not end the other)
            }
            if (backwards) m_Paced = Mathf.Max(0f, m_Paced - m_OutRate * Mathf.Min(dt, 0.1f));
            float peak = 0f;
            int buffered = backwards ? (int)m_Paced : m_Ring.Count;
            for (int guard = 0; guard < 8 && buffered < want; guard++)
            {
                var kind = m_Jitter.Pop(m_Packet, out int length, cushion, s.JitterMax, buffered < low);
                if (kind == VoiceFrame.None) break;
                int n = kind switch
                {
                    VoiceFrame.Packet => m_Decoder.Decode(m_Packet, length, m_Pcm, false),
                    VoiceFrame.Fec => m_Decoder.Decode(m_Packet, length, m_Pcm, true),
                    _ => m_Decoder.Decode(null, 0, m_Pcm, false),
                };
                if (n <= 0) continue;
                for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(m_Pcm[i]));
                int o = m_Resampler.Process(m_Pcm, 0, n, m_Out, 0);
                if (backwards)
                {
                    m_Reverser.Feed(m_Out, 0, o);
                    m_Paced += o;
                }
                else m_Ring.Write(m_Out, 0, o);
                buffered = backwards ? (int)m_Paced : m_Ring.Count;
            }
            if (backwards)
            {
                // a phrase that ended is turned round, and as much of it as playback wants goes out, its end first
                m_Reverser.Tick(dt, s.BackwardsPhrase, s.BackwardsPause);
                for (int room = want - m_Ring.Count; room > 0; room = want - m_Ring.Count)
                {
                    int turned = m_Reverser.Read(m_Out, 0, Mathf.Min(room, m_Out.Length));
                    if (turned == 0) break;
                    m_Ring.Write(m_Out, 0, turned);
                }
            }
            Level = Mathf.Max(peak, Level - dt * 2f);

            if (Time.unscaledTime >= m_NextAcoustics)
            {
                m_NextAcoustics = Time.unscaledTime + s.AcousticsEvery;
                UpdateAcoustics(s);
            }
            // glide to what the acoustics measured: stepping behind a wall dulls and quietens the voice smoothly (the
            // cutoff in octaves, as the ear hears it)
            m_SmoothGain = VoiceAcoustics.Follow(m_SmoothGain, m_TargetGain, dt, s.Smoothing);
            m_SmoothCutoff = Mathf.Exp(VoiceAcoustics.Follow(Mathf.Log(m_SmoothCutoff), Mathf.Log(m_TargetCutoff), dt, s.Smoothing));
            m_Gain = m_SmoothGain;
            if (LowPass != null) LowPass.cutoffFrequency = m_SmoothCutoff;
        }

        void UpdateAcoustics(VoiceSettings s)
        {
            Vector3 mouth = transform.position, ears = AudioDirector.Ears;
            PlaceAcoustics.Through(mouth, ears, s, out float blocked, out float cutoff);
            float gain = VoiceAcoustics.DistanceGain(Vector3.Distance(mouth, ears), s) * blocked;
            // the radio in the listener's hand: the voice comes over it from anywhere, as loud and clear as a teammate
            // standing right by — at the ear, no walls, no room ringing round it
            var me = LocalPlayer;
            bool radio = me != null && Owner != null && me != Owner && me.HoldsRadio && !me.Downed;
            if (radio) (gain, cutoff) = VoiceAcoustics.OverRadio(gain, s);
            if (Source != null) Source.spatialBlend = radio ? 0f : 1f;
            m_TargetGain = gain * s.Volume * VoicePrefs.Volume;
            m_TargetCutoff = Mathf.Clamp(cutoff, 10f, 22000f);
            m_Place ??= new PlaceAcoustics(Echo, Reverb);
            if (radio) m_Place.Dry();
            else m_Place.Ring(mouth, s);
        }

        // The audio thread: the source plays a constant 1, already panned and spread by Unity; multiplying it by the voice
        // gives the voice where the speaker stands. Runs before the filters below it on the object.
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Ring == null)
            {
                System.Array.Clear(data, 0, data.Length);
                return;
            }
            float target = m_Gain, g = m_GainNow;
            for (int i = 0; i < data.Length; i += channels)
            {
                m_Ring.Read(out float v);
                g += (target - g) * 0.002f; // ~10 ms glide: no clicks when a door closes between us
                v *= g;
                for (int c = 0; c < channels; c++) data[i + c] *= v;
            }
            m_GainNow = g;
        }
    }
}
