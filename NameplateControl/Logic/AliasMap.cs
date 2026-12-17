using System;
using System.Collections.Generic;

namespace NameplateControl;

internal enum CommandRegistration { Registered, Conflict, Unavailable }

internal sealed class AliasMap(Func<string, CommandRegistration> register, Action<string> remove, Func<string, bool> isReserved) : IDisposable
{
    internal const string SettingsCommand = "/nameplatecontrol";
    internal const string SettingsAlias = "/npc";
    internal const int MaxLength = 32;
    internal const string Conflict = "Command already registered.";
    internal const string RegistrationFailed = "Could not register command.";
    internal const string StartupConflict = "Could not register: command already in use.";
    internal const string StartupInvalid = "Could not register: invalid command.";
    internal const string StartupUnavailable = "Could not register: commands unavailable.";
    private readonly Dictionary<string, Feature> groups = new(StringComparer.OrdinalIgnoreCase);
    private readonly string[] current = ["", "", ""];

    internal Feature Resolve(string command) => groups.GetValueOrDefault(command);
    internal string Get(Feature feature) => current[feature.Index()];

    internal bool Set(Feature feature, string input, out string error, bool startup = false)
    {
        error = "";
        var key = string.IsNullOrWhiteSpace(input) ? "" : input.Trim(' ').ToLowerInvariant();
        if (key.Length != 0 && key[0] != '/')
            key = "/" + key;
        if (key.Length != 0 && (key == SettingsCommand || key == SettingsAlias || isReserved(key)))
        {
            error = startup ? StartupConflict : Conflict;
            return false;
        }
        if (key.Length != 0 && (key.Length is < 2 or > MaxLength || !char.IsAsciiLetter(key[1]) ||
            key.AsSpan(1).ContainsAnyExcept("abcdefghijklmnopqrstuvwxyz0123456789_")))
        {
            error = startup ? StartupInvalid : "Use letters, digits or underscores.";
            return false;
        }
        var index = feature.Index();
        var previous = current[index];
        if (key == previous)
            return true;
        if (key.Length != 0)
        {
            if (!groups.ContainsKey(key))
            {
                var result = register(key);
                if (result != CommandRegistration.Registered)
                {
                    error = result == CommandRegistration.Conflict
                        ? startup ? StartupConflict : Conflict
                        : startup ? StartupUnavailable : RegistrationFailed;
                    return false;
                }
            }
            groups[key] = Resolve(key) | feature;
        }
        current[index] = key;
        if (previous.Length != 0)
        {
            var remaining = groups[previous] & ~feature;
            if (remaining == Feature.None)
            {
                groups.Remove(previous);
                remove(previous);
            }
            else
                groups[previous] = remaining;
        }
        return true;
    }

    public void Dispose()
    {
        foreach (var key in groups.Keys)
            remove(key);
        groups.Clear();
        Array.Fill(current, "");
    }
}
