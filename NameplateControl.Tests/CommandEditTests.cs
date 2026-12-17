using System.Text;
using Xunit;

namespace NameplateControl.Tests;

public class CommandEditTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void EditsCommitOnceOnEnterOrBlur(bool enter, bool blur)
    {
        var edit = new CommandEdit("/old");
        Type(edit, "/new");
        Assert.False(edit.TrySubmit(false, false, out _));
        Assert.True(edit.TrySubmit(enter, blur, out string value));
        Assert.Equal("/new", value);
        edit.Reset("/new");
        Assert.False(edit.TrySubmit(false, true, out _));
    }

    [Fact]
    public void FailedCommitRestoresOldTextAndDoesNotRetryOnBlur()
    {
        var edit = new CommandEdit("/old");
        Type(edit, "/taken");
        Assert.True(edit.TrySubmit(true, false, out _));
        edit.Reset("/old");
        Assert.False(edit.TrySubmit(false, true, out _));
        Assert.Equal("/old", Encoding.UTF8.GetString(edit.Buffer[..4]));
    }

    [Fact]
    public void ClearingAnEditedFieldSubmitsBlank()
    {
        var edit = new CommandEdit("/old");
        Type(edit, "");
        Assert.True(edit.TrySubmit(false, true, out var value));
        Assert.Empty(value);
    }

    private static void Type(CommandEdit edit, string value)
    {
        var buffer = edit.Buffer;
        int length = Encoding.UTF8.GetBytes(value, buffer);
        buffer[length] = 0;
    }
}