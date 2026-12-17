using Dalamud.Game.Config;
using NoireLib;

namespace NameplateControl;

internal static class NativeRing
{
    internal static bool TryRead(out uint value) => NoireService.GameConfig.TryGet(UiControlOption.TargetCircleType, out value) && value <= 1;

    internal static bool Toggle()
    {
        if (!TryRead(out var current)) return false;
        uint next = 1u - current;
        NoireService.GameConfig.Set(UiControlOption.TargetCircleType, next);
        return TryRead(out var actual) && actual == next;
    }
}