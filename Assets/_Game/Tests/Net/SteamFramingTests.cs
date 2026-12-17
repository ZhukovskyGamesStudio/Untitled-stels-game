using System;
using System.IO;
using NUnit.Framework;
using Stealth.Net;

namespace Stealth.Tests
{
    /// <summary>
    /// The Steam transport's framing: a payload longer than Steam takes in one message goes in pieces and comes back
    /// whole and the same (a refused, silently dropped message once left a joining client out of step for good).
    /// </summary>
    public class SteamFramingTests
    {
        static byte[] Bytes(int count, int salt)
        {
            var b = new byte[count];
            for (int i = 0; i < count; i++) b[i] = (byte)(i * 31 + salt);
            return b;
        }

        /// <summary>Every Steam message of a payload, as the sender writes them.</summary>
        static byte[][] Frames(ArraySegment<byte> payload, int maxPiece)
        {
            int pieces = SteamFraming.Pieces(payload.Count, maxPiece);
            var frames = new byte[pieces][];
            byte[] buffer = null;
            for (int i = 0; i < pieces; i++)
            {
                int n = SteamFraming.WritePiece(payload, i, ref buffer, maxPiece);
                frames[i] = new byte[n];
                Buffer.BlockCopy(buffer, 0, frames[i], 0, n);
            }
            return frames;
        }

        [Test]
        public void SmallPayloadIsOneWholeMessage()
        {
            var data = Bytes(100, 1);
            var frames = Frames(new ArraySegment<byte>(data), SteamFraming.MaxPiece);
            Assert.AreEqual(1, frames.Length);
            Assert.AreEqual(SteamFraming.Whole, frames[0][0]);
            Assert.IsTrue(new SteamReassembly().Accept(frames[0], frames[0].Length, out var got));
            CollectionAssert.AreEqual(data, got.ToArray());
        }

        [Test]
        public void PayloadOverSteamsLimitGoesInPiecesUnderItAndComesBackTheSame()
        {
            // a house's first synchronization can pass Steam's 512 KB a message: it must not be one message
            const int steamLimit = 512 * 1024;
            var whole = Bytes(steamLimit + 7, 2); // 524 290 bytes after the offset: 2 full pieces and a short one
            var payload = new ArraySegment<byte>(whole, 5, whole.Length - 5); // (NGO hands over a segment of its buffer)
            var frames = Frames(payload, SteamFraming.MaxPiece);
            Assert.AreEqual(3, frames.Length);
            foreach (var f in frames) Assert.Less(f.Length, steamLimit);
            Assert.AreEqual(SteamFraming.More, frames[0][0]);
            Assert.AreEqual(SteamFraming.Last, frames[2][0]);

            var reassembly = new SteamReassembly();
            Assert.IsFalse(reassembly.Accept(frames[0], frames[0].Length, out _));
            Assert.IsFalse(reassembly.Accept(frames[1], frames[1].Length, out _));
            Assert.IsTrue(reassembly.Pending);
            Assert.IsTrue(reassembly.Accept(frames[2], frames[2].Length, out var got));
            Assert.IsFalse(reassembly.Pending);
            CollectionAssert.AreEqual(payload.ToArray(), got.ToArray());
        }

        [Test]
        public void ExactMultipleOfAPieceHasNoEmptyTail()
        {
            Assert.AreEqual(1, SteamFraming.Pieces(8, 8));
            Assert.AreEqual(2, SteamFraming.Pieces(16, 8));
            Assert.AreEqual(3, SteamFraming.Pieces(17, 8));
            var frames = Frames(new ArraySegment<byte>(Bytes(16, 3)), 8);
            Assert.AreEqual(2, frames.Length);
            Assert.AreEqual(9, frames[1].Length);
            Assert.AreEqual(SteamFraming.Last, frames[1][0]);
        }

        [Test]
        public void UnreliableMessageBetweenPiecesIsItsOwnPayload()
        {
            var big = Bytes(20, 4);
            var small = Bytes(5, 5);
            var pieces = Frames(new ArraySegment<byte>(big), 8);
            var other = Frames(new ArraySegment<byte>(small), 8)[0];
            var reassembly = new SteamReassembly();
            Assert.IsFalse(reassembly.Accept(pieces[0], pieces[0].Length, out _));
            Assert.IsTrue(reassembly.Accept(other, other.Length, out var between));
            CollectionAssert.AreEqual(small, between.ToArray());
            Assert.IsFalse(reassembly.Accept(pieces[1], pieces[1].Length, out _));
            Assert.IsTrue(reassembly.Accept(pieces[2], pieces[2].Length, out var got));
            CollectionAssert.AreEqual(big, got.ToArray());
        }

        [Test]
        public void ReceiveBufferLongerThanTheMessageReadsOnlyTheMessage()
        {
            var frame = Frames(new ArraySegment<byte>(Bytes(10, 6)), 8)[1];
            var buffer = new byte[64]; // (the transport reuses one receive buffer)
            Buffer.BlockCopy(frame, 0, buffer, 0, frame.Length);
            var reassembly = new SteamReassembly();
            Assert.IsFalse(reassembly.Accept(Frames(new ArraySegment<byte>(Bytes(10, 6)), 8)[0], 9, out _));
            Assert.IsTrue(reassembly.Accept(buffer, frame.Length, out var got));
            CollectionAssert.AreEqual(Bytes(10, 6), got.ToArray());
        }

        [Test]
        public void UnknownFrameIsAnError()
        {
            Assert.Throws<InvalidDataException>(() => new SteamReassembly().Accept(new byte[] { 9, 1 }, 2, out _));
        }

        [Test]
        public void SteamSendsAtOneFixedRateAboveItsDefault()
        {
            // Steam never estimates bandwidth: with min below max the rate stays at the min (default 256 KB/s)
            var (min, max) = SteamNetworkingTransport.SendRates;
            Assert.AreEqual(max, min, "the send rate's minimum and maximum must be equal, or Steam sends at the minimum");
            Assert.Greater(min, 256 * 1024, "Steam's default 256 KB/s queued bursts up until a client fell out of step");
        }
    }
}
