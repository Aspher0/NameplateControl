using System;

namespace NameplateControl;

[Flags]
internal enum Feature { None = 0, Names = 1, Ring = 2, Arrow = 4 }

internal static class Features
{
    internal static readonly Feature[] All = [Feature.Names, Feature.Ring, Feature.Arrow];
    internal static int Index(this Feature f) => f switch
    {
        Feature.Names => 0,
        Feature.Ring => 1,
        Feature.Arrow => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(f))
    };

    // NoireAnim keys by the raw label, not the ImGui ID stack.
    internal static string ToggleLabel(this Feature f) => f switch
    {
        Feature.Names => "###NameplateControl.Names.Toggle",
        Feature.Ring => "###NameplateControl.Ring.Toggle",
        Feature.Arrow => "###NameplateControl.Arrow.Toggle",
        _ => throw new ArgumentOutOfRangeException(nameof(f))
    };
}
