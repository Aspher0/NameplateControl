using System;
using System.Text;

namespace NameplateControl;

internal sealed class CommandEdit
{
    private readonly byte[] input = new byte[AliasMap.MaxLength + 1];
    private string committed = "";

    internal CommandEdit(string value) => Reset(value);
    internal Span<byte> Buffer => input;

    internal bool TrySubmit(bool enter, bool blurAfterEdit, out string value)
    {
        value = "";
        if (!enter && !blurAfterEdit) return false;
        int length = Buffer.IndexOf((byte)0);
        value = Encoding.UTF8.GetString(Buffer[..(length < 0 ? input.Length : length)]);
        return value != committed;
    }

    internal void Reset(string value)
    {
        committed = value;
        Encoding.UTF8.GetEncoder().Convert(value, Buffer[..^1], true, out _, out int written, out _);
        input[written] = 0;
    }
}
