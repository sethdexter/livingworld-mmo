using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
namespace LivingWorld.Net;

/// <summary>
/// Which lands this player has been to, and what each of them knows them by. A land is known by its server's key, not by its address: so
/// they are still themselves when a friend's address has changed, or when they come over the internet to a land they knew from the same house,
/// and no server can pass itself off as them at another. Where nothing can be written down it holds until the game is shut.
/// </summary>
public sealed class KnownLands
{
    static readonly ConcurrentDictionary<string, byte[]> Kept = new();
    readonly string _folder, _name, _at; readonly bool _own;

    /// <param name="folder">Where it is kept.</param>
    /// <param name="name">Who plays, if several do from this computer.</param>
    public KnownLands(string folder, string name, string host, int port)
    {
        _folder = folder; _name = Plain(name); _at = Plain($"{name}@{host}_{port}"); _own = host == "localhost" || IPAddress.TryParse(host, out var a) && IPAddress.IsLoopback(a);
    }
    static string Plain(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c is '@' or '.' or '-' ? c : '_'));

    /// <summary>What a server on this very computer knows them by. Nobody stands between two programs on one computer, so its key is not asked about.</summary>
    public string Here() => Read(_at + ".secret") is { } had && Secret(had) is { } s ? s : Made(_at + ".secret");

    /// <summary>What to tell the server with this key about who we are, or null for nothing: another land was at this address the last time, and we have never been to this one.</summary>
    /// <param name="anyway">Whether the player has said to go in all the same. They go as a stranger.</param>
    public string? For(byte[] key, bool anyway = false)
    {
        if (_own) return Here();
        string file = $"{_name}@~{Convert.ToHexString(SHA256.HashData(key))[..24]}.secret"; if (Read(file) is { } had && Secret(had) is { } known) return known;
        var last = Read(_at + ".server"); bool same = last == null || last.AsSpan().SequenceEqual(key); if (!same && !anyway) return null;
        // Kept by address until patch 67: who had been somewhere before then is still known there.
        if (same && Read(_at + ".secret") is { } old && Secret(old) is { } was) { Write(file, old); return was; }
        return Made(file);
    }
    /// <summary>The server with this key has let us in: from now on this is the land at that address.</summary>
    public void LetIn(byte[] key) { if (!_own && !(Read(_at + ".server") is { } last && last.AsSpan().SequenceEqual(key))) Write(_at + ".server", key); }

    static string? Secret(byte[] file) => System.Text.Encoding.UTF8.GetString(file).Trim() is { Length: >= 16 and < 64 } s ? s : null;
    string Made(string file) { string s = Visit.NewSecret(); Write(file, System.Text.Encoding.UTF8.GetBytes(s)); return s; }
    byte[]? Read(string file)
    {
        string at = Path.Combine(_folder, file); if (Kept.TryGetValue(at, out var had)) return had;
        try { return File.Exists(at) ? File.ReadAllBytes(at) : null; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
    void Write(string file, byte[] what)
    {
        string at = Path.Combine(_folder, file);
        try { Directory.CreateDirectory(_folder); File.WriteAllBytes(at, what); Kept.TryRemove(at, out _); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Kept[at] = what; }
    }
}
