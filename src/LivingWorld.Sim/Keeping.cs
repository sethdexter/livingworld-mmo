using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
namespace LivingWorld.Sim;

/// <summary>A saved land that cannot be read back: damaged, or made by a version that kept things differently.</summary>
public sealed class KeepingException : Exception { public KeepingException(string why) : base(why) { } }

/// <summary>On an array with one place for each <see cref="Ware"/>. A land kept before there were as many has a shorter one, which is made longer when it is read.</summary>
[AttributeUsage(AttributeTargets.Field)] public sealed class PerWareAttribute : Attribute { }

/// <summary>What is kept of a game: the land, the hour being looked at, and where the player is in it.</summary>
public sealed class Kept
{
    public RealmFrames Land = null!;
    /// <summary>The hour on show, and the one after it if it was already worked out: then the land itself is that hour further on.</summary>
    public Frame Shown = new(); public Frame? Ahead; public double Part;
    public int Seed;
    public Settler? You; public Point At; public double Up, Facing; public bool Afoot; public Arm InHand; public Undertaking? Heading;
    /// <summary>People who died in the hour on show, which still has them.</summary>
    public HashSet<int> Dead = new();
    /// <summary>What the view was over, from how far, turned how, and how fast time went.</summary>
    public Point Over; public double Far = 150, Yaw; public int Pace = 1, PaceAbove = 1;
}

/// <summary>
/// Writes a whole land down and reads it back, everything that is in it, so that it goes on exactly as it would have. It follows what
/// refers to what instead of listing it, so a rule that remembers something new is saved without anybody having to think of it. Only
/// this library's own types and plain collections are ever written or made.
/// A later version still reads an older save if what it remembers has only been added to: a new list starts empty, a new number at
/// zero. If zero would be wrong for it, or a field means something else than before, raise <see cref="Version"/>.
/// </summary>
public static class Keeping
{
    const uint Mark = 0x4C574C31; const int Version = 1, Head = 4 + 4 + 32;
    const BindingFlags Own_ = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    static readonly Assembly Ours = typeof(Keeping).Assembly;

    // ---- a land and its file ----

    /// <summary>Everything about a land and the hour it is in, as bytes. Nobody may be working the land out meanwhile. The rest can be done while it goes on.</summary>
    public static byte[] Write(Kept land) { byte[] all = Array.Empty<byte>(); Deep(() => all = new Writer().Whole(land)); return all; }
    public static Kept Read(byte[] all) { object? got = null; Deep(() => got = new Reader(all).Whole()); var kept = got as Kept ?? throw new KeepingException("There is no land in it."); kept.Land.Realm.Widen(); kept.Land.Realm.Land.Whole(); kept.Land.Realm.Land.Seed = kept.Land.Realm.Options.Seed; kept.Land.Realm.SyncStones(); _ = kept.Land.Realm.Excavations; if (kept.Land.Realm.HalveStrips()) kept.Land.LayAfresh(kept.Shown, kept.Ahead); return kept; }

