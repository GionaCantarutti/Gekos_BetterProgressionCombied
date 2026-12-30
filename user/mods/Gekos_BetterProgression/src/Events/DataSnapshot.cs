using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using SPTarkov.Server.Core.Utils.Json;

namespace GekosBetterProgression.Events;

/// <summary>
/// Remembers the contents of everything that can be reached from some objects. Comparing two of them finds what was changed in between, no matter what it was
/// or who did it, and can put it back. The objects themselves stay the same ones, since the rest of the server holds on to them
/// </summary>
public class DataSnapshot
{
    private const BindingFlags FIELDS = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    //What was worked out from the contents and is worked out again when it's missing
    private static readonly HashSet<string> DERIVED = ["_cachedValue", "_hasCachedValue", "_locationDictionaryCache"];

    private static readonly ConcurrentDictionary<Type, FieldInfo[]> fieldsOf = new();
    private static readonly ConcurrentDictionary<Type, bool> leadsSomewhere = new();

    //The values of the fields of an object, or a copy of an array
    private readonly Dictionary<object, Array> contents = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, object> lazyOwners = new(ReferenceEqualityComparer.Instance);

    public int Count => contents.Count;

    public DataSnapshot(IEnumerable<object> roots)
    {
        var open = new Stack<object>(roots);
        while (open.TryPop(out var found))
        {
            if (contents.ContainsKey(found)) continue;

            var values = Read(found);
            contents[found] = values;

            if (found is Array)
            {
                if (!LeadsSomewhere(found.GetType().GetElementType()!)) continue;
                foreach (object? element in values) Follow(element, open);
                continue;
            }

            var fields = FieldsOf(found.GetType());
            for (int i = 0; i < fields.Length; i++)
            {
                object? value = values.GetValue(i);
                if (LeadsSomewhere(fields[i].FieldType)) Follow(value, open);
                if (value is not null && IsLazy(found.GetType())) lazyOwners[value] = found;
            }
        }
    }

    private static Array Read(object owner) => owner is Array array ? (Array)array.Clone() : FieldsOf(owner.GetType()).Select(field => field.GetValue(owner)).ToArray();

    private static void Follow(object? value, Stack<object> open)
    {
        if (value is null) return;
        var type = value.GetType();
        if (!type.IsValueType)
        {
            if (IsData(type)) open.Push(value);
            return;
        }
        //Such as the entries of a dictionary. They're part of what they're in, but can lead to more
        foreach (var field in FieldsOf(type))
        {
            if (LeadsSomewhere(field.FieldType)) Follow(field.GetValue(value), open);
        }
    }

    /// <summary>What has to be put back to get from the other snapshot to this one</summary>
    public List<Change> ChangesUntil(DataSnapshot after)
    {
        var changes = new List<Change>();
        foreach (var (owner, before) in contents)
        {
            //What isn't used anymore afterwards has to be put back as well, it will be used again
            var now = after.contents.GetValueOrDefault(owner) ?? Read(owner);
            if (!AreEqual(owner, before, now)) changes.Add(new Change(owner, before, now, lazyOwners.GetValueOrDefault(owner)));
        }
        return changes;
    }

    private static bool AreEqual(object owner, Array before, Array after)
    {
        if (before.Length != after.Length) return false;
        for (int i = 0; i < before.Length; i++)
        {
            //Only counts how often a list was changed
            if (owner is not Array && FieldsOf(owner.GetType())[i].Name == "_version") continue;
            if (!AreEqual(before.GetValue(i), after.GetValue(i))) return false;
        }
        return true;
    }

    private static bool AreEqual(object? one, object? other)
    {
        if (ReferenceEquals(one, other)) return true;
        if (one is null || other is null || one.GetType() != other.GetType()) return false;
        if (one is string text) return text == (string)other;
        var type = one.GetType();
        if (!type.IsValueType) return false;
        if (type.IsPrimitive || type.IsEnum) return one.Equals(other);
        return FieldsOf(type).All(field => AreEqual(field.GetValue(one), field.GetValue(other)));
    }

    public record Change(object Owner, Array Before, Array After, object? Lazy)
    {
        public void Undo()
        {
            if (Owner is Array array)
            {
                Array.Copy(Before, array, Before.Length);
                return;
            }

            var fields = FieldsOf(Owner.GetType());
            for (int i = 0; i < fields.Length; i++)
            {
                //Leaves alone what something else has changed in the meantime
                if (!AreEqual(Before.GetValue(i), After.GetValue(i)) || fields[i].Name is "_size" or "_items") fields[i].SetValue(Owner, Before.GetValue(i));
            }
            //It has to be loaded again without what was added to it
            Lazy?.GetType().GetMethod("Clear")?.Invoke(Lazy, null);
        }

        public override string ToString() => Owner is Array ? $"{Owner.GetType().GetElementType()!.Name}[]" : Owner.GetType().Name;
    }

    // ---------------------------------------------
    // TYPES
    // ---------------------------------------------

    private static bool IsLazy(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(LazyLoad<>);

    private static FieldInfo[] FieldsOf(Type type) => fieldsOf.GetOrAdd(type, static type =>
    {
        var fields = new List<FieldInfo>();
        for (var current = type; current is not null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
        {
            fields.AddRange(current.GetFields(FIELDS).Where(field => !DERIVED.Contains(field.Name)));
        }
        if (IsLazy(type)) fields.RemoveAll(field => field.Name != "_lazyLoadTransformers");
        return fields.ToArray();
    });

    //Only what holds data. Services, functions and the like are never looked into
    private static bool IsData(Type type)
    {
        if (type == typeof(string) || typeof(Delegate).IsAssignableFrom(type) || typeof(MemberInfo).IsAssignableFrom(type)) return false;
        if (type.IsArray || IsLazy(type)) return true;
        string space = type.Namespace ?? "";
        if (space.StartsWith("System.Collections.Generic")) return !type.Name.Contains("Comparer");
        //The data classes of the server and of other mods are records
        return type.GetMethod("<Clone>$") is not null;
    }

    private static bool LeadsSomewhere(Type type) => leadsSomewhere.GetOrAdd(type, static type =>
    {
        if (type.IsPrimitive || type.IsEnum || type.IsPointer || type == typeof(string) || typeof(Delegate).IsAssignableFrom(type)) return false;
        if (!type.IsValueType) return true;
        return FieldsOf(type).Any(field => field.FieldType != type && LeadsSomewhere(field.FieldType));
    });
}
