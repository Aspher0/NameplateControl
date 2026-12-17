using Xunit;

namespace NameplateControl.Tests;

public class NamesProfileTests
{
    private static readonly NameCategory friend = new("Friend", "", "", true);
    private static readonly NameCategory party = new("Party", "", "", true);
    private static readonly NameCategory pvp = new("Feast", "", "");
    private static readonly NameCategory[] rows = [friend, party, pvp];

    [Fact]
    public void UnknownCategoryNeverGetsGuessedModeAndExcludedFriendIsUntouched()
    {
        var p = new NamesProfile();
        p.Excluded.Add(friend.Key);
        var values = new Dictionary<string, uint> { ["Friend"] = 0, ["Party"] = 1, ["Feast"] = 1 };
        NativeValue? Read(string k) => new(values[k], 0, 4);
        bool Write(string k, uint v) { values[k] = v; return true; }
        Assert.Equal(new ProfileResult(1, 1, 0), p.Activate(rows, Read, Write));
        Assert.Equal((0u, 3u, 1u), (values["Friend"], values["Party"], values["Feast"]));
        Assert.Equal(new ProfileResult(1, 0, 0), p.Restore(Read, Write));
        Assert.Equal(1u, values["Party"]);
        Assert.False(p.IsActive);
    }

    [Fact]
    public void UnlabelledNativeModeCanRoundTripAsOpaqueValue()
    {
        var p = new NamesProfile();
        p.For(pvp.Key).B = 4;
        p.For(pvp.Key).A = 1;
        uint value = 2;
        NativeValue? Read(string _) => new(value, 0, 4);
        bool Write(string _, uint v) { value = v; return true; }
        p.Activate([pvp], Read, Write);
        Assert.Equal(4u, value);
        Assert.Equal(1, p.Restore(Read, Write).Applied);
        Assert.Equal(1u, value);
    }

    [Fact]
    public void ChangedOrUnsupportedSettingsAreNotOverwritten()
    {
        var p = new NamesProfile();
        p.For(pvp.Key).B = 7;
        var calls = new List<string>();
        var values = new Dictionary<string, uint> { ["Friend"] = 0, ["Party"] = 0, ["Feast"] = 1 };
        NativeValue? Read(string k) => new(values[k], 0, 4);
        bool Write(string k, uint v) { calls.Add(k); values[k] = v; return true; }
        p.Activate(rows, Read, Write);
        Assert.DoesNotContain("Feast", calls);
        values["Friend"] = 2; // game UI edited it
        Assert.Equal(new ProfileResult(1, 0, 1), p.Restore(Read, Write));
        Assert.Equal(2u, values["Friend"]);
    }

    [Fact]
    public void FailedRestoreRemainsRetryableAndDoesNotReactivate()
    {
        var p = new NamesProfile();
        uint value = 0;
        NativeValue? Read(string _) => new(value, 0, 3);
        bool Write(string _, uint v) { value = v; return true; }
        p.Activate([friend], Read, Write);
        Assert.Equal(1, p.Restore(Read, (_, _) => false).Unavailable);
        Assert.True(p.IsActive);
        Assert.Equal(default, p.Activate([friend], Read, (_, _) => throw new Exception()));
        Assert.Equal(1, p.Restore(Read, Write).Applied);
        Assert.False(p.IsActive);
    }

    [Fact]
    public void EditsToActiveProfileDoNotChangeOwnedRestoreAndApplyNextActivation()
    {
        var p = new NamesProfile();
        var values = new Dictionary<string, uint> { ["Friend"] = 0, ["Party"] = 2 };
        var writes = new List<string>();
        NativeValue? Read(string k) => new(values[k], 0, 4);
        bool Write(string k, uint v) { writes.Add(k); values[k] = v; return true; }
        p.Excluded.Add(party.Key);
        p.Activate([friend, party], Read, Write);
        Assert.Equal(3u, values["Friend"]);
        Assert.Equal(new[] { "Friend" }, writes);

        p.Excluded.Add(friend.Key);
        p.Excluded.Remove(party.Key);
        p.For(friend.Key).A = 2;
        p.For(party.Key).B = 1;
        Assert.Single(writes);

        p.Restore(Read, Write);
        Assert.Equal(0u, values["Friend"]);
        Assert.Equal(2u, values["Party"]);
        values["Party"] = 4;
        p.Activate([friend, party], Read, Write);
        Assert.Equal(0u, values["Friend"]);
        Assert.Equal(1u, values["Party"]);
        p.Restore(Read, Write);
        Assert.Equal(4u, values["Party"]);
    }
}