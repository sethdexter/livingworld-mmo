using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
namespace LivingWorld.Net;

/// <summary>
/// Writes the simulation's plain shapes (numbers, texts, arrays, records) as bytes and reads them back. It follows a type's own
/// fields, so a rule that adds something to a house or a field needs nothing done here. Doubles go as floats: a tenth of a
/// millimetre is near enough to draw by. <see cref="Shape"/> sums a type up, so that two builds which differ refuse each other.
/// </summary>
public static class Wire
{
    const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly ConcurrentDictionary<Type, FieldInfo[]> _fields = new();
    static FieldInfo[] Fields(Type t) => _fields.GetOrAdd(t, static t => t.GetFields(All).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray());

    /// <summary>What a list's elements are, or null for a type that is not a list.</summary>
    static Type? ElementOf(Type t) => t.IsArray ? t.GetElementType() : t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(List<>) || t.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)) ? t.GenericTypeArguments[0] : null;

    public static void Write(BinaryWriter to, Type t, object? v)
    {
        if (t.IsEnum) { to.Write7BitEncodedInt(Convert.ToInt32(v)); return; }
        if (Nullable.GetUnderlyingType(t) is { } inner) { to.Write(v != null); if (v != null) Write(to, inner, v); return; }
        switch (Type.GetTypeCode(t))
        {
            case TypeCode.Boolean: to.Write((bool)v!); return;
            case TypeCode.Byte: to.Write((byte)v!); return;
            case TypeCode.Int32: int n = (int)v!; to.Write7BitEncodedInt((n << 1) ^ (n >> 31)); return;
            case TypeCode.Int64: long l = (long)v!; to.Write7BitEncodedInt64((l << 1) ^ (l >> 63)); return;
            case TypeCode.Single: to.Write((float)v!); return;
            case TypeCode.Double: to.Write((float)(double)v!); return;
            case TypeCode.String: to.Write(v != null); if (v != null) to.Write((string)v); return;
        }
        if (ElementOf(t) is { } element)
        {
            if (v == null) { to.Write7BitEncodedInt(0); return; }
            if (v is byte[] bytes) { to.Write7BitEncodedInt(bytes.Length + 1); to.Write(bytes); return; }
            if (v is not System.Collections.ICollection all) all = ((System.Collections.IEnumerable)v).Cast<object?>().ToArray();
            to.Write7BitEncodedInt(all.Count + 1); foreach (object? x in all) Write(to, element, x); return;
        }
        Known(t);
        if (!t.IsValueType) { to.Write(v != null); if (v == null) return; }
        foreach (var f in Fields(t)) Write(to, f.FieldType, f.GetValue(v));
    }

    public static object? Read(BinaryReader from, Type t)
    {
        if (t.IsEnum) return Enum.ToObject(t, from.Read7BitEncodedInt());
        if (Nullable.GetUnderlyingType(t) is { } inner) return from.ReadBoolean() ? Read(from, inner) : null;
        switch (Type.GetTypeCode(t))
        {
            case TypeCode.Boolean: return from.ReadBoolean();
            case TypeCode.Byte: return from.ReadByte();
            case TypeCode.Int32: int n = from.Read7BitEncodedInt(); return (int)((uint)n >> 1) ^ -(n & 1);
            case TypeCode.Int64: long l = from.Read7BitEncodedInt64(); return (long)((ulong)l >> 1) ^ -(l & 1);
            case TypeCode.Single: return from.ReadSingle();
            case TypeCode.Double: return (double)from.ReadSingle();
            case TypeCode.String: return from.ReadBoolean() ? from.ReadString() : null;
        }
        if (ElementOf(t) is { } element)
        {
            int count = Count(from) - 1; if (count < 0) return null;
            if (t == typeof(byte[])) { var bytes = from.ReadBytes(count); return bytes.Length == count ? bytes : throw new InvalidDataException("The message is cut short."); }
            var all = Array.CreateInstance(element, count); for (int i = 0; i < count; i++) all.SetValue(Read(from, element), i);
            return t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) ? Activator.CreateInstance(t, all) : all;
        }
        Known(t);
        if (!t.IsValueType && !from.ReadBoolean()) return null;
        object made = RuntimeHelpers.GetUninitializedObject(t);
        foreach (var f in Fields(t)) f.SetValue(made, Read(from, f.FieldType));
        return made;
    }

    /// <summary>A count that the rest of the message could hold, plus one: a damaged message must not ask for all the memory there is.</summary>
    static int Count(BinaryReader from)
    {
        int n = from.Read7BitEncodedInt();
        return n >= 0 && n - 1 <= from.BaseStream.Length - from.BaseStream.Position ? n : throw new InvalidDataException("The message says it holds more than it does.");
    }

    /// <summary>Only the simulation's own shapes are ever written or made.</summary>
    static void Known(Type t) { if (t.Assembly != typeof(Sim.Frame).Assembly) throw new InvalidDataException($"{t} does not go over the wire."); }

    // ---- what changed in a list ----

    /// <summary>Writes the new length of a list and the elements that are not as they were.</summary>
    public static void WriteChanges(BinaryWriter to, Array was, Array now)
    {
        to.Write7BitEncodedInt(now.Length);
        if (now is byte[] b)
        {
            // Bytes go by runs of 64, since what changes in them changes together.
            var a = (byte[])was; var runs = new List<int>(); const int Run = 64;
            for (int i = 0; i < b.Length; i += Run) { var part = b.AsSpan(i, Math.Min(Run, b.Length - i)); if (i + part.Length > a.Length || !part.SequenceEqual(a.AsSpan(i, part.Length))) runs.Add(i / Run); }
            to.Write7BitEncodedInt(runs.Count); int before = 0;
            foreach (int r in runs) { to.Write7BitEncodedInt(r - before); before = r; to.Write(b, r * Run, Math.Min(Run, b.Length - r * Run)); }
            return;
        }
        var element = now.GetType().GetElementType()!; var changed = new List<int>();
        for (int i = 0; i < now.Length; i++) if (i >= was.Length || !Equals(was.GetValue(i), now.GetValue(i))) changed.Add(i);
        to.Write7BitEncodedInt(changed.Count); int last = 0;
        foreach (int i in changed) { to.Write7BitEncodedInt(i - last); last = i; Write(to, element, now.GetValue(i)); }
    }

    /// <summary>The list as it is now: a new one, in which everything that did not change is the very same object as before.</summary>
    public static Array ReadChanges(BinaryReader from, Array was)
    {
        int length = from.Read7BitEncodedInt(); if (length is < 0 or > 4_000_000) throw new InvalidDataException("A list that long is not ours.");
        var element = was.GetType().GetElementType()!; var now = Array.CreateInstance(element, length); Array.Copy(was, now, Math.Min(length, was.Length));
        int n = from.Read7BitEncodedInt(), at = 0;
        if (now is byte[] b)
        {
            for (int i = 0; i < n; i++) { at += from.Read7BitEncodedInt(); from.BaseStream.ReadExactly(b.AsSpan(at * 64, Math.Min(64, b.Length - at * 64))); }
            return now;
        }
        for (int i = 0; i < n; i++) { at += from.Read7BitEncodedInt(); now.SetValue(Read(from, element), at); }
        return now;
    }

    // ---- which build this is ----

    /// <summary>A number that is the same only for builds whose types have the same fields all the way down.</summary>
    public static ulong Shape(params Type[] types)
    {
        var text = new StringBuilder(); var seen = new HashSet<Type>(); foreach (var t in types) Tell(t);
        return BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
        void Tell(Type t)
        {
            text.Append(t.Name).Append(';'); if (!seen.Add(t)) return;
            if (t.IsEnum) { text.Append(string.Join(',', Enum.GetNames(t))); return; }
            if (Nullable.GetUnderlyingType(t) is { } inner) { Tell(inner); return; }
            if (ElementOf(t) is { } e) { Tell(e); return; }
            if (t.Assembly == typeof(Sim.Frame).Assembly) foreach (var f in Fields(t)) { text.Append(f.Name).Append(':'); Tell(f.FieldType); }
        }
    }
}
