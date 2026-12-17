using Dalamud.Game.Config;
using NoireLib;
using System;
using System.Collections.Generic;
using System.Linq;

namespace NameplateControl;

internal sealed class NameControls()
{
    internal static readonly NameCategory[] Categories =
    [
        new("Friend", "Friends", "", true),
        new("Party", "Party", "", true),
        new("Alliance", "Alliance", "", true),
        new("Other", "Other Players", "", true),
        new("Self", "Your Character", "", true),
        new("SelfBuddy", "Your Companion", "Companions and Pets"), new("SelfPet", "Your Pet", "Companions and Pets"),
        new("FriendBuddy", "Friend Companions", "Companions and Pets"), new("FriendPet", "Friend Pets", "Companions and Pets"),
        new("PartyBuddy", "Party Companions", "Companions and Pets"), new("PartyPet", "Party Pets", "Companions and Pets"),
        new("AlliancePet", "Alliance Pets", "Companions and Pets"),
        new("OtherBuddy", "Other Companions", "Companions and Pets"), new("OtherPet", "Other Pets", "Companions and Pets"),
        new("Minion", "Minions", "Companions and Pets"),
        new("UnengagedEnemy", "Unengaged Enemies", "Enemies and NPCs"), new("EngagedEnemy", "Engaged Enemies", "Enemies and NPCs"),
        new("ClaimedEnemy", "Claimed Enemies", "Enemies and NPCs"), new("UnclaimedEnemy", "Unclaimed Enemies", "Enemies and NPCs"),
        new("Npc", "NPCs", "Enemies and NPCs"), new("Object", "World Objects", "Enemies and NPCs"),
        new("HousingFurniture", "Furnishings", "Housing Objects"), new("HousingField", "Outdoor Furnishings", "Housing Objects"),
        new("Feast", "Crystalline Conflict Opponents", "PvP"), new("FeastPet", "Opponent Pets", "PvP")
    ];

    private static readonly Dictionary<string, UiConfigOption> Options = Categories
        .Where(c => Enum.TryParse<UiConfigOption>("NamePlateDispType" + c.Key, out _))
        .ToDictionary(c => c.Key, c => Enum.Parse<UiConfigOption>("NamePlateDispType" + c.Key));

    internal static readonly NameCategory[] Common = Categories.Where(c => c.Group.Length == 0).ToArray();
    internal static readonly IGrouping<string, NameCategory>[] Sections = Categories.Where(c => c.Group.Length != 0).GroupBy(c => c.Group).ToArray();

    internal bool UsesCustomMode
    {
        get
        {
            if (Profile is not { } settings) return false;
            foreach (var row in Categories)
                if (settings.Pending.TryGetValue(row.Key, out var applied) && (!row.KnownModes || applied.Applied != 3))
                    return true;
            return false;
        }
    }
    internal NamesProfile? Profile
    {
        get
        {
            var id = NoireService.PlayerState.ContentId;
            if (id == 0) return null;
            if (!Configuration.Characters.TryGetValue(id, out var profile)) Configuration.Characters[id] = profile = new();
            return profile;
        }
    }

    internal static NativeValue? Read(string key)
    {
        if (!Options.TryGetValue(key, out var option) ||
            !NoireService.GameConfig.TryGet(option, out uint raw) ||
            !NoireService.GameConfig.TryGet(option, out UIntConfigProperties? bounds) || bounds == null)
            return null;
        return new(raw, bounds.Minimum, bounds.Maximum);
    }

    private static bool Write(string key, uint raw)
    {
        if (!Options.TryGetValue(key, out var option) || Read(key) is not { } native || !native.Accepts(raw)) return false;
        NoireService.GameConfig.Set(option, raw);
        return NoireService.GameConfig.TryGet(option, out uint actual) && actual == raw;
    }

    internal string Status { get; private set; } = "";

    internal void Toggle()
    {
        if (Profile is not { } profile) return;
        bool active = profile.IsActive;
        var result = active ? profile.Restore(Read, Write) : profile.Activate(Categories, Read, Write);
        Status = $"{(active ? "Normal" : "Toggled")}: {result.Applied} applied, {result.Unavailable} skipped.";
        if (result.Preserved != 0) Status += $" {result.Preserved} overrides kept.";
        Configuration.Save();
    }

    internal void Include(IEnumerable<NameCategory> categories, bool include)
    {
        if (Profile is not { } profile) return;
        foreach (var c in categories)
            if (include) profile.Excluded.Remove(c.Key); else profile.Excluded.Add(c.Key);
        Configuration.Save();
    }

    internal void Set(string key, bool b, uint? value)
    {
        if (Profile is not { } profile || (value.HasValue && (Read(key) is not { } native || !native.Accepts(value.Value)))) return;
        var s = profile.For(key);
        if (b) s.B = value; else s.A = value;
        Configuration.Save();
    }

    internal void Capture(bool b)
    {
        if (Profile is not { } profile) return;
        int count = 0;
        foreach (var c in Categories)
        {
            if (profile.Excluded.Contains(c.Key) || Read(c.Key) is not { } native || !native.Accepts(native.Current)) continue;
            var s = profile.For(c.Key);
            if (b) s.B = native.Current; else s.A = native.Current;
            count++;
        }
        Status = $"Saved {(b ? "Toggled" : "Normal")}: {count}.";
        Configuration.Save();
    }
}
