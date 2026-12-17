using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using NoireLib.HotkeyManager;
using NoireLib.UI;
using System;
using System.Numerics;

namespace NameplateControl;

internal sealed class ControlWindow : Window, IDisposable
{
    private const string LogoId = "NameplateControl.Logo";
    private const float LogoSize = 32;
    private readonly Plugin plugin;
    private readonly NoireHotkeyManager hotkeys;
    private readonly CommandEdit[] drafts;

    internal ControlWindow(Plugin plugin, NoireHotkeyManager hotkeys) : base("Name Plate Control###NameplateControl")
    {
        this.plugin = plugin;
        this.hotkeys = hotkeys;
        NoireIcons.Register(LogoId, UiImageSource.FromManifestResource(typeof(ControlWindow).Assembly, "NameplateControl.Logo.png"));
        drafts = Array.ConvertAll(Features.All, f => new CommandEdit(plugin.Command(f)));
        Size = new Vector2(620, 390);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(420, 364), MaximumSize = new Vector2(float.MaxValue) };
    }

    public override void Draw()
    {
        DrawHeader();
        if (!plugin.SettingsCommandAvailable)
            NoireText.Muted("Open settings from Dalamud.");
        DrawTable();

        ImGui.Spacing();
        NoireLayout.Collapsible("NameplateControl.Categories", "Nameplate settings", plugin.Names, static names => CategoryPanel.Draw(names));
        ImGui.Spacing();
        bool blockGame = plugin.BlockGameTyping;
        if (ImGui.Checkbox("Block shortcuts in game text fields", ref blockGame)) plugin.BlockGameTyping = blockGame;
        bool blockImGui = plugin.BlockImGuiTyping;
        if (ImGui.Checkbox("Block shortcuts in ImGui text fields", ref blockImGui)) plugin.BlockImGuiTyping = blockImGui;
    }

    private static void DrawHeader()
    {
        float y = ImGui.GetCursorPosY();
        NoireIcons.Draw(LogoId, LogoSize);
        ImGui.SameLine();
        ImGui.SetCursorPosY(y + MathF.Max(0, (NoireUI.Scaled(LogoSize) - NoireText.LineHeight(TextSize.Heading)) / 2));
        NoireText.Draw("Name Plate Control", TextSize.Heading);
        ImGui.Spacing();
    }

    private void DrawTable()
    {
        if (!ImGui.BeginTable("DisplayControls", 4, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg)) return;
        try
        {
            ImGui.TableSetupColumn("Display", ImGuiTableColumnFlags.WidthFixed, NoireUI.Scaled(94));
            ImGui.TableSetupColumn("State", ImGuiTableColumnFlags.WidthFixed, NoireUI.Scaled(104));
            ImGui.TableSetupColumn("Command", ImGuiTableColumnFlags.WidthStretch, 1.15f);
            ImGui.TableSetupColumn("Shortcut", ImGuiTableColumnFlags.WidthStretch, 1.05f);
            ImGui.TableHeadersRow();
            foreach (var feature in Features.All)
            {
                ImGui.PushID(feature.Index());
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.AlignTextToFramePadding();
                NoireText.Draw(Plugin.Labels[feature.Index()]);
                ImGui.TableSetColumnIndex(1);
                DrawToggle(feature);
                ImGui.TableSetColumnIndex(2);
                DrawCommandField(feature);
                ImGui.TableSetColumnIndex(3);
                DrawShortcut(feature);
                ImGui.PopID();
            }
        }
        finally { ImGui.EndTable(); }
    }

    public override void OnClose() => hotkeys.StopListening();

    public void Dispose() => NoireIcons.Unregister(LogoId);

    private void DrawShortcut(Feature feature)
        => hotkeys.DrawKeybindInputButton(Plugin.Bindings[feature.Index()], "", new Vector2(NoireLayout.ContentWidth(), 0));

    private void DrawToggle(Feature feature)
    {
        var state = plugin.Shown(feature);
        var shown = state ?? false;
        ImGui.BeginDisabled(!state.HasValue);
        if (NoireButtons.Toggle(feature.ToggleLabel(), ref shown)) plugin.Toggle(feature);
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        NoireText.Draw(!state.HasValue ? "N/A" : feature == Feature.Names
            ? shown ? "Normal" : plugin.Names.UsesCustomMode ? "Custom" : "Hidden"
            : shown ? "Shown" : "Hidden");
    }

    private void DrawCommandField(Feature feature)
    {
        ImGui.SetNextItemWidth(-1);
        ImGui.PushTextWrapPos(0);
        try
        {
            NoireInputs.Validated(Plugin.Bindings[feature.Index()], plugin.Error(feature), (Window: this, Feature: feature),
                static state => state.Window.DrawCommandInput(state.Feature));
        }
        finally { ImGui.PopTextWrapPos(); }
    }

    private bool DrawCommandInput(Feature feature)
    {
        var draft = drafts[feature.Index()];
        bool enter = ImGui.InputTextWithHint("##command", "Command"u8, draft.Buffer, ImGuiInputTextFlags.EnterReturnsTrue);
        bool blur = ImGui.IsItemDeactivatedAfterEdit();
        if (!enter && !blur && ImGui.IsItemEdited()) plugin.ClearCommandError(feature);
        if (!draft.TrySubmit(enter, blur, out string text)) return false;
        plugin.Rebind(feature, text);
        draft.Reset(plugin.Command(feature));
        return true;
    }
}
