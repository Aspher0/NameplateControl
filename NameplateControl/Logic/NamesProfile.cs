using System;
using System.Collections.Generic;
using System.Linq;

namespace NameplateControl;

internal readonly record struct NativeValue(uint Current, uint Minimum, uint Maximum)
{
    internal bool Accepts(uint value) => value >= Minimum && value <= Maximum;
}

internal readonly record struct NameCategory(string Key, string Label, string Group, bool KnownModes = false);
public class TargetValues
{
    // Null A restores the previous value. Null B hides only verified categories.
    public uint? A { get; set; }
    public uint? B { get; set; }
}

public class RestorePoint
{
    public uint Original { get; set; }
    public uint Applied { get; set; }
}

internal readonly record struct ProfileResult(int Applied, int Unavailable, int Preserved);

public class NamesProfile
{
    public HashSet<string> Excluded { get; set; } = [];
    public Dictionary<string, TargetValues> Targets { get; set; } = [];
    public Dictionary<string, RestorePoint> Pending { get; set; } = [];
    internal bool IsActive => Pending.Count != 0;

    internal TargetValues For(string key)
    {
        if (!Targets.TryGetValue(key, out var item)) Targets.Add(key, item = new());
        return item;
    }

    internal ProfileResult Activate(IEnumerable<NameCategory> categories, Func<string, NativeValue?> read, Func<string, uint, bool> write)
    {
        if (IsActive) return default;
        int applied = 0, unavailable = 0;
        foreach (var category in categories)
        {
            if (Excluded.Contains(category.Key)) continue;
            var options = Targets.GetValueOrDefault(category.Key);
            var b = options?.B ?? (category.KnownModes ? 3u : (uint?)null);
            if (b == null || read(category.Key) is not { } native || !native.Accepts(b.Value))
            {
                unavailable++;
                continue;
            }
            var a = options?.A ?? native.Current;
            if (!native.Accepts(a) || (native.Current != b && !write(category.Key, b.Value)))
            {
                unavailable++;
                continue;
            }
            Pending[category.Key] = new() { Original = a, Applied = b.Value };
            applied++;
        }
        return new(applied, unavailable, 0);
    }

    internal ProfileResult Restore(Func<string, NativeValue?> read, Func<string, uint, bool> write)
    {
        int applied = 0, unavailable = 0, preserved = 0;
        foreach (var (key, pending) in Pending.ToArray())
        {
            if (read(key) is not { } native)
            {
                unavailable++;
                continue;
            }
            if (native.Current != pending.Applied)
                preserved++;
            else if (!native.Accepts(pending.Original) || (native.Current != pending.Original && !write(key, pending.Original)))
            {
                unavailable++;
                continue;
            }
            else applied++;
            Pending.Remove(key);
        }
        return new(applied, unavailable, preserved);
    }
}