    /// <summary>Writes it to a file in one go. What the file held before is kept beside it as the older save.</summary>
    public static void Save(byte[] all, string file)
    {
        var packed = new MemoryStream(); packed.Write(new byte[Head]); using (var zip = new BrotliStream(packed, CompressionLevel.Fastest, true)) zip.Write(all); var bytes = packed.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, Mark); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), Version); SHA256.HashData(bytes.AsSpan(Head), bytes.AsSpan(8, 32));
        string fresh = file + ".new"; using (var to = new FileStream(fresh, FileMode.Create, FileAccess.Write)) { to.Write(bytes); to.Flush(true); }
        // Only a save that can be read takes the older one's place.
        if (File.Exists(file)) { if (Whole(file)) File.Move(file, Older(file), true); else File.Move(file, Aside(file), true); }
        File.Move(fresh, file, true);
    }
    public static string Older(string file) => file + ".older";
    /// <summary>Where a save goes that cannot be read, so that nothing is written over it.</summary>
    public static string Aside(string file) => file + ".unreadable";
    /// <summary>Moves a save that cannot be read, and the older one, out of the way of a new one.</summary>
    public static void SetAside(string file) { if (File.Exists(file)) File.Move(file, Aside(file), true); if (File.Exists(Older(file))) File.Move(Older(file), Aside(Older(file)), true); }
    static bool Whole(string file) { try { Unpack(file, false); return true; } catch (Exception e) when (e is KeepingException or IOException or InvalidDataException) { return false; } }

    /// <summary>Reads a saved land, or the older one if the last is damaged. Null if there is none; throws if there is and neither can be read.</summary>
    public static Kept? Load(string file, out bool older)
    {
        older = false; Exception? why = null;
        foreach (string f in new[] { file, Older(file) })
        {
            if (File.Exists(f)) try { return Read(Unpack(f, true)); } catch (Exception e) when (e is not OutOfMemoryException) { why ??= e; }
            older = true;
        }
        older = false; return why == null ? null : throw (why as KeepingException ?? new KeepingException(why.Message));
    }
    static byte[] Unpack(string file, bool open)
    {
        var bytes = File.ReadAllBytes(file); if (bytes.Length < Head || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Mark) throw new KeepingException("This is not a saved land.");
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4)) != Version) throw new KeepingException("It was saved by another version of the game.");
        if (!SHA256.HashData(bytes.AsSpan(Head)).AsSpan().SequenceEqual(bytes.AsSpan(8, 32))) throw new KeepingException("The file is damaged.");
        if (!open) return bytes; var all = new MemoryStream(); using (var zip = new BrotliStream(new MemoryStream(bytes, Head, bytes.Length - Head), CompressionMode.Decompress)) zip.CopyTo(all); return all.ToArray();
    }

    /// <summary>One thing leads to another a long way down, further than an ordinary thread has room for.</summary>
    static void Deep(Action what)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? bad = null; var t = new Thread(() => { try { what(); } catch (Exception e) { bad = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e); } }, 256 << 20); t.Start(); t.Join(); bad?.Throw();
    }

    // ---- what a type is made of ----

    enum Shape : byte { Plain, Text, Maybe, Struct, Array, List, Queue, Set, Map, Object }
    static readonly Type[] Plains = { typeof(bool), typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(char) };
    static readonly Type[] Loose = { typeof(List<>), typeof(Queue<>), typeof(HashSet<>), typeof(Dictionary<,>), typeof(Nullable<>), typeof(ValueTuple<,>), typeof(ValueTuple<,,>), typeof(ValueTuple<,,,>), typeof(ValueTuple<,,,,>), typeof(ValueTuple<,,,,,>) };

    static Shape ShapeOf(Type t)
    {
        if (t.IsPrimitive || t.IsEnum) return Shape.Plain; if (t == typeof(string)) return Shape.Text; if (t.IsArray) return Shape.Array;
        var d = t.IsGenericType ? t.GetGenericTypeDefinition() : null;
        if (d == typeof(Nullable<>)) return Shape.Maybe; if (d == typeof(List<>)) return Shape.List; if (d == typeof(Queue<>)) return Shape.Queue; if (d == typeof(HashSet<>)) return Shape.Set; if (d == typeof(Dictionary<,>)) return Shape.Map;
        if (d != null && Loose.Contains(d) || t.Assembly == Ours && !typeof(Delegate).IsAssignableFrom(t)) return t.IsValueType ? Shape.Struct : Shape.Object;
        throw new KeepingException($"A land cannot be saved with a {t} in it.");
    }
    static string NameOf(Type t)
    {
        if (t.IsArray) return $"[{t.GetArrayRank()}]" + NameOf(t.GetElementType()!); if (t == typeof(string)) return "$"; int p = Array.IndexOf(Plains, t); if (p >= 0) return "#" + p;
        if (t.IsGenericType && Loose.Contains(t.GetGenericTypeDefinition())) return $"<{Array.IndexOf(Loose, t.GetGenericTypeDefinition())}|{string.Join("|", t.GetGenericArguments().Select(NameOf))}>";
        return t.Assembly == Ours && !t.IsGenericType ? t.FullName! : t == typeof(object) || t.IsInterface ? "?" : throw new KeepingException($"A land cannot be saved with a {t} in it.");
    }
    static Type TypeOf(string all) { int at = 0; var t = One(); return at == all.Length ? t : throw Strange(all);
        Type One()
        {
            if (at >= all.Length) throw Strange(all);
            if (all[at] == '[') { int end = all.IndexOf(']', at), rank = int.Parse(all.AsSpan(at + 1, end - at - 1)); at = end + 1; var of = One(); return rank == 1 ? of.MakeArrayType() : of.MakeArrayType(rank); }
            if (all[at] == '$') { at++; return typeof(string); }
            if (all[at] == '<') { at++; int k = int.Parse(Word()); var args = new List<Type>(); while (all[at] == '|') { at++; args.Add(One()); } at++; return Loose[k].MakeGenericType(args.ToArray()); }
            string w = Word(); return w[0] == '#' ? Plains[int.Parse(w.AsSpan(1))] : Ours.GetType(w) ?? throw Strange(w);
        }
        string Word() { int from = at; while (at < all.Length && all[at] is not ('|' or '>')) at++; return all[from..at]; }
    }
    static KeepingException Strange(string what) => new($"It was saved by another version of the game, which had {what}.");

    static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]> _fields = new();
    static FieldInfo[] FieldsOf(Type t) => _fields.GetOrAdd(t, static t =>
    {
        var all = new List<FieldInfo>(); for (Type? b = t; b != null && b != typeof(object) && b != typeof(ValueType); b = b.BaseType) all.AddRange(b.GetFields(Own_).OrderBy(f => f.Name, StringComparer.Ordinal)); return all.ToArray();
    });
    static string FieldName(FieldInfo f) => f.DeclaringType!.Name + "." + f.Name;
    /// <summary>Whether a run of them is only numbers and can be copied as it lies in memory.</summary>
    static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, bool> _bare = new();
    static bool Bare(Type t) => _bare.GetOrAdd(t, static t => Filled(t) > 0 && Filled(t) == Takes(t));
    static int Takes(Type t) => (int)typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(t).Invoke(null, null)!;
    /// <summary>How many bytes of it say something, or -1 if part of it is not a number. What lies between is whatever was there before, and never the same twice.</summary>
    static int Filled(Type t)
    {
        if (t.IsPrimitive || t.IsEnum) return Takes(t); if (!t.IsValueType) return -1; int sum = 0; foreach (var f in FieldsOf(t)) { int n = Filled(f.FieldType); if (n < 0) return -1; sum += n; } return sum;
    }
    /// <summary>Copies runs of one type to and from bytes, and gets at what a collection holds.</summary>
    abstract class Handler
    {
        static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, Handler> _all = new();
        public static Handler Of(Type t) => _all.GetOrAdd(t, static t => (Handler)Activator.CreateInstance(typeof(Handler<>).MakeGenericType(t))!);
        public abstract byte[] Bytes(object array); public abstract object Array(byte[] from, int[] lengths, Type kind); public abstract object ToArray(object collection); public abstract void Fill(object collection, object array); public abstract void Straighten(object collection); public abstract int Size { get; }
    }
    sealed class Handler<T> : Handler
    {
        public override int Size => Unsafe.SizeOf<T>();
        static Span<byte> Raw(Array a) => a.Length == 0 ? default : MemoryMarshal.CreateSpan(ref MemoryMarshal.GetArrayDataReference(a), a.Length * Unsafe.SizeOf<T>());
        public override byte[] Bytes(object array) => Raw((Array)array).ToArray();
        public override object Array(byte[] from, int[] lengths, Type kind) { var a = System.Array.CreateInstance(typeof(T), lengths); if (from.Length != a.Length * Unsafe.SizeOf<T>()) throw new KeepingException("It was saved by another version of the game."); from.CopyTo(Raw(a)); return a; }
        public override object ToArray(object c) => ((IEnumerable<T>)c).ToArray();
        public override void Fill(object c, object array)
        {
            var all = (T[])array; switch (c) { case List<T> l: l.Capacity = Math.Max(l.Capacity, all.Length); l.AddRange(all); break; case Queue<T> q: foreach (var x in all) q.Enqueue(x); break; case HashSet<T> s: foreach (var x in all) s.Add(x); break; }
        }
        // A set that has lost some gives their places to the next that come, and one read back would not. So both begin anew.
        public override void Straighten(object c) { if (c is HashSet<T> s) { var all = s.ToArray(); s.Clear(); foreach (var x in all) s.Add(x); } }
    }
    abstract class Pairs
    {
        static readonly System.Collections.Concurrent.ConcurrentDictionary<(Type, Type), Pairs> _all = new();
        public static Pairs Of(Type map) => _all.GetOrAdd((map.GenericTypeArguments[0], map.GenericTypeArguments[1]), static t => (Pairs)Activator.CreateInstance(typeof(Pairs<,>).MakeGenericType(t.Item1, t.Item2))!);
        public abstract (object Keys, object Values) Split(object map); public abstract void Fill(object map, object keys, object values);
    }
    sealed class Pairs<K, V> : Pairs where K : notnull
    {
        public override (object, object) Split(object map) { var d = (Dictionary<K, V>)map; var k = d.Keys.ToArray(); var v = d.Values.ToArray(); d.Clear(); for (int i = 0; i < k.Length; i++) d.Add(k[i], v[i]); return (k, v); }
        public override void Fill(object map, object keys, object values) { var d = (Dictionary<K, V>)map; var k = (K[])keys; var v = (V[])values; for (int i = 0; i < k.Length; i++) d.Add(k[i], v[i]); }
    }

    // ---- writing ----

    /// <summary>The same thing is written once. Words are the same if they say the same, and one empty row is like another.</summary>
    sealed class Alike : IEqualityComparer<object>
    {
        public new bool Equals(object? a, object? b) => ReferenceEquals(a, b) || a is string x && b is string y && x == y || a is Array { Length: 0, Rank: 1 } && b is Array { Length: 0, Rank: 1 } && a.GetType() == b.GetType();
        public int GetHashCode(object o) => o is string s ? s.GetHashCode() : o is Array { Length: 0, Rank: 1 } ? o.GetType().GetHashCode() : RuntimeHelpers.GetHashCode(o);
    }
    sealed class Writer
    {
        readonly MemoryStream _to = new(); readonly BinaryWriter _w; readonly Dictionary<object, int> _seen = new(new Alike()); readonly Dictionary<Type, int> _types = new();
        public Writer() => _w = new BinaryWriter(_to, Encoding.UTF8);
        public byte[] Whole(object root) { Ref(root); _w.Flush(); return _to.ToArray(); }

        void Kind(Type t)
        {
            if (_types.TryGetValue(t, out int id)) { _w.Write7BitEncodedInt(id); return; }
            _types[t] = id = _types.Count + 1; _w.Write7BitEncodedInt(id); _w.Write(NameOf(t));
            if (ShapeOf(t) is not (Shape.Struct or Shape.Object)) return;
            // Its fields go with it by name, so that a later version can tell what it still knows.
            var all = FieldsOf(t); _w.Write7BitEncodedInt(all.Length); foreach (var f in all) { _w.Write(FieldName(f)); _w.Write(NameOf(f.FieldType)); }
        }
        void Value(object? v, Type t)
        {
            switch (ShapeOf2(t))
            {
                case Shape.Plain: Plain(v!, t); break;
                case Shape.Maybe: _w.Write(v != null); if (v != null) Value(v, t.GenericTypeArguments[0]); break;
                case Shape.Struct: Kind(t); foreach (var f in FieldsOf(t)) Value(f.GetValue(v), f.FieldType); break;
                default: Ref(v); break;
            }
        }
        void Plain(object v, Type t) { if (t.IsEnum) { t = Enum.GetUnderlyingType(t); v = Convert.ChangeType(v, t); }
            switch (v) { case bool x: _w.Write(x); break; case byte x: _w.Write(x); break; case sbyte x: _w.Write(x); break; case short x: _w.Write(x); break; case ushort x: _w.Write(x); break; case int x: _w.Write(x); break; case uint x: _w.Write(x); break; case long x: _w.Write(x); break; case ulong x: _w.Write(x); break; case float x: _w.Write(x); break; case double x: _w.Write(x); break; case char x: _w.Write((ushort)x); break; } }
        void Ref(object? v)
        {
            if (v == null) { _w.Write7BitEncodedInt(0); return; } if (_seen.TryGetValue(v, out int id)) { _w.Write7BitEncodedInt(id); return; }
            _seen[v] = id = _seen.Count + 1; _w.Write7BitEncodedInt(id); var t = v.GetType(); Kind(t);
            switch (ShapeOf(t))
            {
                case Shape.Text: _w.Write((string)v); break;
                case Shape.Array: Run((Array)v, t.GetElementType()!); break;
                case Shape.List: case Shape.Queue: case Shape.Set: { var of = t.GenericTypeArguments[0]; var h = Handler.Of(of); Run((Array)h.ToArray(v), of); h.Straighten(v); break; }
                case Shape.Map: { var (k, x) = Pairs.Of(t).Split(v); Run((Array)k, t.GenericTypeArguments[0]); Run((Array)x, t.GenericTypeArguments[1]); break; }
                case Shape.Object: foreach (var f in FieldsOf(t)) Value(f.GetValue(v), f.FieldType); break;
                default: throw new KeepingException($"A land cannot be saved with a boxed {t} in it.");
            }
        }
        void Run(Array a, Type of)
        {
            for (int d = 0; d < a.Rank; d++) _w.Write7BitEncodedInt(a.GetLength(d));
            if (Bare(of)) { if (!of.IsPrimitive && !of.IsEnum) Kind(of); var raw = Handler.Of(of).Bytes(a); _w.Write7BitEncodedInt(raw.Length); _w.Write(raw); return; }
            foreach (var x in a) Value(x, of);
        }
    }
    /// <summary>What a field is declared as may be an interface; what is in it then says for itself.</summary>
    static Shape ShapeOf2(Type t) => t.IsInterface || t == typeof(object) ? Shape.Object : ShapeOf(t);

    // ---- reading ----

    sealed class Reader
    {
        /// <summary>A type as the save had it: which field here each of its fields is, or null for one that is gone.</summary>
        sealed record Made(Type Type, FieldInfo?[] Fields, Type?[] Was, bool Same);
        readonly BinaryReader _r; readonly List<object?> _seen = new() { null }; readonly List<Made> _types = new(); readonly List<Action> _after = new(); readonly long _long;
        public Reader(byte[] all) { _r = new BinaryReader(new MemoryStream(all), Encoding.UTF8); _long = all.Length; }
        public object? Whole() { var root = Ref(); foreach (var a in _after) a(); return root; }

        Made Kind()
        {
            int id = _r.Read7BitEncodedInt(); if (id <= _types.Count) return _types[id - 1]; string name = _r.ReadString(); var t = TypeOf(name); int at = _types.Count; _types.Add(null!); Made made;
            if (ShapeOf(t) is not (Shape.Struct or Shape.Object)) made = new(t, Array.Empty<FieldInfo?>(), Array.Empty<Type?>(), true);
            else
            {
                var now = FieldsOf(t); var names = now.ToDictionary(FieldName); int n = _r.Read7BitEncodedInt(); var fields = new FieldInfo?[n]; var was = new Type?[n]; bool same = n == now.Length;
                for (int i = 0; i < n; i++)
                {
                    string f = _r.ReadString(), k = _r.ReadString(); was[i] = k == "?" ? typeof(object) : TypeOf(k); fields[i] = names.TryGetValue(f, out var x) && (NameOf(x.FieldType) == k) ? x : null;
                    if (fields[i] == null && x != null) throw Strange($"another kind of {f}"); if (fields[i] == null || same && FieldName(now[i]) != f) same = false;
                }
                made = new(t, fields, was, same);
            }
            _types[at] = made; return made;
        }
        object? Value(Type t)
        {
            switch (ShapeOf2(t))
            {
                case Shape.Plain: return Plain(t);
                case Shape.Maybe: return _r.ReadBoolean() ? Value(t.GenericTypeArguments[0]) : null;
                case Shape.Struct: { var k = Kind(); object v = RuntimeHelpers.GetUninitializedObject(k.Type); Fields(k, v); return v; }
                default: return Ref();
            }
        }
        void Fields(Made k, object v) { for (int i = 0; i < k.Fields.Length; i++) { var x = Value(k.Was[i]!); k.Fields[i]?.SetValue(v, x is Array a && a.Rank == 1 && a.Length is > 0 and < Callings.Wares && k.Fields[i]!.IsDefined(typeof(PerWareAttribute), false) ? Longer(a) : x); } }
        static Array Longer(Array a)
        {
            var of = a.GetType().GetElementType()!; var all = Array.CreateInstance(of, Callings.Wares); Array.Copy(a, all, a.Length);
            if (!of.IsValueType) for (int i = a.Length; i < all.Length; i++) all.SetValue(Activator.CreateInstance(of), i); return all;
        }
        /// <summary>A field that the save knows nothing of.</summary>
        static void Begin(object v, FieldInfo f)
        {
            var t = f.FieldType; if (t.IsValueType || new NullabilityInfoContext().Create(f).ReadState == NullabilityState.Nullable) return;
            f.SetValue(v, t.IsArray && t.GetArrayRank() == 1 ? Array.CreateInstance(t.GetElementType()!, 0) : t == typeof(string) ? "" : t.GetConstructor(Type.EmptyTypes) is { } make ? make.Invoke(null) : throw Strange($"no {f.Name}"));
        }
        object Plain(Type t)
        {
            var u = t.IsEnum ? Enum.GetUnderlyingType(t) : t; object v = Type.GetTypeCode(u) switch { TypeCode.Boolean => _r.ReadBoolean(), TypeCode.Byte => _r.ReadByte(), TypeCode.SByte => _r.ReadSByte(), TypeCode.Int16 => _r.ReadInt16(), TypeCode.UInt16 => _r.ReadUInt16(), TypeCode.Int32 => _r.ReadInt32(), TypeCode.UInt32 => _r.ReadUInt32(), TypeCode.Int64 => _r.ReadInt64(), TypeCode.UInt64 => _r.ReadUInt64(), TypeCode.Single => _r.ReadSingle(), TypeCode.Double => _r.ReadDouble(), _ => (char)_r.ReadUInt16() };
            return t.IsEnum ? Enum.ToObject(t, v) : v;
        }
        object? Ref()
        {
            int id = _r.Read7BitEncodedInt(); if (id < _seen.Count) return _seen[id]; if (id != _seen.Count) throw new KeepingException("The file is damaged."); _seen.Add(null); var k = Kind(); var t = k.Type;
            switch (ShapeOf(t))
            {
                case Shape.Text: return _seen[id] = _r.ReadString();
                case Shape.Array: return Run(t.GetElementType()!, t.GetArrayRank(), id);
                case Shape.List: case Shape.Queue: case Shape.Set:
                {
                    object c = _seen[id] = Activator.CreateInstance(t)!; var of = t.GenericTypeArguments[0]; var all = Run(of, 1, -1);
                    // What is looked up by what it holds can only be put in its place when everything has been read.
                    if (ShapeOf(t) == Shape.Set) _after.Add(() => Handler.Of(of).Fill(c, all)); else Handler.Of(of).Fill(c, all); return c;
                }
                case Shape.Map: { object c = _seen[id] = Activator.CreateInstance(t)!; var keys = Run(t.GenericTypeArguments[0], 1, -1); var values = Run(t.GenericTypeArguments[1], 1, -1); _after.Add(() => Pairs.Of(t).Fill(c, keys, values)); return c; }
                case Shape.Object:
                {
                    // Something new since the save starts as it does in a new one, where there is a way to make a new one.
                    var plain = k.Same ? null : t.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes);
                    object v = _seen[id] = plain != null ? plain.Invoke(null) : RuntimeHelpers.GetUninitializedObject(t); if (!k.Same && plain == null) foreach (var f in FieldsOf(t).Except(k.Fields)) Begin(v, f!); Fields(k, v); return v;
                }
                default: throw new KeepingException("The file is damaged.");
            }
        }
        Array Run(Type of, int rank, int id)
        {
            var lengths = new int[rank]; long n = 1; for (int d = 0; d < rank; d++) { n *= lengths[d] = _r.Read7BitEncodedInt(); if (lengths[d] < 0 || n > _long) throw new KeepingException("The file is damaged."); }
            if (Bare(of))
            {
                // A kind that has only gained fields at its end since: each one is as long as it was, and what is new in it is nothing.
                var k = of.IsPrimitive || of.IsEnum ? null : Kind(); bool longer = k is { Same: false }; if (longer && !(k!.Fields.Length > 0 && FieldsOf(of).OrderBy(f => f.MetadataToken).Take(k.Fields.Length).ToHashSet().SetEquals(k.Fields!))) throw Strange($"another kind of {of.Name}");
                int bytes = _r.Read7BitEncodedInt(); var raw = _r.ReadBytes(bytes); if (raw.Length != bytes) throw new KeepingException("The file is damaged.");
                if (longer && n > 0)
                {
                    int was = (int)(bytes / n), now = Handler.Of(of).Size; if (bytes % n != 0 || was > now) throw Strange($"another kind of {of.Name}");
                    var wide = new byte[n * now]; for (int i = 0; i < n; i++) Buffer.BlockCopy(raw, i * was, wide, i * now, was); raw = wide;
                }
                var a = (Array)Handler.Of(of).Array(raw, lengths, of); if (id >= 0) _seen[id] = a; return a;
            }
            var all = Array.CreateInstance(of, lengths); if (id >= 0) _seen[id] = all; var at = new int[rank];
            for (long i = 0; i < n; i++) { all.SetValue(Value(of), at); for (int d = rank - 1; d >= 0 && ++at[d] == lengths[d]; d--) at[d] = 0; }
            return all;
        }
    }
}
