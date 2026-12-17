using Dalamud.Bindings.ImGui;
using NoireLib.UI;
using System;
using System.Collections.Generic;

namespace NameplateControl;

internal static class CategoryPanel
{
    private static readonly string[] KnownLabels = ["Always", "During Battle", "When Targeted", "Never"];

    internal static void Draw(NameControls names)
    {
        if (names.Profile is not { } settings)
        {
            NoireText.Muted("Log in to edit nameplate settings.");
            return;
        }
        if (settings.IsActive) NoireText.Muted("Edits apply next time names are toggled off.");
        else NoireText.Muted("Only checked categories change.");
        if (ImGui.SmallButton("Select All")) names.Include(NameControls.Categories, true);
        ImGui.SameLine();
        if (ImGui.SmallButton("Clear Selection")) names.Include(NameControls.Categories, false);

        foreach (var row in NameControls.Common) DrawCategory(names, settings, row);

        if (ImGui.TreeNode("Advanced categories"))
        {
            foreach (var section in NameControls.Sections)
            {
                if (!ImGui.TreeNode(section.Key)) continue;
                try
                {
                    if (ImGui.SmallButton("Include Group")) names.Include(section, true);
                    ImGui.SameLine();
                    if (ImGui.SmallButton("Exclude Group")) names.Include(section, false);
                    foreach (var row in section) DrawCategory(names, settings, row);
                }
                finally { ImGui.TreePop(); }
            }
            if (ImGui.TreeNode("Capture game settings"))
            {
                NoireText.Muted("Set a mode in Character Configuration, then save it here.");
                if (ImGui.Button("Save as Normal")) names.Capture(false);
                ImGui.SameLine();
                if (ImGui.Button("Save as Toggled")) names.Capture(true);
                ImGui.TreePop();
            }
            ImGui.TreePop();
        }
        if (!string.IsNullOrEmpty(names.Status)) NoireText.Muted(names.Status);
    }

    private static void DrawCategory(NameControls names, NamesProfile settings, NameCategory row)
    {
        ImGui.PushID(row.Key);
        bool included = !settings.Excluded.Contains(row.Key);
        if (ImGui.Checkbox(row.Label, ref included))
            names.Include([row], included);
        if (included)
        {
            ImGui.Indent();
            var targets = settings.Targets.GetValueOrDefault(row.Key);
            ModePicker(names, row, false, targets?.A);
            ModePicker(names, row, true, targets?.B);
            ImGui.Unindent();
        }
        ImGui.PopID();
    }

    private static void ModePicker(NameControls names, NameCategory row, bool toggled, uint? current)
    {
        var fallback = !toggled ? "Restore Previous" : row.KnownModes ? "Never (default)" : "Unchanged";
        var value = !current.HasValue ? fallback :
            row.KnownModes && current.Value < KnownLabels.Length ? KnownLabels[(int)current.Value] : "Saved Game Setting";
        ImGui.SetNextItemWidth(MathF.Min(NoireLayout.ContentWidth() * 0.62f, NoireUI.Scaled(200)));
        if (!ImGui.BeginCombo(toggled ? "When toggled" : "Normal", value)) return;
        try
        {
            if (ImGui.Selectable(fallback, current == null)) names.Set(row.Key, toggled, null);
            if (NameControls.Read(row.Key) is not { } native) return;
            if (row.KnownModes)
                for (uint i = 0; i < KnownLabels.Length; i++)
                {
                    if (native.Accepts(i) && ImGui.Selectable(KnownLabels[(int)i], current == i))
                        names.Set(row.Key, toggled, i);
                }
            if (ImGui.Selectable("Save Current Game Setting")) names.Set(row.Key, toggled, native.Current);
        }
        finally { ImGui.EndCombo(); }
    }
}
