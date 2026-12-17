using System.Collections;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.Loader;
using Xunit;

namespace NameplateControl.Tests;

public class CommandRegistryTests
{
    [Theory]
    [InlineData(false, "Registered")]
    [InlineData(true, "Conflict")]
    public void RingAliasUsesTheActiveLanguageOnly(bool german, string expected)
    {
        WithRegistry(german, (registry, service) =>
        {
            int calls = 0;
            Assert.Equal(expected, Map(registry, "/ring", () => calls++));
            if (german)
            {
                Assert.False(service.Handlers.Contains("/ring"));
                return;
            }

            var info = service.Handlers["/ring"]!;
            var handler = (Delegate)info.GetType().GetProperty("Handler")!.GetValue(info)!;
            handler.DynamicInvoke("/ring", "");
            Assert.Equal(1, calls);
            registry.GetType().GetMethod("Remove", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(registry, ["/ring"]);
            Assert.False(service.Handlers.Contains("/ring"));
        });
    }

    [Fact]
    public void FailedRouterRegistrationIsNotReportedAsAnOccupiedCommand()
    {
        WithRegistry(false, (registry, service) =>
        {
            service.RejectAdd = true;
            Assert.Equal("Unavailable", Map(registry, "/ring", () => throw new InvalidOperationException()));
            Assert.False(service.Handlers.Contains("/ring"));
            service.RejectAdd = false;
            Assert.Equal("Registered", Map(registry, "/ring", () => {}));
        });
    }

    [Fact]
    public void RouterRollbackCannotRemoveAForeignHandler()
    {
        WithRegistry(false, (registry, service) =>
        {
            Assert.Equal("Registered", Map(registry, "/before", () => {}));
            var existing = service.Handlers["/before"]!;
            var foreign = service.CreateForeign();
            service.RaceHandler = foreign;
            Assert.Equal("Conflict", Map(registry, "/ring", () => throw new InvalidOperationException()));
            Assert.Same(foreign, service.Handlers["/ring"]);
            Assert.Same(existing, service.Handlers["/before"]);
        });
    }

    [Fact]
    public void SettingsCommandsSortBeforeToggleAliasesInInstaller()
    {
        WithRegistry(false, (registry, service) =>
        {
            foreach (var command in new[] { "/a", "/npcarrow", "/nameplatecontrol", "/npc" })
                Assert.Equal("Registered", Map(registry, command, () => { }));

            var installerOrder = service.Handlers.Keys.Cast<string>()
                .Select(key => (Key: key, Value: service.Handlers[key]))
                .Where(entry => (bool)entry.Value!.GetType().GetProperty("ShowInHelp")!.GetValue(entry.Value)!)
                .OrderBy(entry => (int)entry.Value!.GetType().GetProperty("DisplayOrder")!.GetValue(entry.Value)!)
                .ThenBy(entry => entry.Key)
                .Select(entry => entry.Key);

            Assert.Equal(new[] { "/npc", "/nameplatecontrol", "/a", "/npcarrow" }, installerOrder);
        });
    }

    private static string Map(object registry, string key, Action action) => registry.GetType()
        .GetMethod("Map", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(registry, [key, "Test", action])!.ToString()!;

    private static void WithRegistry(bool german, Action<object, FakeCommands> run)
    {
        ShortcutAssemblyTests.WithNoireLib(lib =>
        {
            var ctx = AssemblyLoadContext.GetLoadContext(lib)!;
            var plugin = ctx.LoadFromAssemblyPath(Path.Combine(Path.GetDirectoryName(lib.Location)!, "NameplateControl.dll"));
            var serviceProperty = lib.GetType("NoireLib.NoireService", true)!.GetProperty("CommandManager")!;
            var service = (FakeCommands)DispatchProxy.Create(serviceProperty.PropertyType, typeof(FakeCommands));
            service.Initialize(serviceProperty.PropertyType);
            serviceProperty.SetValue(null, service);

            var routerType = lib.GetType("NoireLib.CommandRouter.NoireCommandRouter", true)!;
            var router = Activator.CreateInstance(routerType, [null, true, false, false, 0, null])!;
            using var lifetime = (IDisposable)router;
            var model = lib.GetType("NoireLib.Helpers.TextCommandInfo", true)!;
            var rows = Array.CreateInstance(model, 1);
            rows.SetValue(german
                ? Activator.CreateInstance(model, [303u, "/targetring", "", "/ring", "", ""])
                : Activator.CreateInstance(model, [1u, "/dance", "", "", "", ""]), 0);

            var registryType = plugin.GetType("NameplateControl.CommandRegistry", true)!;
            var registry = Activator.CreateInstance(registryType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                [router, rows], null)!;
            run(registry, service);
        }, collectible: false);
    }

    public class FakeCommands : DispatchProxy
    {
        public IDictionary Handlers { get; private set; } = null!;
        public object? RaceHandler { private get; set; }
        public bool RejectAdd { private get; set; }
        private readonly HashSet<string> owned = [];
        private object view = null!;
        private Type infoType = null!;

        internal void Initialize(Type serviceType)
        {
            infoType = serviceType.GetMethod("AddHandler")!.GetParameters()[1].ParameterType;
            var viewType = serviceType.GetProperty("Commands")!.PropertyType;
            var dictType = typeof(Dictionary<,>).MakeGenericType(viewType.GetGenericArguments());
            Handlers = (IDictionary)Activator.CreateInstance(dictType)!;
            view = Activator.CreateInstance(viewType, Handlers)!;
        }

        internal object CreateForeign()
        {
            var handlerType = infoType.GetConstructors()[0].GetParameters()[0].ParameterType;
            var noOp = typeof(FakeCommands).GetMethod(nameof(Ignore), BindingFlags.Static | BindingFlags.NonPublic)!;
            return Activator.CreateInstance(infoType, Delegate.CreateDelegate(handlerType, noOp))!;
        }

        private static void Ignore(string command, string args) { }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            switch (targetMethod!.Name)
            {
                case "get_Commands": return view;
                case "AddHandler":
                    var key = (string)args![0]!;
                    if (RaceHandler != null)
                    {
                        Handlers.Add(key, RaceHandler);
                        RaceHandler = null;
                        return false;
                    }
                    if (RejectAdd || Handlers.Contains(key)) return false;
                    Handlers.Add(key, args[1]);
                    owned.Add(key);
                    return true;
                case "RemoveHandler":
                    var removed = (string)args![0]!;
                    if (!owned.Remove(removed)) return false;
                    Handlers.Remove(removed);
                    return true;
                default: throw new NotSupportedException(targetMethod.Name);
            }
        }
    }
}