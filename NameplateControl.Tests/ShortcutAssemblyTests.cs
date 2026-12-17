using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace NameplateControl.Tests;

public class ShortcutAssemblyTests
{
    [Fact]
    public void SharedChordYieldsOneActivationPerEntryPerPress()
    {
        WithNoireLib(lib =>
        {
            var managerType = lib.GetType("NoireLib.HotkeyManager.NoireHotkeyManager", true)!;
            var entryType = lib.GetType("NoireLib.HotkeyManager.HotkeyEntry", true)!;
            var manager = Activator.CreateInstance(managerType, new object?[] { null, false, false, false, null })!;
            using var lifetime = (IDisposable)manager;
            var eval = managerType.GetMethod("EvaluateActivation", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var entries = Enumerable.Range(0, 3).Select(_ => Activator.CreateInstance(entryType)!).ToArray();
            int[] counts = [0, 0, 0];
            bool[] samples = [false, true, true, true, false, true, true, false];
            for (int tick = 0; tick < samples.Length; tick++)
                for (int i = 0; i < entries.Length; i++)
                    if ((bool)eval.Invoke(manager, [entries[i], samples[tick], samples[tick], 16L * tick])!)
                        counts[i]++;
            Assert.Equal(new[] { 2, 2, 2 }, counts);
        });
    }

    [Theory]
    [InlineData((int)Feature.Names)]
    [InlineData((int)Feature.Ring)]
    [InlineData((int)Feature.Arrow)]
    [InlineData((int)(Feature.Names | Feature.Ring))]
    [InlineData((int)(Feature.Names | Feature.Arrow))]
    [InlineData((int)(Feature.Ring | Feature.Arrow))]
    public void SwitchAnimationsSettleIndependently(int mask)
    {
        WithNoireLib(lib =>
        {
            int frame = 0;
            float time = 0;
            var uiType = lib.GetType("NoireLib.UI.NoireUI", true)!;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            uiType.GetProperty("FrameOverride", flags)!.SetValue(null, (Func<int>)(() => frame));
            uiType.GetProperty("TimeOverride", flags)!.SetValue(null, (Func<float>)(() => time));
            uiType.GetProperty("ReducedMotion")!.SetValue(null, false);

            var easingType = lib.GetType("NoireLib.UI.UiEasing", true)!;
            var easing = Enum.Parse(easingType, "OutCubic");
            var ease = lib.GetType("NoireLib.UI.NoireAnim", true)!.GetMethod("Ease",
                [typeof(string), typeof(string), typeof(float), typeof(float), easingType])!;
            var labels = Features.All.Select(Features.ToggleLabel).ToArray();
            var targets = Features.All.Select(f => ((Feature)mask & f) == 0 ? 0f : 1f).ToArray();
            var travel = new float[labels.Length];
            for (frame = 0; frame < 20; frame++)
            {
                time = frame * 0.016f;
                for (int i = 0; i < labels.Length; i++)
                    travel[i] = (float)ease.Invoke(null, [labels[i], "toggle", frame == 0 ? 0f : targets[i], 0.14f, easing])!;
            }

            Assert.Equal(targets, travel);
        });
    }

    private static readonly Lazy<Assembly> SharedNoireLib = new(() => LoadNoireLib(false));

    internal static void WithNoireLib(Action<Assembly> use, bool collectible = true)
    {
        var lib = collectible ? LoadNoireLib(true) : SharedNoireLib.Value;
        try { use(lib); }
        finally { if (collectible) AssemblyLoadContext.GetLoadContext(lib)!.Unload(); }
    }

    private static Assembly LoadNoireLib(bool collectible)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "NameplateControl.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        var output = Environment.GetEnvironmentVariable("NAMEPLATECONTROL_TEST_OUTPUT") ??
            Path.Combine(root.FullName, "NameplateControl", "bin", "Debug");
        string dev = Environment.GetEnvironmentVariable("DALAMUD_HOME") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev");
        var context = new AssemblyLoadContext("NameplateControlTests", isCollectible: collectible);
        context.Resolving += (ctx, name) =>
        {
            foreach (var dir in new[] { output, dev })
            {
                var full = Path.Combine(dir, name.Name + ".dll");
                if (File.Exists(full)) return ctx.LoadFromAssemblyPath(full);
            }
            return null;
        };
        return context.LoadFromAssemblyPath(Path.Combine(output, "NoireLib.dll"));
    }
}