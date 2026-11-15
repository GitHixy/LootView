using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using LootView.Models;
using LootView.Services;
using LootView.UI;

namespace LootView.Windows;

/// <summary>
/// The currency drawer: a narrow panel that slides out from behind one side of the loot window,
/// listing every currency the player holds with its cap and weekly limit. It is its own ImGui
/// window, placed against the loot window every frame, so it follows it when moved or resized.
/// The same list can also stand on its own (see <see cref="CurrencyOverlay"/>), and in both the
/// player can drag currencies into their own order and hide the ones they don't care about.
/// </summary>
public sealed class CurrencyDrawer
{
    // Measurements follow the loot window's scale, which is still current when the drawer draws.
    private static float DrawerWidth => Theme.Px(210f);
    private static float Gap => Theme.Px(4f);
    private static float RowHeight => Theme.Px(24f);
    private static float IconSize => Theme.Px(18f);
    private static float Pad => Theme.Px(8f);
    private static float HeaderHeight => Theme.Px(26f);

    /// <summary>Seconds a full open or close takes.</summary>
    private const float SlideSeconds = 0.28f;

    /// <summary>How long a currency gain stays highlighted.</summary>
    public const float GainSeconds = 4f;

    private readonly Plugin plugin;
    private readonly CurrencyService currencies = new();

    /// <summary>0 closed, 1 open; eased when drawn.</summary>
    private float progress;

    /// <summary>A row dragged past its neighbour this frame, applied once the list is drawn.</summary>
    private (uint From, uint To)? pendingSwap;

    public CurrencyDrawer(Plugin plugin)
    {
        this.plugin = plugin;
        progress = plugin.ConfigService.Configuration.CurrencyPanelOpen ? 1f : 0f;
    }

    private Configuration Config => plugin.ConfigService.Configuration;

    public void RequestRefresh() => currencies.RequestRefresh();

    /// <summary>A currency went up in the last few seconds; the toolbar button uses it to hint at a closed drawer.</summary>
    public bool HasRecentGain
    {
        get
        {
            var now = DateTime.Now;
            var hidden = Config.HiddenCurrencies;
            foreach (var c in currencies.Entries)
                if ((now - c.GainedAt).TotalSeconds < GainSeconds && !hidden.Contains(c.ItemId)) return true;
            return false;
        }
    }

    /// <summary>
    /// Keeps the readings fresh even while the drawer is shut, so a gain made with it closed
    /// is not flashed again the moment it opens.
    /// </summary>
    public void Update() => currencies.Update();

    /// <summary>How many currencies are hidden among the ones the player holds.</summary>
    public int HiddenCount => currencies.Entries.Count(c => Config.HiddenCurrencies.Contains(c.ItemId));

    /// <summary>Brings every hidden currency back.</summary>
    public void ShowHidden()
    {
        Config.HiddenCurrencies.Clear();
        plugin.ConfigService.Save();
    }

    /// <summary>Goes back to the game's own order.</summary>
    public void ResetOrder()
    {
        Config.CurrencyOrder.Clear();
        plugin.ConfigService.Save();
    }

    /// <summary>
    /// The currencies in the player's order: the ones they placed first, by their place, then any
    /// they never moved in the game's own order, so a currency new to them lands at the bottom.
    /// </summary>
    private List<CurrencyEntry> Ordered(bool includeHidden)
    {
        var config = Config;
        var place = new Dictionary<uint, int>();
        for (var i = 0; i < config.CurrencyOrder.Count; i++)
            place.TryAdd(config.CurrencyOrder[i], i);

        // OrderBy is stable, so unplaced currencies keep the game's order among themselves.
        return currencies.Entries
            .Where(c => includeHidden || !config.HiddenCurrencies.Contains(c.ItemId))
            .OrderBy(c => place.TryGetValue(c.ItemId, out var p) ? p : int.MaxValue)
            .ToList();
    }

