using Xunit;

namespace NameplateControl.Tests;

public class BindingTests
{
    [Fact]
    public void SharedAliasTogglesEveryBoundFeatureOnce()
    {
        var registered = new HashSet<string>();
        var aliases = new AliasMap(key => registered.Add(key) ? CommandRegistration.Registered : CommandRegistration.Conflict, key => registered.Remove(key), _ => false);
        foreach (var feature in Features.All)
            Assert.True(aliases.Set(feature, " /GrOuP ", out _));
        Assert.Single(registered);
        Assert.Equal(Feature.Names | Feature.Ring | Feature.Arrow, aliases.Resolve("/GROUP"));
        Assert.True(aliases.Set(Feature.Arrow, "  ", out _));
        Assert.Empty(aliases.Get(Feature.Arrow));
        Assert.Equal(Feature.Names | Feature.Ring, aliases.Resolve("/group"));
        Assert.Single(registered);
        aliases.Dispose();
        Assert.Empty(registered);
    }

    [Theory]
    [InlineData("/external", AliasMap.Conflict)]
    [InlineData("/EXTERNAL", AliasMap.Conflict)]
    [InlineData("/nameplatecontrol", AliasMap.Conflict)]
    [InlineData("NPC", AliasMap.Conflict)]
    [InlineData("/NaTiVe", AliasMap.Conflict)]
    [InlineData("/\u30c0\u30f3\u30b9", AliasMap.Conflict)]
    [InlineData("/bad arg", "Use letters, digits or underscores.")]
    [InlineData("/bad\n", "Use letters, digits or underscores.")]
    public void RejectedChangeKeepsOldCommand(string attempted, string expected)
    {
        var registered = new HashSet<string> { "/external" };
        var aliases = new AliasMap(key => registered.Add(key) ? CommandRegistration.Registered : CommandRegistration.Conflict, key => registered.Remove(key), key => key is "/native" or "/\u30c0\u30f3\u30b9");
        Assert.True(aliases.Set(Feature.Names, "/old", out _));
        Assert.False(aliases.Set(Feature.Names, attempted, out string error));
        Assert.Equal(expected, error);
        Assert.Equal("/old", aliases.Get(Feature.Names));
        Assert.Equal(Feature.Names, aliases.Resolve("/old"));
        aliases.Dispose();
        Assert.Equal(new[] { "/external" }, registered);
    }

    [Theory]
    [InlineData("/ring", true, (int)CommandRegistration.Registered, AliasMap.StartupConflict)]
    [InlineData("/ring", false, (int)CommandRegistration.Conflict, AliasMap.StartupConflict)]
    [InlineData("/ring", false, (int)CommandRegistration.Unavailable, AliasMap.StartupUnavailable)]
    [InlineData("/bad arg", false, (int)CommandRegistration.Registered, AliasMap.StartupInvalid)]
    public void RejectedStartupAliasIsNotRegisteredOrLost(string saved, bool isNative, int result, string expected)
    {
        using var aliases = new AliasMap(_ => (CommandRegistration)result, _ => { }, _ => isNative);
        Assert.False(aliases.Set(Feature.Ring, saved, out string error, startup: true));
        Assert.Equal(expected, error);
        Assert.Equal(Feature.None, aliases.Resolve(saved));
        var input = new CommandEdit(saved);
        Assert.False(input.TrySubmit(false, false, out _));
    }
}