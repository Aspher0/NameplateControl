using Castle.Core.Configuration;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using NoireLib;
using NoireLib.CommandRouter;
using NoireLib.Configuration;
using NoireLib.Helpers;
using NoireLib.HotkeyManager;
using System;

namespace NameplateControl;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;

    internal static readonly string[] Labels = ["Nameplates", "Target Ring", "Target Arrow"];
    internal static readonly string[] Bindings = ["NameplateControl.Names", "NameplateControl.Ring", "NameplateControl.Arrow"];
    internal string[] Commands { get; set; } = ["/npcnames", "/npcring", "/npcarrow"];

    private readonly WindowSystem windows = new("NameplateControl");
    private readonly ControlWindow window;

    private readonly AliasMap aliases;
    private readonly NoireHotkeyManager hotkeys;
    private readonly CommandRegistry commands;
    private readonly HotkeyEntry?[] hotkeyEntries = new HotkeyEntry?[Features.All.Length];
    private readonly IDisposable arrowDraw;
    private readonly string[] errors = ["", "", ""];

    private bool ownsSettings;
    private bool ownsSettingsAlias;
    private bool disposed;

    internal NameControls Names { get; }

    /// <summary>Registers the display controls.</summary>
    /// <param name="pluginInterface">Dalamud plugin interface.</param>
    public Plugin()
    {
        NoireLibMain.Initialize(PluginInterface, this);

        Names = new NameControls();
        hotkeys = NoireLibMain.AddModule(new NoireHotkeyManager("DisplayShortcuts", enableLogging: false));
        var router = NoireLibMain.AddModule(new NoireCommandRouter("DisplayCommands", enableLogging: false, enableAutoHelp: false)
            .SetMaxHistorySize(0)
            .SetSeparateDalamudHelpEntries(false));
        commands = new CommandRegistry(router, TextCommandHelper.ReadAll());
        aliases = new AliasMap(AddCommand, commands.Remove, commands.IsNative);
        arrowDraw = AddonHelper.RegisterLifecycleListener(AddonEvent.PreDraw, "_TargetCursor", (_, args) =>
        {
            if (Configuration.ArrowHidden) args.PreventOriginal();
        });
        window = new ControlWindow(this, hotkeys);
        try
        {
            ownsSettingsAlias = commands.Map(AliasMap.SettingsAlias, "Open Name Plate Control.", OpenSettings) == CommandRegistration.Registered;
            ownsSettings = commands.Map(AliasMap.SettingsCommand, "Open Name Plate Control.", OpenSettings) == CommandRegistration.Registered;
            foreach (var feature in Features.All)
            {
                var i = feature.Index();
                aliases.Set(feature, Commands[i] ?? "", out errors[i], startup: true);
                var entry = new HotkeyEntry(Bindings[i], Labels[i], default, () => Toggle(feature), true, HotkeyActivationMode.Pressed);
                if (!hotkeys.RegisterHotkey(entry)) throw new InvalidOperationException($"Duplicate shortcut: {Bindings[i]}");
                // Registration loads persisted options.
                entry.ActivationMode = HotkeyActivationMode.Pressed;
                entry.RequireGameFocus = true;
                entry.BlockWhenTextInputActive = Configuration.BlockGameTyping;
                entry.BlockWhenImGuiTextInputActive = Configuration.BlockImGuiTyping;
                entry.BlockGameInput = false;
                hotkeyEntries[i] = entry;
            }
            windows.AddWindow(window);
            PluginInterface.UiBuilder.Draw += windows.Draw;
            PluginInterface.UiBuilder.OpenMainUi += OpenSettings;
            PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private CommandRegistration AddCommand(string command) => commands.Map(command, "Toggle assigned controls.", () => Toggle(aliases.Resolve(command)));

    private void OpenSettings() => window.IsOpen = true;

    internal string Command(Feature feature) => Commands[feature.Index()] ?? "";
    internal string Error(Feature feature) => errors[feature.Index()];
    internal bool SettingsCommandAvailable => ownsSettings || ownsSettingsAlias;

    internal void ClearCommandError(Feature feature) => errors[feature.Index()] = "";

    internal void Rebind(Feature feature, string command)
    {
        int i = feature.Index();
        if (!commands.NativeAvailable && !string.IsNullOrWhiteSpace(command))
        {
            errors[i] = "Commands unavailable.";
            return;
        }
        if (!aliases.Set(feature, command, out errors[i])) return;
        string accepted = aliases.Get(feature);
        if (accepted == Commands[i]) return;
        Commands[i] = accepted;
    }

    internal bool BlockGameTyping
    {
        get => Configuration.BlockGameTyping;
        set
        {
            if (Configuration.BlockGameTyping == value) return;
            Configuration.BlockGameTyping = value;
            foreach (var entry in hotkeyEntries)
                if (entry != null) entry.BlockWhenTextInputActive = value;
            Configuration.Save();
        }
    }

    internal bool BlockImGuiTyping
    {
        get => Configuration.BlockImGuiTyping;
        set
        {
            if (Configuration.BlockImGuiTyping == value) return;
            Configuration.BlockImGuiTyping = value;
            foreach (var entry in hotkeyEntries)
                if (entry != null) entry.BlockWhenImGuiTextInputActive = value;
            Configuration.Save();
        }
    }

    internal bool? Shown(Feature feature) => feature switch
    {
        Feature.Names => Names.Profile is { } profile ? !profile.IsActive : null,
        Feature.Arrow => !Configuration.ArrowHidden,
        Feature.Ring => NativeRing.TryRead(out var visible) ? visible == 1 : null,
        _ => null
    };

    internal void Toggle(Feature mask)
    {
        if (disposed || mask == Feature.None) return;
        if (!NoireService.Framework.IsInFrameworkUpdateThread)
        {
            _ = AsyncHelper.RunOnFrameworkThreadAsync(() => Toggle(mask));
            return;
        }
        if ((mask & Feature.Names) != 0) Names.Toggle();
        if ((mask & Feature.Arrow) != 0)
        {
            Configuration.ArrowHidden = !Configuration.ArrowHidden;
            Configuration.Save();
        }
        if ((mask & Feature.Ring) != 0 && !NativeRing.Toggle())
            NoireService.ChatGui.PrintError("[Name Plate Control] Target ring unavailable.");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        PluginInterface.UiBuilder.Draw -= windows.Draw;
        hotkeys.StopListening();
        PluginInterface.UiBuilder.OpenMainUi -= OpenSettings;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        windows.RemoveAllWindows();
        window.Dispose();
        aliases.Dispose();
        if (ownsSettingsAlias) commands.Remove(AliasMap.SettingsAlias);
        if (ownsSettings) commands.Remove(AliasMap.SettingsCommand);

        arrowDraw.Dispose();
        NoireLibMain.Dispose();
    }
}