    /// <summary>Swaps two currencies' places and remembers the whole order from then on.</summary>
    private void Swap(uint a, uint b)
    {
        var config = Config;
        var order = Ordered(includeHidden: true).Select(c => c.ItemId).ToList();
        // Currencies placed before but not held right now keep a place, after the held ones.
        foreach (var id in config.CurrencyOrder)
            if (!order.Contains(id)) order.Add(id);

        var ia = order.IndexOf(a);
        var ib = order.IndexOf(b);
        if (ia < 0 || ib < 0) return;
        (order[ia], order[ib]) = (order[ib], order[ia]);

        config.CurrencyOrder = order;
        plugin.ConfigService.Save();
    }

    private void Hide(uint itemId)
    {
        if (!Config.HiddenCurrencies.Contains(itemId))
            Config.HiddenCurrencies.Add(itemId);
        plugin.ConfigService.Save();
    }

    /// <param name="hostPos">Top-left of the loot window, in screen space.</param>
    /// <param name="hostSize">Size of the loot window.</param>
    public void Draw(Vector2 hostPos, Vector2 hostSize)
    {
        var config = Config;
        // On its own, the currencies have their own window and the drawer stays shut.
        if (!config.ShowCurrencyPanel || config.CurrencyAlone) return;

        var target = config.CurrencyPanelOpen ? 1f : 0f;
        var step = ImGui.GetIO().DeltaTime / SlideSeconds;
        progress = progress < target ? Math.Min(progress + step, target) : Math.Max(progress - step, target);

        // Ease-out-cubic on the way out, ease-in on the way back, so it settles softly when
        // opening and tucks away decisively when closing.
        var eased = config.CurrencyPanelOpen
            ? 1f - MathF.Pow(1f - progress, 3f)
            : progress * progress * progress;

        var visible = DrawerWidth * eased;
        if (visible < 1f) return;

        var onLeft = config.CurrencyPanelOnLeft;
        var top = hostPos.Y + Theme.Px(6f);
        var height = Math.Max(hostSize.Y - Theme.Px(12f), HeaderHeight + RowHeight);
        var x = onLeft ? hostPos.X - Gap - visible : hostPos.X + hostSize.X + Gap;

        ImGui.SetNextWindowPos(new Vector2(x, top));
        ImGui.SetNextWindowSize(new Vector2(visible, height));
        ImGui.SetNextWindowBgAlpha(config.BackgroundAlpha);

        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove |
                                       ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings |
                                       ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav |
                                       ImGuiWindowFlags.NoScrollWithMouse;

        using var padding = ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.Begin("##LootViewCurrencyDrawer", flags))
        {
            try
            {
                ImGui.SetWindowFontScale(Theme.UiScale);
                Theme.DrawWindowBackdrop();

                // The contents are laid out at full width and pinned to the outer edge, so the
                // drawer looks pulled out from behind the loot window rather than unrolled.
                var winPos = ImGui.GetWindowPos();
                var originX = onLeft ? winPos.X : winPos.X + visible - DrawerWidth;
                DrawContents(new Vector2(originX, winPos.Y), DrawerWidth, height, eased);
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Error drawing the currency drawer");
            }
        }
        ImGui.End();
    }

    /// <summary>The header and the list, filling <paramref name="width"/> by <paramref name="height"/> from <paramref name="origin"/>.</summary>
    /// <param name="eased">How far the drawer is open, for the header glyph to fade in with it.</param>
    public void DrawContents(Vector2 origin, float width, float height, float eased = 1f)
    {
        var dl = ImGui.GetWindowDrawList();
        var list = Ordered(includeHidden: false);
        var now = DateTime.Now;

        // --- Header ---------------------------------------------------
        var headerY = origin.Y + (HeaderHeight - ImGui.GetTextLineHeight()) * 0.5f + Theme.Px(2f);
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            dl.AddText(new Vector2(origin.X + Pad, headerY), Theme.U32(Theme.Gold, eased),
                FontAwesomeIcon.Coins.ToIconString());
        }

        using (new Theme.FontScale(0.85f))
        {
            var labelY = origin.Y + (HeaderHeight - ImGui.GetTextLineHeight()) * 0.5f + Theme.Px(2f);
            dl.AddText(new Vector2(origin.X + Pad + Theme.Px(20f), labelY), Theme.U32(Theme.TextMuted), "CURRENCIES");

            var count = list.Count.ToString();
            var cw = ImGui.CalcTextSize(count).X;
            dl.AddText(new Vector2(origin.X + width - Pad - cw, labelY), Theme.U32(Theme.TextFaint), count);
        }

        dl.AddLine(new Vector2(origin.X + Pad, origin.Y + HeaderHeight + Theme.Px(2f)),
            new Vector2(origin.X + width - Pad, origin.Y + HeaderHeight + Theme.Px(2f)), Theme.U32(Theme.Line, 0.7f));

        // --- List -----------------------------------------------------
        ImGui.SetCursorScreenPos(new Vector2(origin.X + Theme.Px(4f), origin.Y + HeaderHeight + Theme.Px(6f)));
        var listSize = new Vector2(width - Theme.Px(8f), height - HeaderHeight - Theme.Px(10f));
        if (listSize.X < 1f || listSize.Y < 1f) return;

        using var child = ImRaii.Child("##CurrencyList", listSize, false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoBackground);
        if (!child) return;

        // A child window starts at font scale 1; carry the window's scale into it.
        Theme.SetFontScale(1f);

        if (list.Count == 0)
        {
            ImGui.TextColored(Theme.TextFaint, HiddenCount > 0 ? "  All hidden - right-click" : "  Nothing yet");
            if (HiddenCount > 0)
                DrawEmptyMenu();
            return;
        }

        var cdl = ImGui.GetWindowDrawList();
        pendingSwap = null;
        for (var i = 0; i < list.Count; i++)
            DrawRow(cdl, list, i, listSize.X, now);

        if (pendingSwap is { } swap)
            Swap(swap.From, swap.To);
    }

    private void DrawEmptyMenu()
    {
        if (ImGui.IsWindowHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Right))
            ImGui.OpenPopup("##curEmptyCtx");

        using var popup = ImRaii.Popup("##curEmptyCtx");
        if (!popup) return;
        Theme.SetFontScale(1f);
        if (ImGui.MenuItem($"Show hidden currencies ({HiddenCount})"))
            ShowHidden();
    }

    private void DrawRow(ImDrawListPtr dl, List<CurrencyEntry> list, int index, float width, DateTime now)
    {
        var c = list[index];
        var rowMin = ImGui.GetCursorScreenPos();
        var rowMax = rowMin + new Vector2(width, RowHeight);

        ImGui.InvisibleButton($"##cur_{c.ItemId}", new Vector2(width, RowHeight));
        var hovered = ImGui.IsItemHovered();

        // Drag a row up or down to move it: once the mouse leaves it for a neighbour, the two swap.
        var dragging = ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 3f);
        if (dragging)
        {
            var mouseY = ImGui.GetMousePos().Y;
            var next = mouseY < rowMin.Y ? index - 1 : mouseY > rowMax.Y ? index + 1 : index;
            if (next != index && next >= 0 && next < list.Count)
                pendingSwap = (c.ItemId, list[next].ItemId);
        }

        if (dragging)
            dl.AddRectFilled(rowMin, rowMax, Theme.U32(Theme.Gold, 0.12f), Theme.Radius);
        else if (hovered)
            dl.AddRectFilled(rowMin, rowMax, Theme.U32(Theme.SurfaceHover, 0.7f), Theme.Radius);
        if (dragging)
            dl.AddRect(rowMin, rowMax, Theme.U32(Theme.Gold, 0.6f), Theme.Radius, ImDrawFlags.None, 1f);

        var age = (float)(now - c.GainedAt).TotalSeconds;
        var gaining = age < GainSeconds;
        var fade = gaining ? 1f - age / GainSeconds : 0f;
        if (gaining)
        {
            dl.AddRectFilled(rowMin, rowMax, Theme.U32(Theme.Gold, 0.16f * fade), Theme.Radius);
            dl.AddRectFilled(new Vector2(rowMin.X, rowMin.Y + Theme.Px(4f)), new Vector2(rowMin.X + Theme.Px(2.5f), rowMax.Y - Theme.Px(4f)),
                Theme.U32(Theme.Gold, 0.9f * fade), 1.5f);
        }

        var iconPos = new Vector2(rowMin.X + Theme.Px(5f), rowMin.Y + (RowHeight - IconSize) * 0.5f);
        if (c.IsCommendation)
            DrawGlyph(dl, FontAwesomeIcon.Medal, iconPos, IconSize, Theme.Gold);
        else
            DrawGameIcon(dl, c.IconId, iconPos, IconSize);

        using (new Theme.FontScale(0.9f))
        {
            var textY = rowMin.Y + (RowHeight - ImGui.GetTextLineHeight()) * 0.5f;

            // Amount and cap, right aligned.
            var countText = FormatAmount(c.Count);
            var capText = c.Cap > 0 ? $"/{FormatAmount(c.Cap)}" : string.Empty;
            var countW = ImGui.CalcTextSize(countText).X;
            var capW = capText.Length > 0 ? ImGui.CalcTextSize(capText).X : 0f;
            var right = rowMax.X - Theme.Px(5f);

            var fraction = c.Cap > 0 ? (float)c.Count / c.Cap : 0f;
            var amountColor = fraction >= 1f ? Theme.Bad : fraction >= 0.9f ? Theme.Warn : Theme.Text;

            if (capW > 0)
                dl.AddText(new Vector2(right - capW, textY), Theme.U32(Theme.TextFaint), capText);
            dl.AddText(new Vector2(right - capW - countW, textY), Theme.U32(amountColor), countText);

            var nameRight = right - capW - countW - Theme.Px(6f);

            // A fresh gain sits just left of the amount and drifts toward it as it fades.
            if (gaining)
            {
                var gain = $"+{FormatAmount(c.LastGain)}";
                var gw = ImGui.CalcTextSize(gain).X;
                var t = age / GainSeconds;
                var gx = nameRight - gw + Theme.Px(4f) * t;
                dl.AddText(new Vector2(gx, textY), Theme.U32(Theme.GoldBright, t < 0.6f ? 1f : fade / 0.4f), gain);
                nameRight = gx - Theme.Px(6f);
            }

            var nameX = iconPos.X + IconSize + Theme.Px(6f);
            Theme.ClipText(dl, new Vector2(nameX, textY), nameRight - nameX, c.Name, Theme.U32(Theme.TextMuted));

            // Weekly progress along the bottom edge, for the tomestone with a weekly limit.
            if (c.WeeklyCap > 0)
            {
                var weekly = Math.Clamp((float)c.Weekly / c.WeeklyCap, 0f, 1f);
                var barMin = new Vector2(nameX, rowMax.Y - Theme.Px(3f));
                var barBottom = rowMax.Y - Theme.Px(1.5f);
                var barW = rowMax.X - Theme.Px(5f) - nameX;
                dl.AddRectFilled(barMin, new Vector2(barMin.X + barW, barBottom), Theme.U32(Theme.Line, 0.8f), 1f);
                dl.AddRectFilled(barMin, new Vector2(barMin.X + barW * weekly, barBottom),
                    Theme.U32(weekly >= 1f ? Theme.Good : Theme.Crystal, 0.9f), 1f);
            }
        }

        if (hovered && !dragging && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
            ShowTooltip(c, now);

        DrawRowMenu(list, index);
    }

    private void DrawRowMenu(List<CurrencyEntry> list, int index)
    {
        var c = list[index];
        var id = $"##curctx_{c.ItemId}";
        if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
            ImGui.OpenPopup(id);

        using var popup = ImRaii.Popup(id);
        if (!popup) return;

        Theme.SetFontScale(1f);
        ImGui.TextColored(Theme.GoldBright, c.Name);
        ImGui.Separator();

        if (ImGui.MenuItem("Move up", string.Empty, false, index > 0))
            Swap(c.ItemId, list[index - 1].ItemId);
        if (ImGui.MenuItem("Move down", string.Empty, false, index < list.Count - 1))
            Swap(c.ItemId, list[index + 1].ItemId);
        if (ImGui.MenuItem("Hide"))
            Hide(c.ItemId);

        var hiddenCount = HiddenCount;
        if (hiddenCount > 0 || Config.CurrencyOrder.Count > 0)
            ImGui.Separator();
        if (hiddenCount > 0 && ImGui.MenuItem($"Show hidden currencies ({hiddenCount})"))
            ShowHidden();
        if (Config.CurrencyOrder.Count > 0 && ImGui.MenuItem("Reset order"))
            ResetOrder();
    }

    private static void ShowTooltip(CurrencyEntry c, DateTime now)
    {
        var lines = new List<string> { c.Name, string.Empty };

        lines.Add(c.Cap > 0
            ? $"Held: {c.Count:N0} / {c.Cap:N0}" + (c.Count >= c.Cap ? "  (capped)" : $"  ({c.Cap - c.Count:N0} to cap)")
            : $"Held: {c.Count:N0}");

        if (c.WeeklyCap > 0)
            lines.Add($"This week: {c.Weekly:N0} / {c.WeeklyCap:N0}");

        if (c.Remaining >= 0)
            lines.Add($"Can still earn: {c.Remaining:N0}");

        var sinceGain = now - c.GainedAt;
        if (sinceGain.TotalMinutes < 10)
            lines.Add($"Last gain: +{c.LastGain:N0}, {(sinceGain.TotalMinutes < 1 ? $"{sinceGain.Seconds}s" : $"{(int)sinceGain.TotalMinutes}m")} ago");

        lines.Add(string.Empty);
        lines.Add("Drag to reorder · right-click to hide");

        Theme.Tooltip(string.Join("\n", lines));
    }

    /// <summary>Currency amount: in full below 100k, so tomestones and seals stay exact, then 512k / 12.3m.</summary>
    private static string FormatAmount(long amount)
    {
        if (amount >= 1_000_000) return $"{amount / 1_000_000d:0.##}m";
        if (amount >= 100_000) return $"{amount / 1_000d:0.#}k";
        return amount.ToString("N0");
    }

    /// <summary>A FontAwesome glyph centred in an icon-sized square, for entries without a game icon.</summary>
    private static void DrawGlyph(ImDrawListPtr dl, FontAwesomeIcon icon, Vector2 pos, float size, Vector4 color)
    {
        using var font = ImRaii.PushFont(UiBuilder.IconFont);
        var glyph = icon.ToIconString();
        var gs = ImGui.CalcTextSize(glyph);
        dl.AddText(pos + (new Vector2(size, size) - gs) * 0.5f, Theme.U32(color), glyph);
    }

    private static void DrawGameIcon(ImDrawListPtr dl, uint iconId, Vector2 pos, float size)
    {
        if (iconId == 0) return;

        try
        {
            var tex = Plugin.TextureProvider
                .GetFromGameIcon(new Dalamud.Interface.Textures.GameIconLookup(iconId))
                .GetWrapOrDefault();
            if (tex != null)
                dl.AddImage(tex.Handle, pos, pos + new Vector2(size, size));
        }
        catch { /* Ignore icon loading errors */ }
    }
}
