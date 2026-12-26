using System.Formats.Asn1;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using LiteNetLib;
namespace LivingWorld.Net;

/// <summary>
/// The line between one game and the server, once they have agreed on keys that nobody listening can work out. Every message is sealed with
/// AES-256-GCM: it cannot be read on the way, changed, or sent a second time. Only messages are sealed. How many there are, how long and when can still be seen.
/// </summary>
sealed class Sealed : IDisposable
{
    public const int Tag = 16; const int Count = 4;
    readonly AesGcm _ours, _theirs; readonly uint[] _sent = new uint[8], _had = new uint[8]; readonly object _one = new();
    Sealed(byte[] ours, byte[] theirs) { _ours = new(ours, Tag); _theirs = new(theirs, Tag); }

    /// <summary>A key for this visit only, so that nobody who takes the server's own key later can read what was said before.</summary>
    /// <summary>
    /// A server's own key as its file has it (PKCS#8, P-256). Taken apart here, because Windows hands such a file to its key store, which
    /// cannot be reached where nobody is properly signed in, as on a rented server or in a walled-off program.
    /// </summary>
    internal static ECParameters ReadKey(byte[] file)
    {
        try
        {
            var all = new AsnReader(file, AsnEncodingRules.BER).ReadSequence(); all.ReadInteger(); var kind = all.ReadSequence(); if (kind.ReadObjectIdentifier() != "1.2.840.10045.2.1" || kind.ReadObjectIdentifier() != ECCurve.NamedCurves.nistP256.Oid.Value) throw new CryptographicException("Another kind of key.");
            var key = new AsnReader(all.ReadOctetString(), AsnEncodingRules.BER).ReadSequence(); key.ReadInteger(); var read = new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = key.ReadOctetString() };
            while (key.HasData) { var tag = key.PeekTag(); if (tag.TagValue != 1) { key.ReadEncodedValue(); continue; } byte[] both = key.ReadSequence(tag).ReadBitString(out _); if (both.Length != 65 || both[0] != 4) throw new CryptographicException("Another kind of key."); read.Q = new ECPoint { X = both[1..33], Y = both[33..] }; }
            return read;
        }
        catch (AsnContentException e) { throw new CryptographicException("The server's key could not be read.", e); }
    }
    public static ECDiffieHellman NewKey() => ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    public static byte[] Shown(ECDiffieHellman key) => key.ExportSubjectPublicKeyInfo();
    /// <summary>What both ends have said so far. The server signs it with its own key, so nobody can stand between them and pass for it.</summary>
    public static byte[] Said(byte[] game, byte[] server) => SHA256.HashData(Encoding.UTF8.GetBytes(Protocol.Key).Concat(BitConverter.GetBytes(game.Length)).Concat(game).Concat(server).ToArray());
    public static Sealed Agree(ECDiffieHellman mine, byte[] theirs, byte[] said, bool server)
    {
        using var other = ECDiffieHellman.Create(); other.ImportSubjectPublicKeyInfo(theirs, out _); if (other.KeySize != 256) throw new CryptographicException("Another kind of key.");
        byte[] secret = mine.DeriveKeyFromHash(other.PublicKey, HashAlgorithmName.SHA256), up = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, said, "to the server"u8.ToArray()), down = HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, said, "to the game"u8.ToArray());
        return server ? new(down, up) : new(up, down);
    }

    // Messages that always come, and in order, are counted at both ends and carry no number. The others carry theirs, and one that is not newer than the last is dropped.
    static bool Counted(DeliveryMethod how) => how == DeliveryMethod.ReliableOrdered;
    static void Number(Span<byte> nonce, DeliveryMethod how, uint n) { nonce.Clear(); nonce[0] = (byte)how; BinaryPrimitives.WriteUInt32LittleEndian(nonce[8..], n); }

    public byte[] Seal(ReadOnlySpan<byte> all, DeliveryMethod how)
    {
        lock (_one)
        {
            uint n = checked(++_sent[(int)how]); Span<byte> nonce = stackalloc byte[12]; Number(nonce, how, n); int head = Counted(how) ? 0 : Count; var made = new byte[head + all.Length + Tag]; if (head > 0) BinaryPrimitives.WriteUInt32LittleEndian(made, n);
            _ours.Encrypt(nonce, all, made.AsSpan(head, all.Length), made.AsSpan(head + all.Length)); return made;
        }
    }
    /// <summary>What was sealed at the other end. Null for one that is late, or has been here before.</summary>
    /// <exception cref="CryptographicException">It was not sealed by them, or not like this.</exception>
    public byte[]? Open(ReadOnlySpan<byte> made, DeliveryMethod how)
    {
        int head = Counted(how) ? 0 : Count, length = made.Length - head - Tag; if (length < 0) throw new CryptographicException("Too short.");
        uint n = head == 0 ? checked(_had[(int)how] + 1) : BinaryPrimitives.ReadUInt32LittleEndian(made); if (n <= _had[(int)how]) return null; Span<byte> nonce = stackalloc byte[12]; Number(nonce, how, n);
        var all = new byte[length]; _theirs.Decrypt(nonce, made.Slice(head, length), made[(head + length)..], all); _had[(int)how] = n; return all;
    }
    public void Dispose() { _ours.Dispose(); _theirs.Dispose(); }
}
