using System;
using System.Collections.Generic;
using Stealth.Configs;

namespace Stealth.Audio
{
    /// <summary>
    /// The jamming radio, on the speaker's own peer (so everyone hears the same): the frames go out in the order they were
    /// said and at the pace of speech, but some lines wait a few seconds first and some are said once more. A line is what is
    /// said between two pauses. Time and randomness come as parameters.
    /// </summary>
    public sealed class RadioJam
    {
        /// <summary>Seconds of one frame, and the pause left before a line that had to queue and before a repeated one.</summary>
        const float FrameSeconds = 0.02f, Between = 0.35f;
        /// <summary>A line shorter than this many frames (a cough) is not repeated.</summary>
        const int ShortestRepeat = 20;

        /// <summary>A frame on its way out: the encoded packet and the level it was spoken at.</summary>
        public struct Frame
        {
            public byte[] Data;
            public int Length;
            public float Raw;
            internal double Due;
        }

        readonly Queue<Frame> m_Out = new();
        readonly List<Frame> m_Line = new();
        readonly Stack<byte[]> m_Free = new();
        double m_LineStart, m_LastSaid = double.NegativeInfinity, m_LastDue = double.NegativeInfinity;
        float m_Delay;
        bool m_Repeat, m_InLine;

        /// <summary>Frames still to go out.</summary>
        public int Waiting => m_Out.Count;

        /// <summary>A frame was said at <paramref name="now"/> (its bytes are copied).</summary>
        public void Say(byte[] data, int length, float raw, double now, Random rng, RadioSettings s)
        {
            if (m_InLine && now - m_LineStart > s.LineLongest) EndLine();
            if (!m_InLine)
            {
                m_InLine = true;
                m_LineStart = now;
                m_Delay = rng.NextDouble() < s.JamChance ? s.JamMin + (float)rng.NextDouble() * Math.Max(0f, s.JamMax - s.JamMin) : 0f;
                m_Repeat = rng.NextDouble() < s.RepeatChance;
                if (m_LastDue + FrameSeconds > now + m_Delay) m_LastDue += Between; // (the last line is still going out)
            }
            m_LastSaid = now;
            var f = Copy(data, length, raw);
            Queue(f, now + m_Delay);
            m_Line.Add(Copy(data, length, raw)); // (bytes of its own: the sent frame's are handed back and written over)
        }

        /// <summary>The next frame whose time has come; hand its bytes back with <see cref="Done"/>.</summary>
        public bool Next(double now, RadioSettings s, out Frame frame)
        {
            if (m_InLine && now - m_LastSaid > s.LinePause) EndLine();
            frame = default;
            if (m_Out.Count == 0 || m_Out.Peek().Due > now) return false;
            frame = m_Out.Dequeue();
            return true;
        }

        public void Done(in Frame frame) { if (frame.Data != null) m_Free.Push(frame.Data); }

        public void Clear()
        {
            m_Out.Clear();
            m_Line.Clear();
            m_InLine = false;
            m_LastSaid = m_LastDue = double.NegativeInfinity;
        }

        void EndLine()
        {
            m_InLine = false;
            if (m_Repeat && m_Line.Count >= ShortestRepeat)
            {
                m_LastDue += Between;
                foreach (var f in m_Line) Queue(f, double.NegativeInfinity);
            }
            else foreach (var f in m_Line) Done(f);
            m_Line.Clear();
        }

        void Queue(Frame f, double at)
        {
            f.Due = Math.Max(at, m_LastDue + FrameSeconds);
            m_LastDue = f.Due;
            m_Out.Enqueue(f);
        }

        Frame Copy(byte[] data, int length, float raw)
        {
            var bytes = m_Free.Count > 0 ? m_Free.Pop() : new byte[VoicePacket.MaxSize];
            Buffer.BlockCopy(data, 0, bytes, 0, length);
            return new Frame { Data = bytes, Length = length, Raw = raw };
        }
    }
}
