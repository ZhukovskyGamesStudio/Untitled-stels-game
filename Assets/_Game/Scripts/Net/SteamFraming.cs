using System;
using System.IO;

namespace Stealth.Net
{
    /// <summary>
    /// How NGO's payloads go over Steam Networking Sockets: one byte ahead of each Steam message says whether it is a whole
    /// payload or a piece of a longer one. Steam refuses a message over 512 KB (and before this, the joining client's
    /// first synchronization of a big house was refused and silently lost: the client sat in a world that never
    /// arrived); a reliable payload longer than <see cref="MaxPiece"/> goes as several pieces, which Steam delivers in
    /// order with nothing reliable between them, and <see cref="SteamReassembly"/> puts back together.
    /// </summary>
    public static class SteamFraming
    {
        /// <summary>The header byte: the whole payload follows.</summary>
        public const byte Whole = 0;
        /// <summary>The header byte: a piece, more of the same payload follow.</summary>
        public const byte More = 1;
        /// <summary>The header byte: the payload's last piece.</summary>
        public const byte Last = 2;

        /// <summary>The longest piece (with its header byte well under Steam's 512 KB a message).</summary>
        public const int MaxPiece = 256 * 1024;

        /// <summary>How many Steam messages carry a payload of <paramref name="count"/> bytes.</summary>
        public static int Pieces(int count, int maxPiece = MaxPiece) => count <= maxPiece ? 1 : (count + maxPiece - 1) / maxPiece;

        /// <summary>
        /// Writes piece <paramref name="index"/> of <paramref name="payload"/> with its header into
        /// <paramref name="buffer"/> (grown when short); returns the bytes to send.
        /// </summary>
        public static int WritePiece(ArraySegment<byte> payload, int index, ref byte[] buffer, int maxPiece = MaxPiece)
        {
            int pieces = Pieces(payload.Count, maxPiece);
            int start = index * maxPiece;
            int length = Math.Min(maxPiece, payload.Count - start);
            if (buffer == null || buffer.Length < length + 1) buffer = new byte[Math.Max(length + 1, 1024)];
            buffer[0] = pieces == 1 ? Whole : index < pieces - 1 ? More : Last;
            Buffer.BlockCopy(payload.Array, payload.Offset + start, buffer, 1, length);
            return length + 1;
        }
    }

    /// <summary>One connection's pieces of a long payload, gathered until its last one (<see cref="SteamFraming"/>).</summary>
    public sealed class SteamReassembly
    {
        readonly MemoryStream m_Pieces = new();

        /// <summary>A payload begun and not finished yet.</summary>
        public bool Pending => m_Pieces.Length > 0;

        /// <summary>
        /// Takes one Steam message (<paramref name="count"/> bytes with its header); true with the payload once one is whole.
        /// An unreliable whole message between the pieces of a reliable one is its own payload.
        /// </summary>
        public bool Accept(byte[] data, int count, out ArraySegment<byte> payload)
        {
            payload = default;
            if (count < 1) return false;
            switch (data[0])
            {
                case SteamFraming.Whole:
                    var whole = new byte[count - 1];
                    Buffer.BlockCopy(data, 1, whole, 0, whole.Length);
                    payload = new ArraySegment<byte>(whole);
                    return true;
                case SteamFraming.More:
                    m_Pieces.Write(data, 1, count - 1);
                    return false;
                case SteamFraming.Last:
                    m_Pieces.Write(data, 1, count - 1);
                    payload = new ArraySegment<byte>(m_Pieces.ToArray());
                    m_Pieces.SetLength(0);
                    return true;
                default:
                    throw new InvalidDataException($"[SteamTransport] unknown frame {data[0]}: the peer runs another build");
            }
        }
    }
}
