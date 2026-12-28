using System;
using System.Collections.Concurrent;
using System.Threading;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Audio
{
    /// <summary>
    /// This peer's microphone (on the AudioDirector prefab): reads it in 10 ms blocks, resamples to 48 kHz, removes the
    /// noise (RNNoise, which also says whether a frame is voice), opens the gate by voice or by the push-to-talk key
    /// (<see cref="VoiceGate"/>), evens out the level (<see cref="VoiceGain"/>), encodes 20 ms Opus frames and hands them
    /// to <see cref="VoiceHub"/>. Runs while there is a local player, or while the settings page tests the microphone.
    /// Two of the radios spoil the voice on its way out (<see cref="Send"/>): the dynamo one drops the frames its charge does not carry
    /// (<see cref="RadioDynamo"/>), the jamming one holds some lines and repeats some (<see cref="RadioJam"/>).
    /// The main thread only reads the microphone and sends what came out: the rest runs on a worker thread of its own
    /// (2026-12-03: RNNoise listening to a quiet room was ~0.3–0.4 ms of every frame on the main thread).
    /// </summary>
    public class VoiceCapture : MonoBehaviour
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        public static VoiceCapture Instance { get; private set; }

        /// <summary>The settings page is open: run the microphone for its level meter even in the menu.</summary>
        public static bool Testing { get; set; }

        /// <summary>The microphone's level after noise suppression, before gain (dBFS, smoothed for the meter).</summary>
        public float LevelDb => m_LevelDb;
        /// <summary>The gate is open: this player is being heard.</summary>
        public bool Transmitting { get; private set; }
        public bool Running => m_Clip != null;

        /// <summary>Seconds after the last word that Space still turns the dynamo: a breath between words must not make its next press a jump.</summary>
        const float CrankLinger = 0.8f;
        float m_TalkedAt = float.NegativeInfinity;

        /// <summary>This player talks over the dynamo radio now: Space turns the dynamo (and does not jump).</summary>
        public static bool CranksRadio => Instance != null && Time.unscaledTime - Instance.m_TalkedAt < CrankLinger && LocalPlayer is { } me && me.LoadoutRadio == RadioKind.Dynamo;

        // the radio's faults that happen before the voice is sent
        readonly RadioDynamo m_Dynamo = new();
        readonly RadioJam m_Jam = new();
        readonly System.Random m_Rng = new();

        string m_Device;
        int m_Version = -1;
        AudioClip m_Clip;
        int m_Rate, m_Block, m_ReadPos;
        VoiceDenoiser m_Denoiser;
        VoiceEncoder m_Encoder;

        // ---- handed between the threads
        /// <summary>A 10 ms block of the microphone with the settings and the key as they were when it was read.</summary>
        struct Block
        {
            public float[] Data { get; init; }
            public VoiceMode Mode { get; init; }
            public bool Key { get; init; }
            public bool Suppress { get; init; }
            public float Sensitivity { get; init; }
        }

        /// <summary>An encoded packet, ready to send, and the level it was spoken at.</summary>
        struct Packet
        {
            public byte[] Data { get; init; }
            public int Length { get; init; }
            public float Raw { get; init; }
        }

        readonly ConcurrentQueue<Block> m_Blocks = new();
        readonly ConcurrentQueue<Packet> m_Packets = new();
        readonly ConcurrentBag<float[]> m_FreeBlocks = new();
        readonly ConcurrentBag<byte[]> m_FreePackets = new();
        Thread m_Worker;
        AutoResetEvent m_Wake;
        volatile bool m_Quit;
        volatile bool m_Open;
        volatile bool m_Failed;
        volatile float m_LevelDb = VoiceLevel.Silence;
        VoiceSettings m_Settings;
        ushort m_Seq; // the main thread's: the frames that left

        // ---- the worker's own (touched by the main thread only while no worker runs)
        float[] m_Resampled;
        VoiceResampler m_In;
        readonly float[] m_Acc = new float[4096];
        int m_AccCount;
        readonly float[] m_Half = new float[VoiceNative.DenoiseFrame];
        readonly float[] m_Probe = new float[VoiceNative.DenoiseFrame];
        readonly float[] m_Frame = new float[VoiceNative.Frame];
        int m_FrameFill;
        float m_FrameProb;
        readonly byte[] m_Opus = new byte[VoicePacket.MaxPayload];
        readonly VoiceGate m_Gate = new();
        readonly VoiceGain m_Gain = new();

        void Awake() => Instance = this;

        void OnDestroy()
        {
            StopMic();
            m_Denoiser?.Dispose();
            m_Encoder?.Dispose();
            if (Instance == this) Instance = null;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("VoiceCapture.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            bool want = !m_Failed && VoiceNative.Available && VoicePrefs.Mode != VoiceMode.Off
                && (Testing || LocalPlayer != null) && PollMicrophone();
            if (!want)
            {
                StopMic();
                return;
            }
            if (m_Clip == null || m_Version != VoicePrefs.Version && m_Device != PickDevice()) StartMic();
            m_Version = VoicePrefs.Version;
            if (m_Clip == null) return;
            Pump();
            if (CranksRadio && Controls.Pressed(GameAction.Jump))
            {
                m_Dynamo.Crank(Tuning.Audio.Radio);
                Sfx.Ui(SoundBank.Any(Sfx.Bank?.WorkScrew), 0.7f, Sfx.Group.Items);
            }
            Send();
        }

        static bool s_HasMic;
        static float s_NextMicCheck;

        /// <summary>Whether any microphone is plugged in, asked of the system once a second (the list allocates) and kept.</summary>
        static bool PollMicrophone()
        {
            if (Time.unscaledTime >= s_NextMicCheck)
            {
                s_NextMicCheck = Time.unscaledTime + 1f;
                s_HasMic = Microphone.devices.Length > 0;
            }
            return s_HasMic;
        }

        static string PickDevice()
        {
            string d = VoicePrefs.Device;
            return !string.IsNullOrEmpty(d) && Array.IndexOf(Microphone.devices, d) >= 0 ? d : null;
        }

        void StartMic()
        {
            StopMic();
            m_Device = PickDevice();
            Microphone.GetDeviceCaps(m_Device, out int min, out int max);
            m_Rate = min == 0 && max == 0 ? VoiceNative.SampleRate : Mathf.Clamp(VoiceNative.SampleRate, min, max);
            m_Rate -= m_Rate % 100; // whole 10 ms blocks: they never straddle the end of the 1 s loop
            m_Clip = Microphone.Start(m_Device, true, 1, m_Rate);
            if (m_Clip == null) return;
            m_Rate = m_Clip.frequency;
            m_Block = m_Rate / 100;
            m_In = new VoiceResampler(m_Rate, VoiceNative.SampleRate);
            m_Resampled = new float[m_In.MaxOut(m_Block)];
            while (m_FreeBlocks.TryTake(out _)) { } // (blocks of the old rate)
            m_ReadPos = 0;
            m_AccCount = m_FrameFill = 0;
            m_FrameProb = 0f;
            m_Denoiser ??= new VoiceDenoiser();
            m_Settings = Tuning.Audio.Voice;
            m_Encoder ??= new VoiceEncoder(m_Settings.Bitrate, m_Settings.PacketLoss);
            m_Gate.Reset();
            m_Open = false;
            m_Quit = false;
            m_Wake = new AutoResetEvent(false);
            m_Worker = new Thread(Work) { IsBackground = true, Name = "Voice capture", Priority = System.Threading.ThreadPriority.AboveNormal };
            m_Worker.Start();
            Debug.Log($"[Voice] microphone '{m_Device ?? "default"}' at {m_Rate} Hz");
        }

        void StopMic()
        {
            if (ReferenceEquals(m_Clip, null) && m_Worker == null) return; // (a clip destroyed under us still stops the worker)
            if (m_Worker != null)
            {
                m_Quit = true;
                m_Wake.Set();
                m_Worker.Join();
                m_Worker = null;
                m_Wake.Dispose();
                m_Wake = null;
            }
            while (m_Blocks.TryDequeue(out var b)) m_FreeBlocks.Add(b.Data);
            while (m_Packets.TryDequeue(out var p)) m_FreePackets.Add(p.Data);
            m_Jam.Clear();
            if (m_Clip != null) Microphone.End(m_Device);
            m_Clip = null;
            Transmitting = m_Open = false;
            m_TalkedAt = float.NegativeInfinity;
            m_LevelDb = VoiceLevel.Silence;
        }

        /// <summary>Main thread: the microphone's new 10 ms blocks go to the worker.</summary>
        void Pump()
        {
            int pos = Microphone.GetPosition(m_Device);
            if (pos < 0) return;
            int samples = m_Clip.samples;
            int available = pos - m_ReadPos;
            if (available < 0) available += samples;
            if (available > samples / 2) // fell behind (a hitch): skip to now
            {
                m_ReadPos = (pos - pos % m_Block - m_Block + samples) % samples;
                available = m_Block;
            }
            if (available < m_Block) return;
            // the settings and the key once a frame (the worker must not touch PlayerPrefs or the input system)
            var mode = VoicePrefs.Mode;
            bool key = Controls.Held(GameAction.PushToTalk), suppress = VoicePrefs.NoiseSuppression;
            float sensitivity = VoicePrefs.Sensitivity;
            while (available >= m_Block)
            {
                if (!m_FreeBlocks.TryTake(out var data) || data.Length != m_Block) data = new float[m_Block];
                m_Clip.GetData(data, m_ReadPos);
                m_ReadPos = (m_ReadPos + m_Block) % samples;
                available -= m_Block;
                m_Blocks.Enqueue(new Block { Data = data, Mode = mode, Key = key, Suppress = suppress, Sensitivity = sensitivity });
            }
            m_Wake.Set();
        }

        /// <summary>Main thread: what the worker has encoded goes out — as this player's radio lets it.</summary>
        void Send()
        {
            var me = LocalPlayer;
            Transmitting = m_Open && me != null;
            if (Transmitting) m_TalkedAt = Time.unscaledTime;
            while (m_Packets.TryDequeue(out var p))
            {
                if (me != null)
                    switch (me.LoadoutRadio)
                    {
                        case RadioKind.Dynamo:
                            if (m_Dynamo.Spend(VoiceMemory.FrameSeconds)) SendOut(me, p.Data, p.Length, p.Raw);
                            break;
                        case RadioKind.Jam:
                            m_Jam.Say(p.Data, p.Length, p.Raw, Time.unscaledTimeAsDouble, m_Rng, Tuning.Audio.Radio);
                            break;
                        default:
                            SendOut(me, p.Data, p.Length, p.Raw);
                            break;
                    }
                m_FreePackets.Add(p.Data);
            }
            if (me == null) { m_Jam.Clear(); return; }
            while (m_Jam.Next(Time.unscaledTimeAsDouble, Tuning.Audio.Radio, out var held))
            {
                SendOut(me, held.Data, held.Length, held.Raw);
                m_Jam.Done(held);
            }
        }

        /// <summary>
        /// A frame really leaves: it is numbered now (what the radio held back or dropped leaves no holes for the listeners to
        /// wait for), and the robots hear this player at this moment.
        /// </summary>
        void SendOut(PlayerController me, byte[] data, int length, float raw)
        {
            VoicePacket.Stamp(data, m_Seq++);
            VoiceHub.SendLocal(data, length);
            me.Noise.ShowNoise(VoiceNoise.Radius(raw, m_Settings));
        }

        /// <summary>The worker thread: blocks in, packets out, until told to stop.</summary>
        void Work()
        {
            try
            {
                while (!m_Quit)
                {
                    m_Wake.WaitOne(200);
                    while (!m_Quit && m_Blocks.TryDequeue(out var b))
                    {
                        Process(b);
                        m_FreeBlocks.Add(b.Data);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                m_Failed = true; // (the main thread stops the microphone: nothing would take its blocks)
            }
        }

        void Process(in Block b)
        {
            int n = m_In.Process(b.Data, 0, b.Data.Length, m_Resampled, 0);
            n = Math.Min(n, m_Acc.Length - m_AccCount);
            Array.Copy(m_Resampled, 0, m_Acc, m_AccCount, n);
            m_AccCount += n;
            while (m_AccCount >= VoiceNative.DenoiseFrame)
            {
                Array.Copy(m_Acc, 0, m_Half, 0, VoiceNative.DenoiseFrame);
                m_AccCount -= VoiceNative.DenoiseFrame;
                Array.Copy(m_Acc, VoiceNative.DenoiseFrame, m_Acc, 0, m_AccCount);
                Half(b);
            }
        }

        void Half(in Block b)
        {
            float prob;
            if (b.Suppress) prob = m_Denoiser.Process(m_Half);
            else
            {
                Array.Copy(m_Half, m_Probe, m_Half.Length);
                prob = m_Denoiser.Process(m_Probe); // only its voice detection
            }
            Array.Copy(m_Half, 0, m_Frame, m_FrameFill, m_Half.Length);
            m_FrameFill += m_Half.Length;
            m_FrameProb = Math.Max(m_FrameProb, prob);
            if (m_FrameFill < VoiceNative.Frame) return;
            Frame(b);
            m_FrameFill = 0;
            m_FrameProb = 0f;
        }

        void Frame(in Block b)
        {
            const float dt = VoiceNative.Frame / (float)VoiceNative.SampleRate;
            var s = m_Settings;
            float raw = VoiceLevel.RmsDb(m_Frame, 0, m_Frame.Length);
            float level = m_LevelDb;
            m_LevelDb = raw > level ? raw : Math.Max(raw, level - 30f * dt);
            bool open = m_Gate.Step(b.Mode, b.Key, m_FrameProb, raw, b.Sensitivity, dt, s);
            m_Gain.Process(m_Frame, 0, m_Frame.Length, raw, open && m_FrameProb >= s.VoiceProbability, dt, s);
            m_Open = open;
            if (!open) return;
            int n = m_Encoder.Encode(m_Frame, m_Opus);
            if (n <= 0 || n > VoicePacket.MaxPayload) return;
            if (!m_FreePackets.TryTake(out var packet)) packet = new byte[VoicePacket.MaxSize];
            int length = VoicePacket.Write(packet, 0, raw, m_Opus, n); // (numbered when it is sent)
            m_Packets.Enqueue(new Packet { Data = packet, Length = length, Raw = raw });
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
            Testing = default;
            s_HasMic = default;
            s_NextMicCheck = default;
        }
    }
}
