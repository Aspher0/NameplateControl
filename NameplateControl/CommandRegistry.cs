using NoireLib;
using NoireLib.CommandRouter;
using NoireLib.Helpers;
using System;
using System.Collections.Generic;

namespace NameplateControl;

internal sealed class CommandRegistry
{
    private readonly NoireCommandRouter router;
    private readonly HashSet<string> native = new(StringComparer.OrdinalIgnoreCase);

    internal CommandRegistry(NoireCommandRouter router, IReadOnlyList<TextCommandInfo> commands)
    {
        this.router = router;
        NativeAvailable = commands.Count != 0;
        foreach (var item in commands)
        {
            foreach (var spelling in item.Spellings())
            {
                string word = TextCommandHelper.Normalize(spelling);
                if (word.Length != 0) native.Add("/" + word);
            }
        }
    }

    internal bool NativeAvailable { get; }
    internal bool IsNative(string command) => native.Contains(command);

    internal CommandRegistration Map(string command, string help, Action action)
    {
        if (!NativeAvailable) return CommandRegistration.Unavailable;
        if (IsNative(command) || IsRegistered(command)) return CommandRegistration.Conflict;

        int order = command switch
        {
            AliasMap.SettingsAlias => 0,
            AliasMap.SettingsCommand => 1,
            _ => int.MaxValue,
        };
        router.Map(command).WithHelp(help).WithDisplayOrder(order).ShowDetailedDalamudHelp(false).Handle(action);
        if (Owns(command)) return CommandRegistration.Registered;

        bool taken = IsRegistered(command);
        // Dalamud's scoped service only removes registrations it owns.
        router.Unmap(command);
        return taken ? CommandRegistration.Conflict : CommandRegistration.Unavailable;
    }

    internal void Remove(string command)
    {
        if (Owns(command)) router.Unmap(command);
    }

    private bool Owns(string command) =>
        NoireService.CommandManager.Commands.TryGetValue(command, out var info) && ReferenceEquals(info.Handler.Target, router);

    private static bool IsRegistered(string command)
    {
        foreach (var existing in NoireService.CommandManager.Commands.Keys)
            if (StringComparer.OrdinalIgnoreCase.Equals(existing, command)) return true;
        return false;
    }
}
