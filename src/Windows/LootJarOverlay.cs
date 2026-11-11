using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using LootView.Models;
using LootView.UI;

namespace LootView.Windows;

/// <summary>
/// The jar on its own: the same jar as the loot window's jar view, in a frameless window you can
/// put and size anywhere. It fades back while nothing is happening and comes forward when
/// something drops in or you hover it. It gives way while the loot window is showing the jar,
/// so the one jar is never drawn twice. Only the jar shows: no frame, no buttons. Its options live
/// in Settings, and it moves by dragging the space around the glass and resizes from its edges.
/// </summary>
public sealed class LootJarOverlay
{
    /// <summary>How long the jar stays fully visible after something happened in it.</summary>
    private const float AwakeSeconds = 8f;

    private readonly Plugin plugin;
    private float alpha = 1f;
    private bool hovered;

    public LootJarOverlay(Plugin plugin)
    {
        this.plugin = plugin;
    }

    private Configuration Config => plugin.ConfigService.Configuration;

    private bool Active => Config.JarAlone && Plugin.ClientState.IsLoggedIn && !plugin.LootWindow.ShowsJar;

    /// <summary>Turns the jar on by itself and pours sample drops into it.</summary>
    public void Preview()
    {
        Config.JarAlone = true;
        if (plugin.LootWindow.ShowsJar)
        {
            Config.LootJarView = false;
        }
        plugin.ConfigService.Save();
        plugin.LootWindow.Jar.Preview();
    }

    public void Draw()
    {
        if (!Active)
        {
            hovered = false;
            alpha = 1f;
            return;
        }

        var jar = plugin.LootWindow.Jar;
        var dt = Math.Clamp(ImGui.GetIO().DeltaTime, 0f, 0.1f);

        // Awake while you're looking at it, while something moves in it, or while the settings are
        // open so you can see where it is; otherwise it settles back to the idle opacity.
        var awake = hovered || jar.IsBusy || plugin.ConfigWindow.IsOpen
                    || (DateTime.Now - jar.LastChange).TotalSeconds < AwakeSeconds;
        var target = awake ? 1f : Math.Clamp(Config.JarAloneIdleOpacity, 0f, 1f);
        var rate = awake ? 6f : 1.2f;
        alpha += (target - alpha) * (1f - MathF.Exp(-rate * dt));

        using var theme = Theme.Push();
        Theme.UiScale = Math.Clamp(Config.LootWindowScale, LootWindow.MinScale, LootWindow.MaxScale);
        try
        {
            DrawWindow(jar);
        }
        finally
        {
            Theme.UiScale = 1f;
        }
    }

    private void DrawWindow(LootJar jar)
    {
        var viewport = ImGui.GetMainViewport();
        var g = ImGuiHelpers.GlobalScale;
        ImGui.SetNextWindowPos(viewport.Pos + new Vector2(viewport.Size.X * 0.78f, viewport.Size.Y * 0.3f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(210f, 300f) * g, ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(120f, 170f) * g, new Vector2(700f, 900f) * g);

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoFocusOnAppearing |
                    ImGuiWindowFlags.NoNav;
        if (Config.JarAloneLocked)
            flags |= ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;

        // A whisper rather than nothing, so ImGui keeps treating the window as there to hover.
        using var fade = ImRaii.PushStyle(ImGuiStyleVar.Alpha, Math.Max(alpha, 0.01f));
        using var padding = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(Theme.Px(6f)));
        using var border = ImRaii.PushStyle(ImGuiStyleVar.WindowBorderSize, 0f);
        // The resize grip only shows while the mouse is on it.
        using var grip = ImRaii.PushColor(ImGuiCol.ResizeGrip, Vector4.Zero);

        if (ImGui.Begin("LootView jar###LootViewJarAlone", flags))
        {
            ImGui.SetWindowFontScale(Theme.UiScale);
            try
            {
                jar.Draw();

                hovered = ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByPopup | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem | ImGuiHoveredFlags.ChildWindows);
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Error drawing the standalone loot jar");
            }
        }
        ImGui.End();
    }
}
