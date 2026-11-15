using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using LootView.Models;
using LootView.UI;

namespace LootView.Windows;

/// <summary>
/// The currencies on their own: the drawer's list in a small frameless window you can put and
/// size anywhere, independent of the loot window, so it works as a little currency HUD. It moves
/// by dragging its header or the space around the rows and resizes from its edges; its
/// background opacity and lock live in Settings. The coin button in the loot window's toolbar
/// and /lv currencies show and hide it.
/// </summary>
public sealed class CurrencyOverlay
{
    private readonly Plugin plugin;

    public CurrencyOverlay(Plugin plugin)
    {
        this.plugin = plugin;
    }

    private Configuration Config => plugin.ConfigService.Configuration;

    private bool Active => Config.ShowCurrencyPanel && Config.CurrencyAlone && Config.CurrencyPanelOpen
                           && Plugin.ClientState.IsLoggedIn;

    public void Draw()
    {
        if (!Active) return;

        using var theme = Theme.Push();
        Theme.UiScale = Math.Clamp(Config.LootWindowScale, LootWindow.MinScale, LootWindow.MaxScale);
        try
        {
            DrawWindow();
        }
        finally
        {
            Theme.UiScale = 1f;
        }
    }

    private void DrawWindow()
    {
        var drawer = plugin.LootWindow.Currencies;
        // The loot window only keeps the readings fresh while it is open; this panel outlives it.
        drawer.Update();

        var viewport = ImGui.GetMainViewport();
        var g = ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X * 0.8f, viewport.Size.Y * 0.25f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(220f, 300f) * g, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(150f, 70f) * g, new Vector2(600f, 1200f) * g);
        ImGui.SetNextWindowBgAlpha(Math.Clamp(Config.CurrencyAloneOpacity, 0f, 1f));

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav;
        if (Config.CurrencyAloneLocked)
            flags |= ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;

        using var padding = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        // The resize grip only shows while the mouse is on it.
        using var grip = ImRaii.PushColor(ImGuiCol.ResizeGrip, Vector4.Zero);
        // The frame fades with the background, so a see-through panel isn't outlined by a solid edge.
        using var border = ImRaii.PushColor(ImGuiCol.Border, Theme.Alpha(Theme.Line, Math.Clamp(Config.CurrencyAloneOpacity, 0f, 1f)));

        if (ImGui.Begin("LootView currencies###LootViewCurrencies", flags))
        {
            ImGui.SetWindowFontScale(Theme.UiScale);
            try
            {
                if (Config.CurrencyAloneOpacity > 0.05f)
                    Theme.DrawWindowBackdrop();

                drawer.DrawContents(ImGui.GetWindowPos(), ImGui.GetWindowSize().X, ImGui.GetWindowSize().Y);
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Error drawing the standalone currency panel");
            }
        }
        ImGui.End();
    }
}
