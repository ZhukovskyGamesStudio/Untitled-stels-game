using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// Plays one player's voice from their mouth (a child of the Player prefab): the jitter buffer puts the frames in
    /// order, Opus decodes them (and rebuilds lost ones), and the audio thread multiplies a looping flat clip by the voice —
    /// so Unity pans it in 3D like any sound — then the low-pass, echo and reverb filters after it make it sound where it
    /// is: duller and quieter behind walls and slabs, ringing in a tiled toilet, booming in the sewer
    /// (<see cref="VoiceOutlet"/>). Everybody talks over a radio, and its fault is heard in the voice, near by too: the drifting and the
    /// musical one bend it here (<see cref="VoiceShifter"/>), the echoing one plays it from a second place (<see cref="VoiceTwin"/>);
    /// the other two spoil it before it is sent (<see cref="VoiceCapture"/>). The owner never hears their own voice. A listener who hears backwards (the nurse's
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
        [Tooltip("The second place the echoing radio is heard from (none for the relay's faked voice).")]
        [SerializeField] internal VoiceTwin Twin;

        VoiceJitter m_Jitter;
        readonly VoiceCushion m_Cushion = new();
        VoiceDecoder m_Decoder;
        VoiceOutlet m_Outlet;
        VoiceResampler m_Resampler;
        // heard backwards: the decoded voice goes through the reverser; how much of it real playback would still hold
        // (samples) paces the decoding, since the ring is fed with the turned phrases instead
        VoiceReverser m_Reverser;
        bool m_Backwards;
        float m_Paced;
        // the drifting and the musical radio: the voice goes through the shifter on its way (paced the same)
        VoiceShifter m_Shifter;
        PitchFinder m_Finder;
        readonly RadioTune m_Tune = new();
        RadioKind? m_Radio; // (none yet: the first frame sets its way up, whichever radio it is)
        float m_BentPaced;
        readonly float[] m_Bent = new float[VoiceNative.Frame];
        readonly float[] m_Pcm = new float[VoiceNative.Frame];
        float[] m_Out;
        readonly byte[] m_Packet = new byte[VoicePacket.MaxPayload];
        int m_OutRate, m_DspBuffer;

        /// <summary>Loudness of what is playing now (0..1, smoothed): the HUD shows who is talking.</summary>
        public float Level { get; private set; }

        /// <summary>The radio of a voice that is nobody's own (the relay's): the one of whoever it imitates.</summary>
        internal RadioKind FakedRadio;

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
            m_Outlet = new VoiceOutlet(Source, LowPass, Echo, Reverb, m_OutRate);
            m_Resampler = new VoiceResampler(VoiceNative.SampleRate, m_OutRate);
            m_Out = new float[m_Resampler.MaxOut(VoiceNative.Frame)];
        }

        void OnEnable()
        {
            m_Outlet?.Play();
        }

        void OnDisable()
        {
            m_Outlet?.Stop();
            if (Twin != null) Twin.gameObject.SetActive(false);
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
            var radio = Tuning.Audio.Radio;
            float dt = Time.unscaledDeltaTime, passed = m_OutRate * Mathf.Min(dt, 0.1f);
            var me = LocalPlayer;
            bool backwards = me != null && me != Owner && me.HearsBackwards; // (the lure relay's faked voice too: it has no owner)
            var kind = Owner != null ? Owner.LoadoutRadio : FakedRadio;
            SwitchWays(backwards, kind);
            bool bends = RadioRules.Bends(kind), paced = backwards || bends;
            // Decode only as much as the audio thread will play before the next frame (and a frame's worth more): the rest of
            // the cushion waits in the jitter buffer, where a late packet still has its turn. A frame that has not come is
            // given up on (concealed) only when what is decoded would run out before the next Update. The shifter holds some of the
            // voice back to work on: that much more is decoded, out of a cushion as much thicker.
            int frame = m_OutRate / 50;
            int low = Mathf.Max(m_DspBuffer * 2, (int)(passed * 1.5f));
            int want = low + frame;
            int back = bends ? (int)(m_OutRate * VoiceShifter.Latency) : 0;
            m_Cushion.Update(m_Jitter.Late, dt, s.JitterCalm, s.JitterGrow);
            int more = Mathf.CeilToInt(back / (float)frame);
            int cushion = m_Cushion.Frames(s.JitterFrames, s.JitterMax) + more;
            if (paced) m_Paced = Mathf.Max(0f, m_Paced - passed);
            float peak = 0f;
            int buffered = paced ? (int)m_Paced : m_Outlet.Count;
            for (int guard = 0; guard < 12 && buffered < want + back; guard++)
            {
                var got = m_Jitter.Pop(m_Packet, out int length, cushion, s.JitterMax + more, buffered < low + back);
                if (got == VoiceFrame.None) break;
                int n = got switch
                {
                    VoiceFrame.Packet => m_Decoder.Decode(m_Packet, length, m_Pcm, false),
                    VoiceFrame.Fec => m_Decoder.Decode(m_Packet, length, m_Pcm, true),
                    _ => m_Decoder.Decode(null, 0, m_Pcm, false),
                };
                if (n <= 0) continue;
                for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(m_Pcm[i]));
                if (bends)
                {
                    m_Shifter.Feed(m_Pcm, 0, n);
                    if (kind == RadioKind.Music) m_Tune.Step(m_Finder.Find(m_Pcm, 0, n), n / (float)VoiceNative.SampleRate, radio);
                    m_Paced += n * (m_OutRate / (float)VoiceNative.SampleRate);
                }
                else
                {
                    int o = Give(m_Pcm, n, backwards);
                    if (backwards) m_Paced += o;
                }
                buffered = paced ? (int)m_Paced : m_Outlet.Count;
            }
            if (bends) Bend(kind, backwards, want, passed, radio);
            if (backwards)
            {
                // a phrase that ended is turned round, and as much of it as playback wants goes out, its end first
                m_Reverser.Tick(dt, s.BackwardsPhrase, s.BackwardsPause);
                for (int room = want - m_Outlet.Count; room > 0; room = want - m_Outlet.Count)
                {
                    int turned = m_Reverser.Read(m_Out, 0, Mathf.Min(room, m_Out.Length));
                    if (turned == 0) break;
                    Play(turned);
                }
            }
            Level = Mathf.Max(peak, Level - dt * 2f);
            m_Outlet.Step(transform.position, s, radio, dt);
            if (Twin == null) return;
            bool twin = kind == RadioKind.Echo && Owner != null && !Owner.IsOwner;
            if (Twin.gameObject.activeSelf != twin) Twin.gameObject.SetActive(twin);
            if (twin) Twin.Step(Owner.ClientId, transform.position, s, radio, dt);
        }

        /// <summary>
        /// The voice takes another way from here on: the listener began or ceased to hear backwards, the speaker took another radio.
        /// What was held on the old way is dropped (a phrase half heard one way does not end the other); what straight playback
        /// still holds is counted, so the jitter cushion is not drained at the switch.
        /// </summary>
        void SwitchWays(bool backwards, RadioKind kind)
        {
            if (backwards == m_Backwards && kind == m_Radio) return;
            m_Backwards = backwards;
            m_Radio = kind;
            m_Paced = m_BentPaced = m_Outlet.Count;
            if (backwards) m_Reverser ??= new VoiceReverser(m_OutRate);
            m_Reverser?.Clear();
            if (RadioRules.Bends(kind)) m_Shifter ??= new VoiceShifter(VoiceNative.SampleRate);
            if (kind == RadioKind.Music) m_Finder ??= new PitchFinder(VoiceNative.SampleRate);
            m_Shifter?.Clear();
            m_Tune.Clear();
        }

        /// <summary>As much of the voice as playback wants comes out of the shifter, bent the way this radio does it now.</summary>
        void Bend(RadioKind kind, bool backwards, int want, float passed, RadioSettings radio)
        {
            float pitch = m_Tune.Pitch, tempo = 1f;
            if (kind == RadioKind.Drift) (pitch, tempo) = RadioRules.Drift(Session.ServerTime, Owner != null ? Owner.ClientId : 0, radio);
            if (!m_Jitter.Playing) m_Shifter.Rest(); // (the speaker stopped: the last of it may play out)
            m_BentPaced = backwards ? Mathf.Max(0f, m_BentPaced - passed) : m_Outlet.Count;
            for (int guard = 0; guard < 12 && m_BentPaced < want; guard++)
            {
                int ask = Mathf.Clamp((int)((want - m_BentPaced) * VoiceNative.SampleRate / m_OutRate) + 1, 64, m_Bent.Length);
                int n = m_Shifter.Read(m_Bent, 0, ask, pitch, RadioRules.Pace(tempo, m_Shifter.Held, radio));
                if (n == 0) break;
                m_BentPaced += Give(m_Bent, n, backwards);
            }
        }

        /// <summary>The next samples of the voice (48 kHz) go on their way: to the reverser, or to where the voice is heard from.</summary>
        int Give(float[] pcm, int count, bool backwards)
        {
            int n = m_Resampler.Process(pcm, 0, count, m_Out, 0);
            if (backwards) m_Reverser.Feed(m_Out, 0, n);
            else Play(n);
            return n;
        }

        /// <summary>What is in the output buffer is heard from the mouth, and from the echoing radio's second place.</summary>
        void Play(int count)
        {
            m_Outlet.Write(m_Out, count);
            if (Twin != null && Twin.gameObject.activeSelf) Twin.Write(m_Out, count);
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (m_Outlet == null) System.Array.Clear(data, 0, data.Length);
            else m_Outlet.Fill(data, channels);
        }
    }
}
