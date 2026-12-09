using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using LootView.Services;
using LootView.UI;

namespace LootView.Windows;

public class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private readonly ConfigurationService configService;

    private int section;

    private const string RepoUrl = "https://github.com/GitHixy/LootView";
    private const int ReportLineLimit = 200;

    // Diagnostics view state. The filtered list is rebuilt only when the log or the filter changes.
    private int logLevelFilter;
    private string logSearch = string.Empty;
    private bool logAutoScroll = true;
    private readonly HashSet<LogEntry> selectedLogLines = [];
    private List<LogEntry> visibleLogLines = [];
    private (int Revision, int Level, string Search) logViewKey = (-1, -1, string.Empty);
    private int scrolledRevision = -1;

    private static readonly (FontAwesomeIcon Icon, string Label, string Blurb)[] Sections =
    [
        (FontAwesomeIcon.SlidersH, "General", "Window behaviour and what the tracker shows"),
        (FontAwesomeIcon.Crosshairs, "Tracking", "Which loot events LootView listens for"),
        (FontAwesomeIcon.PaintBrush, "Appearance", "How the overlay sits on your screen"),
        (FontAwesomeIcon.Magic, "Effects", "Drop flourishes and item tooltips"),
        (FontAwesomeIcon.Database, "History", "Long-term storage and statistics"),
        (FontAwesomeIcon.Bug, "Diagnostics", "Logs, bug reports and feature ideas"),
        (FontAwesomeIcon.InfoCircle, "About", "Version, links and support"),
    ];

    public ConfigWindow(Plugin plugin, ConfigurationService configService)
        : base("LootView Settings###LootViewConfig")
    {
        this.plugin = plugin;
        this.configService = configService;

        Size = new Vector2(660, 480);
        SizeConstraintMin = new Vector2(600, 420);
        SizeConstraintMax = new Vector2(1100, 900);
        WindowFlags = ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse;
    }

    protected override void DrawContents()
    {
        try
        {
            var config = configService.Configuration;
            BgAlpha = Math.Max(config.BackgroundAlpha, 0.85f);

            Theme.WindowHeader(FontAwesomeIcon.Cog, "Settings", Sections[section].Blurb);

            var avail = ImGui.GetContentRegionAvail();
            var railWidth = Theme.Px(158f);

            DrawNavRail(new Vector2(railWidth, avail.Y));

            ImGui.SameLine(0, Theme.Px(12));

            using var pane = Theme.Region("##ConfigPane", new Vector2(0, avail.Y));
            if (!pane) return;

            switch (section)
            {
                case 0: DrawGeneral(); break;
                case 1: DrawTracking(); break;
                case 2: DrawAppearance(); break;
                case 3: DrawEffects(); break;
                case 4: DrawHistory(); break;
                case 5: DrawDiagnostics(); break;
                case 6: DrawAbout(); break;
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Error drawing config window");
            ImGui.TextColored(Theme.Bad, "Error drawing settings.");
        }
    }

    private void DrawNavRail(Vector2 size)
    {
        var dl = ImGui.GetWindowDrawList();
        var origin = ImGui.GetCursorScreenPos();

        dl.AddRectFilled(origin, origin + size, Theme.U32(Theme.Panel, 0.55f), Theme.Radius);
        dl.AddRect(origin, origin + size, Theme.U32(Theme.Line, 0.8f), Theme.Radius, ImDrawFlags.None, 1f);

        using var child = Theme.Region("##ConfigNav", size);
        if (!child) return;

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));

        for (var i = 0; i < Sections.Length; i++)
        {
            var (icon, label, _) = Sections[i];
            var selected = section == i;

            var p = ImGui.GetCursorScreenPos();
            var inset = Theme.Px(4);
            var w = ImGui.GetContentRegionAvail().X - inset * 2;
            var h = Theme.Px(34f);

            ImGui.SetCursorScreenPos(new Vector2(p.X + inset, p.Y));
            if (ImGui.InvisibleButton($"##nav{i}", new Vector2(w, h)))
                section = i;

            var hovered = ImGui.IsItemHovered();
            var min = new Vector2(p.X + inset, p.Y);
            var max = new Vector2(p.X + inset + w, p.Y + h);

            if (selected)
            {
                dl.AddRectFilled(min, max, Theme.U32(Theme.Gold, 0.13f), Theme.Radius);
                dl.AddRectFilled(min, new Vector2(min.X + Theme.Px(2.5f), max.Y), Theme.U32(Theme.Gold, 0.95f), 1.5f);
            }
            else if (hovered)
            {
                dl.AddRectFilled(min, max, Theme.U32(Theme.Crystal, 0.12f), Theme.Radius);
            }

            var tint = selected ? Theme.GoldBright : hovered ? Theme.Text : Theme.TextMuted;

            using (ImRaii.PushFont(UiBuilder.IconFont))
            {
                var glyph = icon.ToIconString();
                var gs = ImGui.CalcTextSize(glyph);
                dl.AddText(new Vector2(min.X + Theme.Px(15) - gs.X * 0.5f, min.Y + (h - gs.Y) * 0.5f), Theme.U32(tint), glyph);
            }

            var ts = ImGui.CalcTextSize(label);
            dl.AddText(new Vector2(min.X + Theme.Px(30), min.Y + (h - ts.Y) * 0.5f), Theme.U32(tint), label);

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        }
    }

    // ------------------------------------------------------------------
    // Sections
    // ------------------------------------------------------------------

    private void DrawGeneral()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("Startup", FontAwesomeIcon.PowerOff);

        var openOnLogin = config.OpenOnLogin;
        if (Theme.ToggleRow("Open on login", ref openOnLogin,
                "Open the loot tracker automatically when you log into the game."))
        {
            config.OpenOnLogin = openOnLogin;
            configService.Save();
        }

        var showOnDutyStart = config.ShowOnDutyStart;
        if (Theme.ToggleRow("Open when a duty starts", ref showOnDutyStart,
                "Open the loot tracker automatically when you enter a duty."))
        {
            config.ShowOnDutyStart = showOnDutyStart;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Contents", FontAwesomeIcon.ListUl);

        var showOnlyMyLoot = config.ShowOnlyOwnLoot;
        if (Theme.ToggleRow("Show only my loot", ref showOnlyMyLoot,
                "Hide everything your party members pick up."))
        {
            config.ShowOnlyOwnLoot = showOnlyMyLoot;
            config.ShowOnlyMyLoot = showOnlyMyLoot;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "Maximum items shown");
        ImGui.SameLine(0, Theme.Px(6));
        Theme.HelpMarker("How many recent drops the list keeps before the oldest fall off.");
        ImGui.SameLine(0, Theme.Px(14));

        var maxItems = config.MaxDisplayedItems;
        if (Theme.SliderInt("##MaxItems", ref maxItems, 10, 200, 210f))
        {
            config.MaxDisplayedItems = maxItems;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var showCurrencies = config.ShowCurrencyPanel;
        if (Theme.ToggleRow("Currency drawer", ref showCurrencies,
                "A drawer that slides out beside the loot window, with every currency you hold, from gil and tomestones "
                + "to scrips and seals, its cap and weekly limit. Open and close it with the coin button in the toolbar. "
                + "It can also stand on its own, away from the loot window."))
        {
            config.ShowCurrencyPanel = showCurrencies;
            configService.Save();
        }

        if (config.ShowCurrencyPanel)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            var currencyAlone = config.CurrencyAlone;
            if (Theme.ToggleRow("Currencies on their own", ref currencyAlone,
                    "Shows the currencies in a small window of their own instead of a drawer on the loot window, so they "
                    + "stay on screen even with the loot window closed. Drag its header to move it and its edges to resize it. "
                    + "Show and hide it with the coin button in the toolbar or /lv currencies."))
            {
                config.CurrencyAlone = currencyAlone;
                // Turning it on should show it straight away, wherever the drawer was.
                if (currencyAlone)
                    config.CurrencyPanelOpen = true;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            if (config.CurrencyAlone)
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Text, "Background opacity");
                ImGui.SameLine(0, Theme.Px(14));
                var opacity = (int)MathF.Round(config.CurrencyAloneOpacity * 100f);
                if (Theme.SliderInt("##CurrencyAloneOpacity", ref opacity, 0, 100, 140f))
                {
                    config.CurrencyAloneOpacity = opacity / 100f;
                    configService.Save();
                }
                ImGui.SameLine(0, Theme.Px(8));
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.TextMuted, "%");

                ImGui.Dummy(new Vector2(0, Theme.Px(2)));
                var currencyLocked = config.CurrencyAloneLocked;
                if (Theme.ToggleRow("Lock the currency panel in place", ref currencyLocked,
                        "Pins the panel where it is, so it can't be dragged or resized by mistake."))
                {
                    config.CurrencyAloneLocked = currencyLocked;
                    configService.Save();
                }

                if (!config.CurrencyPanelOpen)
                {
                    ImGui.Dummy(new Vector2(0, Theme.Px(2)));
                    if (Theme.GhostButton("Show the currency panel", Theme.Px(new Vector2(200, 28))))
                    {
                        config.CurrencyPanelOpen = true;
                        configService.Save();
                    }
                }
            }
            else
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Text, "Slides out on the");
                ImGui.SameLine(0, Theme.Px(14));

                var side = config.CurrencyPanelOnLeft ? 0 : 1;
                if (Theme.SegmentedControl("##CurrencySide", ref side, "Left", "Right"))
                {
                    config.CurrencyPanelOnLeft = side == 0;
                    configService.Save();
                }
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            ImGui.TextColored(Theme.TextFaint, "Drag a currency up or down to reorder it; right-click it to hide it.");

            var hiddenCount = config.HiddenCurrencies.Count;
            var hasOrder = config.CurrencyOrder.Count > 0;
            if (hiddenCount > 0 || hasOrder)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(2)));
                if (hiddenCount > 0 && Theme.GhostButton($"Show hidden currencies ({hiddenCount})", Theme.Px(new Vector2(230, 28))))
                    plugin.LootWindow.Currencies.ShowHidden();
                if (hiddenCount > 0 && hasOrder)
                    ImGui.SameLine(0, Theme.Px(10));
                if (hasOrder && Theme.GhostButton("Reset order", Theme.Px(new Vector2(130, 28))))
                    plugin.LootWindow.Currencies.ResetOrder();
            }
            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var jarView = config.LootJarView;
        if (Theme.ToggleRow("Loot jar", ref jarView,
                "Instead of the list, your drops fall into a glass jar. Repeat drops merge into the item already there, "
                + "and currencies and crystals settle as labelled sand. Switch with the jar button in the toolbar."))
        {
            config.LootJarView = jarView;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        if (Theme.GhostButton("Preview loot jar", Theme.Px(new Vector2(170, 28))))
            plugin.LootWindow.PreviewJar();
        ImGui.SameLine(0, Theme.Px(10));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextFaint, "Pours sample drops into the jar. Nothing is added to your loot.");

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var jarAlone = config.JarAlone;
        if (Theme.ToggleRow("Jar on its own", ref jarAlone,
                "Keeps the jar on screen by itself, just the glass, without the loot window around it. Drag the space around it "
                + "to move it and its edges to resize it. It holds what the loot window lists, so clearing the list empties it. "
                + "It fades back while nothing is happening and comes forward when something drops in. "
                + "While the loot window shows the jar, it steps aside."))
        {
            config.JarAlone = jarAlone;
            configService.Save();
        }

        if (config.JarAlone)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "When idle, fade to");
            ImGui.SameLine(0, Theme.Px(14));
            var opacity = (int)MathF.Round(config.JarAloneIdleOpacity * 100f);
            if (Theme.SliderInt("##JarAloneOpacity", ref opacity, 0, 100, 140f))
            {
                config.JarAloneIdleOpacity = opacity / 100f;
                configService.Save();
            }
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "% visible");

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            var jarLocked = config.JarAloneLocked;
            if (Theme.ToggleRow("Lock the jar in place", ref jarLocked,
                    "Pins the jar where it is, so grabbing a token never drags or resizes it by mistake."))
            {
                config.JarAloneLocked = jarLocked;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            if (Theme.GhostButton("Preview jar on its own", Theme.Px(new Vector2(190, 28))))
                plugin.LootJarOverlay.Preview();
            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        var showTicker = config.ShowTicker;
        if (Theme.ToggleRow("Ticker", ref showTicker,
                "New drops slide in on a slim strip, stay a few seconds and fade out. Drag it anywhere: low on the screen "
                + "new drops come in at the bottom, high up at the top, and it hugs the nearer side. Repeat drops add up on one row. "
                + "Minimise into it with the arrows button in the loot window's toolbar. While these settings are open you can see it to place it."))
        {
            config.ShowTicker = showTicker;
            configService.Save();
        }

        if (config.ShowTicker)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            var withWindow = config.TickerWithWindowOpen;
            if (Theme.ToggleRow("Also while the loot window is open", ref withWindow,
                    "By default the ticker stands in for the loot window and hides when you open it. "
                    + "Turn this on to keep it running beside the window too."))
            {
                config.TickerWithWindowOpen = withWindow;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "Each drop stays");
            ImGui.SameLine(0, Theme.Px(14));
            var seconds = config.TickerSeconds;
            if (Theme.SliderInt("##TickerSeconds", ref seconds, 3, 30, 140f))
            {
                config.TickerSeconds = seconds;
                configService.Save();
            }
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "seconds");

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "At most");
            ImGui.SameLine(0, Theme.Px(14));
            var tickerRows = config.TickerRows;
            if (Theme.SliderInt("##TickerRows", ref tickerRows, 1, 10, 140f))
            {
                config.TickerRows = tickerRows;
                configService.Save();
            }
            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "rows");

            ImGui.Dummy(new Vector2(0, Theme.Px(2)));
            if (Theme.GhostButton("Preview ticker", Theme.Px(new Vector2(170, 28))))
                plugin.LootTicker.Preview();
            ImGui.SameLine(0, Theme.Px(8));
            if (Theme.GhostButton("Reset ticker position", Theme.Px(new Vector2(170, 28))))
            {
                config.TickerX = 0.82f;
                config.TickerY = 0.72f;
                configService.Save();
            }
            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Integration", FontAwesomeIcon.PlugCircleBolt);

        var showDtrBar = config.ShowDtrBar;
        if (Theme.ToggleRow("Server info bar button", ref showDtrBar,
                "Adds a LootView entry next to the server name. Click it to toggle the overlay."))
        {
            config.ShowDtrBar = showDtrBar;
            configService.Save();
            plugin.UpdateDtrBarVisibility(showDtrBar);
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Market prices", FontAwesomeIcon.Coins);

        var enablePrices = config.EnableMarketPrices;
        if (Theme.ToggleRow("Estimate what your loot is worth", ref enablePrices,
                "Shows a running market value above the list, priced for your home world. Only sellable items are looked up."))
        {
            config.EnableMarketPrices = enablePrices;
            configService.Save();
        }

        if (config.EnableMarketPrices)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            var world = plugin.MarketPriceService.WorldName;
            Theme.Callout(FontAwesomeIcon.CloudDownloadAlt, "Powered by Universalis",
                (world is null
                    ? "Prices come from universalis.app, for the world your character is from. "
                    : $"Prices come from universalis.app, for {world}. ") +
                "They are crowd-sourced, cached for 30 minutes, and exclude the 5% market board tax.",
                Theme.Crystal);

            ImGui.Dummy(new Vector2(0, Theme.Px(8)));
            if (Theme.GhostButton("Refresh prices", Theme.Px(new Vector2(150, 30))))
            {
                plugin.MarketPriceService.ClearCache();
            }
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Terminal, "Chat commands",
            "/lv toggles the overlay  ·  /lv config opens this window", Theme.Crystal);
    }

    private void DrawTracking()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("Sources", FontAwesomeIcon.Crosshairs);

        var trackPartyLoot = config.TrackAllPartyLoot;
        if (Theme.ToggleRow("Track party loot", ref trackPartyLoot,
                "Record items your party members obtain, not just your own."))
        {
            config.TrackAllPartyLoot = trackPartyLoot;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Need / Greed", FontAwesomeIcon.Dice);

        var enableRollTracking = config.EnableRollTracking;
        if (Theme.ToggleRow("Show the roll window", ref enableRollTracking,
                "Displays a live panel with every Need/Greed roll and the winner. Turn this off if you don't want the popup during loot rolls."))
        {
            config.EnableRollTracking = enableRollTracking;
            configService.Save();

            if (!enableRollTracking)
            {
                plugin.LootTracker.ClearAllRolls();
            }
        }

        if (config.EnableRollTracking)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "Keep results for");
            ImGui.SameLine(0, Theme.Px(6));
            Theme.HelpMarker("How many seconds an awarded item stays in the roll window before it disappears.");
            ImGui.SameLine(0, Theme.Px(14));

            var resultSeconds = config.RollResultSeconds;
            if (Theme.SliderInt("##RollResultSeconds", ref resultSeconds, 5, 120, 210f))
            {
                config.RollResultSeconds = resultSeconds;
                configService.Save();
            }

            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "seconds");

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            if (Theme.GhostButton("Preview roll window", Theme.Px(new Vector2(170, 28))))
                plugin.RollWindow.ShowPreview();
            ImGui.SameLine(0, Theme.Px(10));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, "Sample items to check the layout. Nothing is sent to the game.");

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var showRollButtons = config.ShowRollButtons;
            if (Theme.ToggleRow("Need / Greed / Pass buttons", ref showRollButtons,
                    "Roll straight from the roll window. Only the choices the game allows you on each item are offered, and each click sends one roll, exactly like the game's own window."))
            {
                config.ShowRollButtons = showRollButtons;
                configService.Save();
            }

            if (config.ShowRollButtons && !plugin.LootTracker.CanRollFromWindow)
            {
                ImGui.TextColored(Theme.Warn, "Unavailable in this game version - LootView needs an update.");
            }

            if (config.ShowRollButtons)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(4)));
                var hideNative = config.HideNativeRollWindow;
                if (Theme.ToggleRow("Hide the game's Need/Greed window", ref hideNative,
                        "Keeps the game's own loot window out of the way, so all your rolls happen in LootView. "
                        + "The window still exists: the button in the roll panel's header brings it back whenever you need it."))
                {
                    config.HideNativeRollWindow = hideNative;
                    configService.Save();
                    plugin.NativeLootWindow.Refresh();
                }
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var animateReveal = config.AnimateRollReveal;
            if (Theme.ToggleRow("Dice reveal", ref animateReveal,
                    "When an item is resolved, everyone's roll counts up from zero together and stops at its number. "
                    + "The lowest settle first, and the last one still climbing takes the crown."))
            {
                config.AnimateRollReveal = animateReveal;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            var chimeOnLost = config.ChimeOnLostRoll;
            if (Theme.ToggleRow("Chime when someone else gets an item", ref chimeOnLost,
                    "The game plays a fanfare when you win an item and nothing when you don't. This adds a soft two-note chime "
                    + "for items that go to someone else or to nobody. It follows the game's master and system volume and mute."))
            {
                config.ChimeOnLostRoll = chimeOnLost;
                configService.Save();
            }

            if (config.ChimeOnLostRoll)
            {
                ImGui.Dummy(new Vector2(0, Theme.Px(4)));
                ImGui.Indent(Theme.Px(10));
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Text, "Volume");
                ImGui.SameLine(0, Theme.Px(14));

                var volume = (int)MathF.Round(config.ChimeVolume * 100f);
                if (Theme.SliderInt("##ChimeVolume", ref volume, 5, 100))
                {
                    config.ChimeVolume = volume / 100f;
                    configService.Save();
                }

                ImGui.SameLine(0, Theme.Px(10));
                if (Theme.GhostButton("Play", Theme.Px(new Vector2(70, 0))))
                    plugin.RollWindow.TestChime();
                ImGui.Unindent(Theme.Px(10));
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(8)));
            DrawRollPriority();

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Ban, "Blacklist",
            "Right-click any item in the loot list to stop tracking it. Manage the full list from Statistics → Blacklist.",
            Theme.Warn);

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        if (Theme.GhostButton("Open blacklist", Theme.Px(new Vector2(160, 30))))
        {
            plugin.StatisticsWindow.IsOpen = true;
        }
    }

    /// <summary>
    /// The kinds of item the roll window lists first. Rows are dragged up or down like the currencies,
    /// with buttons for the same moves; categories are added from a menu and removed with the cross.
    /// </summary>
    private void DrawRollPriority()
    {
        var config = configService.Configuration;
        var order = config.RollPriorityOrder;

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "Priority items");
        ImGui.SameLine(0, Theme.Px(6));
        Theme.HelpMarker("Kinds of item listed first in the roll window, in this order. Items you still have to choose on "
            + "always stay above results and items waiting on others; the priority sorts within each of those groups.");

        if (order.Count == 0)
            ImGui.TextColored(Theme.TextFaint, "No priority set: items are listed by when their roll closes.");
        else
            ImGui.TextColored(Theme.TextFaint, "Drag a category up or down to reorder it.");

        ImGui.Dummy(new Vector2(0, Theme.Px(2)));

        var width = Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(380f));
        var rowHeight = Math.Max(Theme.Px(30f), ImGui.GetTextLineHeight() + Theme.Px(12f));
        var buttonSize = rowHeight - Theme.Px(6f);
        var dl = ImGui.GetWindowDrawList();

        (int From, int To)? move = null;
        var remove = -1;

        for (var i = 0; i < order.Count; i++)
        {
            var category = order[i];
            var rowMin = ImGui.GetCursorScreenPos();
            var rowMax = rowMin + new Vector2(width, rowHeight);
            // The buttons on the right sit outside the drag handle, so a click on them never starts a drag.
            var buttonsWidth = 3 * buttonSize + 2 * Theme.Px(4f) + Theme.Px(6f);
            var handleWidth = width - buttonsWidth;

            ImGui.PushID($"prio_{category}");
            ImGui.InvisibleButton("##row", new Vector2(handleWidth, rowHeight));
            var hovered = ImGui.IsItemHovered();
            var dragging = ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 3f);
            if (dragging)
            {
                var mouseY = ImGui.GetMousePos().Y;
                var next = mouseY < rowMin.Y ? i - 1 : mouseY > rowMax.Y ? i + 1 : i;
                if (next != i && next >= 0 && next < order.Count)
                    move = (i, next);
            }

            var bg = dragging ? Theme.U32(Theme.Gold, 0.12f)
                   : hovered ? Theme.U32(Theme.SurfaceHover, 0.7f)
                   : Theme.U32(Theme.Surface, 0.6f);
            dl.AddRectFilled(rowMin, rowMax, bg, Theme.Radius);
            dl.AddRect(rowMin, rowMax, dragging ? Theme.U32(Theme.Gold, 0.6f) : Theme.U32(Theme.Line), Theme.Radius, ImDrawFlags.None, 1f);

            var textY = rowMin.Y + (rowHeight - ImGui.GetTextLineHeight()) * 0.5f;
            dl.AddText(new Vector2(rowMin.X + Theme.Px(10f), textY), Theme.U32(Theme.GoldBright), $"{i + 1}.");
            Theme.ClipText(dl, new Vector2(rowMin.X + Theme.Px(34f), textY), handleWidth - Theme.Px(40f),
                Services.RollPriority.Label(category), Theme.U32(Theme.Text));

            // IconButton takes its size at 100% and scales it itself.
            var size = buttonSize / Theme.Px(1f);
            var buttonY = rowMin.Y + (rowHeight - buttonSize) * 0.5f;
            ImGui.SetCursorScreenPos(new Vector2(rowMin.X + handleWidth + Theme.Px(6f), buttonY));
            if (Theme.IconButton("##up", FontAwesomeIcon.ArrowUp, "Move up", size: size) && i > 0)
                move = (i, i - 1);
            ImGui.SameLine(0, Theme.Px(4f));
            if (Theme.IconButton("##down", FontAwesomeIcon.ArrowDown, "Move down", size: size) && i < order.Count - 1)
                move = (i, i + 1);
            ImGui.SameLine(0, Theme.Px(4f));
            if (Theme.IconButton("##remove", FontAwesomeIcon.Times, "Remove", Theme.Bad, size: size))
                remove = i;

            ImGui.SetCursorScreenPos(new Vector2(rowMin.X, rowMax.Y + Theme.Px(4f)));
            ImGui.PopID();
        }

        if (move is { } m)
        {
            (order[m.From], order[m.To]) = (order[m.To], order[m.From]);
            configService.Save();
        }
        else if (remove >= 0)
        {
            order.RemoveAt(remove);
            configService.Save();
        }

        var missing = Services.RollPriority.All.Where(c => !order.Contains(c)).ToList();
        if (missing.Count > 0)
        {
            if (Theme.GhostButton("Add category", Theme.Px(new Vector2(150, 28))))
                ImGui.OpenPopup("##AddRollPriority");

            if (ImGui.BeginPopup("##AddRollPriority"))
            {
                foreach (var category in missing)
                {
                    if (ImGui.MenuItem(Services.RollPriority.Label(category)))
                    {
                        order.Add(category);
                        configService.Save();
                    }
                }
                ImGui.EndPopup();
            }
        }

        if (order.Count > 0)
        {
            if (missing.Count > 0)
                ImGui.SameLine(0, Theme.Px(10));
            if (Theme.GhostButton("Clear", Theme.Px(new Vector2(100, 28))))
            {
                order.Clear();
                configService.Save();
            }
        }
    }

    private void DrawAppearance()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("Window", FontAwesomeIcon.WindowMaximize);

        var lockPos = config.LockWindowPosition;
        if (Theme.ToggleRow("Lock position and size", ref lockPos,
                "Pins the overlay in place so it can't be dragged or resized by accident."))
        {
            config.LockWindowPosition = lockPos;
            config.LockWindowSize = lockPos;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "Loot window scale");
        ImGui.SameLine(0, Theme.Px(6));
        Theme.HelpMarker("Shrinks or enlarges everything in the loot window and the currency drawer: text, rows, icons and buttons. "
                         + "The window resizes along with it.");
        ImGui.SameLine(0, Theme.Px(14));

        var scalePercent = (int)MathF.Round(config.LootWindowScale * 100f);
        if (Theme.SliderInt("##LootWindowScale", ref scalePercent,
                (int)(LootWindow.MinScale * 100), (int)(LootWindow.MaxScale * 100), 210f))
        {
            config.LootWindowScale = scalePercent / 100f;
            configService.Save();
        }

        ImGui.SameLine(0, Theme.Px(8));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, "%");

        if (Math.Abs(config.LootWindowScale - 1f) > 0.001f)
        {
            ImGui.SameLine(0, Theme.Px(10));
            if (Theme.GhostButton("Reset", Theme.Px(new Vector2(60, 0))))
            {
                config.LootWindowScale = 1f;
                configService.Save();
            }
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Transparency", FontAwesomeIcon.Adjust);

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.Text, "Background opacity");
        ImGui.SameLine(0, Theme.Px(14));

        var bgAlpha = config.BackgroundAlpha;
        if (Theme.Slider("##BgAlpha", ref bgAlpha, 0.0f, 1.0f, "%.2f", 210f))
        {
            config.BackgroundAlpha = bgAlpha;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.TextColored(Theme.TextFaint, "Preview");
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        DrawOpacityPreview(bgAlpha);

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Palette, "Rarity colours",
            "Item names use the game's own rarity ramp: white, green, blue, purple and pink.",
            Theme.Crystal);

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        DrawRarityLegend();
    }

    private static void DrawOpacityPreview(float alpha)
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        var w = Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(300f));
        var h = Theme.Px(46f);
        var max = new Vector2(p.X + w, p.Y + h);

        // Checkerboard so the alpha is actually legible.
        var cell = Theme.Px(8f);
        for (var y = 0f; y < h; y += cell)
        {
            for (var x = 0f; x < w; x += cell)
            {
                var odd = ((int)(x / cell) + (int)(y / cell)) % 2 == 1;
                dl.AddRectFilled(
                    new Vector2(p.X + x, p.Y + y),
                    new Vector2(Math.Min(p.X + x + cell, max.X), Math.Min(p.Y + y + cell, max.Y)),
                    Theme.U32(odd ? Theme.Line : Theme.Panel, 0.9f));
            }
        }

        dl.AddRectFilled(p, max, Theme.U32(Theme.Ink, alpha), Theme.Radius);
        dl.AddRect(p, max, Theme.U32(Theme.Line), Theme.Radius, ImDrawFlags.None, 1f);
        dl.AddText(new Vector2(p.X + Theme.Px(12), p.Y + h * 0.5f - ImGui.GetTextLineHeight() * 0.5f),
            Theme.U32(Theme.Text), "Sample loot row");

        ImGui.Dummy(new Vector2(w, h));
    }

    private static void DrawRarityLegend()
    {
        uint[] rarities = [1, 2, 3, 4, 7];
        foreach (var r in rarities)
        {
            Theme.RarityGem(r, 10f);
            ImGui.SameLine(0, Theme.Px(5));
            ImGui.TextColored(Theme.RarityColor(r), Theme.RarityName(r));
            ImGui.SameLine(0, Theme.Px(14));
        }
        ImGui.NewLine();
    }

    private void DrawEffects()
    {
        var config = configService.Configuration;

        Theme.SectionHeader("Tooltips", FontAwesomeIcon.CommentDots);

        var showTooltips = config.ShowTooltips;
        if (Theme.ToggleRow("Show item tooltips", ref showTooltips,
                "Hover an item to see its item level, jobs, stats, bonuses, materia slots, description and market price."))
        {
            config.ShowTooltips = showTooltips;
            configService.Save();
        }

        var showUnlockStatus = config.ShowUnlockStatus;
        if (Theme.ToggleRow("Mark collectibles you already have", ref showUnlockStatus,
                "Minions, mounts, orchestrion rolls, Triple Triad cards, emotes, hairstyles, portrait frames and other "
                + "collectibles get a seal on their icon: a check if you've already unlocked them, a gold star if you haven't."))
        {
            config.ShowUnlockStatus = showUnlockStatus;
            configService.Save();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Drop flourish", FontAwesomeIcon.Magic);

        var enableParticles = config.EnableParticleEffects;
        if (Theme.ToggleRow("Particle effects", ref enableParticles,
                "Bursts of light when an item drops, coloured by its rarity."))
        {
            config.EnableParticleEffects = enableParticles;
            configService.Save();
        }

        if (config.EnableParticleEffects)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "Intensity");
            ImGui.SameLine(0, Theme.Px(6));
            Theme.HelpMarker("Scales how many particles each drop spawns. 0 is minimal, 2 is maximum.");
            ImGui.SameLine(0, Theme.Px(14));

            var particleIntensity = config.ParticleIntensity;
            if (Theme.Slider("##ParticleIntensity", ref particleIntensity, 0.0f, 2.0f, "%.1f", 210f))
            {
                config.ParticleIntensity = particleIntensity;
                configService.Save();
            }

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            Theme.Meter(config.ParticleIntensity / 2f, Theme.Px(210f), 6f,
                config.ParticleIntensity > 1.4f ? Theme.Warn : Theme.Gold);

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        Theme.SectionHeader("Commendations", FontAwesomeIcon.Medal);

        var showCommendationBanner = config.ShowCommendationBanner;
        if (Theme.ToggleRow("Commendation banner", ref showCommendationBanner,
                "A large banner at the top of the screen whenever another player commends you, with your new total."))
        {
            config.ShowCommendationBanner = showCommendationBanner;
            configService.Save();
        }

        if (config.ShowCommendationBanner)
        {
            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            ImGui.Indent(Theme.Px(10));

            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.Text, "Banner size");
            ImGui.SameLine(0, Theme.Px(14));

            var bannerPercent = (int)MathF.Round(config.CommendationBannerScale * 100f);
            if (Theme.SliderInt("##CommendationBannerScale", ref bannerPercent,
                    (int)(CommendationBanner.MinScale * 100), (int)(CommendationBanner.MaxScale * 100), 210f))
            {
                config.CommendationBannerScale = bannerPercent / 100f;
                configService.Save();
            }

            ImGui.SameLine(0, Theme.Px(8));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextMuted, "%");

            ImGui.Dummy(new Vector2(0, Theme.Px(4)));
            if (Theme.GhostButton("Preview", Theme.Px(new Vector2(110, 28))))
                plugin.CommendationBanner.Preview();
            ImGui.SameLine(0, Theme.Px(10));
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(Theme.TextFaint, "Click again while it's up to see the counter");

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.Feather, "Performance",
            "Effects are drawn entirely in the overlay and never touch the game's renderer. Lower the intensity if your frame time is tight.",
            Theme.Crystal);
    }

    private void DrawHistory()
    {
        var config = configService.Configuration;
        var history = plugin.HistoryService.GetHistory();

        Theme.SectionHeader("Storage", FontAwesomeIcon.Database);

        var enableHistory = config.EnableHistoryTracking;
        if (Theme.ToggleRow("Keep a permanent history", ref enableHistory,
                "Saves every tracked item to disk so statistics survive restarts."))
        {
            config.EnableHistoryTracking = enableHistory;
            configService.Save();
        }

        if (config.EnableHistoryTracking)
        {
            ImGui.Indent(Theme.Px(10));

            var autoSave = config.EnableHistoryAutoSave;
            if (Theme.ToggleRow("Auto-save every 5 minutes", ref autoSave,
                    "Writes history to disk periodically instead of only on logout."))
            {
                config.EnableHistoryAutoSave = autoSave;
                configService.Save();
            }

            var saveOnClear = config.SaveToHistoryOnClear;
            if (Theme.ToggleRow("Save to history when clearing", ref saveOnClear,
                    "Pushes the current list into history before the Clear button wipes it."))
            {
                config.SaveToHistoryOnClear = saveOnClear;
                configService.Save();
            }

            ImGui.Unindent(Theme.Px(10));
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.SectionHeader("Collection", FontAwesomeIcon.ChartPie);

        var cardWidth = Math.Min((ImGui.GetContentRegionAvail().X - Theme.Px(10)) / 2f, Theme.Px(220f));
        Theme.StatCard(FontAwesomeIcon.Gem, "Items tracked", history.TotalItemsObtained.ToString("N0"), Theme.Gold, cardWidth);
        ImGui.SameLine(0, Theme.Px(10));
        Theme.StatCard(FontAwesomeIcon.CalendarAlt, "Days recorded", history.DailyStatistics.Count.ToString("N0"), Theme.Crystal, cardWidth);

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));
        if (Theme.PrimaryButton("Open statistics & history", Theme.Px(new Vector2(220, 32))))
        {
            plugin.StatisticsWindow.IsOpen = true;
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(10)));
        Theme.Callout(FontAwesomeIcon.ShieldAlt, "Your data stays local",
            "History lives in your Dalamud config folder and is never uploaded. Export it from Statistics → Export.",
            Theme.Good);
    }

    /// <summary>How loot is being read, and on English clients a way back to the old chat reader.</summary>
    private void DrawDetection()
    {
        var config = configService.Configuration;
        var isEnglish = Plugin.ClientState.ClientLanguage == Dalamud.Game.ClientLanguage.English;

        Theme.SectionHeader("Detection", FontAwesomeIcon.Language);

        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(520f)));
        ImGui.TextColored(Theme.TextMuted, plugin.LootTracker.UsesLogMessages
            ? $"Game language: {Plugin.ClientState.ClientLanguage}. Loot is read from the game's log messages, which work the same in every language."
            : $"Game language: {Plugin.ClientState.ClientLanguage}. Loot is read with the old English chat reader.");
        ImGui.PopTextWrapPos();

        if (!isEnglish)
            return;

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var legacy = config.UseLegacyChatReader;
        if (Theme.ToggleRow("Use the old English chat reader", ref legacy,
                "Only if drops or rolls go missing: reads loot from the English chat text, the way LootView did "
                + "before 1.6.0. Please report what went missing so it can be fixed."))
        {
            config.UseLegacyChatReader = legacy;
            configService.Save();
        }
    }

    private void DrawDiagnostics()
    {
        Theme.SectionHeader("Feedback", FontAwesomeIcon.CommentDots);

        Theme.Callout(FontAwesomeIcon.Bug, "Something not working?",
            "1. Make the problem happen again, then come back to this page.\n" +
            "2. Press Copy report. It copies your LootView version, a few settings and the log below. " +
            "Click individual lines first if you only want to share those.\n" +
            "3. Press Report a bug, tell me what you did, what you expected and what happened instead, " +
            "then paste the report into the issue.",
            Theme.Warn);

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        Theme.Callout(FontAwesomeIcon.Lightbulb, "Have an idea?",
            "Issues are also the place for feature requests. Press Suggest a feature and describe what you'd " +
            "like LootView to do and how it would help you. No log needed.\n" +
            "For quick questions, or to talk ideas through first, join the LootView Discord.",
            Theme.Crystal);

        ImGui.Dummy(new Vector2(0, Theme.Px(8)));
        if (Theme.PrimaryButton("Report a bug", Theme.Px(new Vector2(140, 32))))
            OpenUrl(NewIssueUrl("bug", "[Bug] ",
                "**What happened?**\n\n\n**What did you expect?**\n\n\n**Steps to reproduce**\n1. \n\n" +
                "**Diagnostics report**\n<!-- Settings → Diagnostics → Copy report, then paste here -->\n"));

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("Suggest a feature", Theme.Px(new Vector2(150, 32)), Theme.Crystal))
            OpenUrl(NewIssueUrl("enhancement", "[Feature] ",
                "**What would you like LootView to do?**\n\n\n**How would it help you?**\n\n"));

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("Open issues", Theme.Px(new Vector2(120, 32))))
            OpenUrl($"{RepoUrl}/issues");

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("Discord", Theme.Px(new Vector2(100, 32)), Theme.DiscordBlurple))
            OpenUrl(Plugin.DiscordUrl);

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));
        DrawDetection();

        ImGui.Dummy(new Vector2(0, Theme.Px(12)));
        Theme.SectionHeader("Log", FontAwesomeIcon.Terminal);

        RefreshLogView();

        if (Theme.SegmentedControl("##LogLevel", ref logLevelFilter, "All", "Info", "Warnings", "Errors"))
            RefreshLogView();

        ImGui.SameLine(0, Theme.Px(10));
        ImGui.SetNextItemWidth(Math.Max(ImGui.GetContentRegionAvail().X, Theme.Px(120f)));
        if (ImGui.InputTextWithHint("##LogSearch", "Filter log lines", ref logSearch, 100))
            RefreshLogView();

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var copyLabel = selectedLogLines.Count > 0 ? $"Copy report ({selectedLogLines.Count})" : "Copy report";
        if (Theme.PrimaryButton(copyLabel, Theme.Px(new Vector2(150, 30))))
        {
            ImGui.SetClipboardText(BuildReport());
        }
        if (ImGui.IsItemHovered())
            Theme.Tooltip(selectedLogLines.Count > 0
                ? "Copies your setup and the selected lines, ready to paste into an issue."
                : $"Copies your setup and the last {ReportLineLimit} lines shown, ready to paste into an issue.");

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.GhostButton("Copy lines only", Theme.Px(new Vector2(130, 30))))
        {
            ImGui.SetClipboardText(string.Join("\n", ReportLines().Select(e => e.Format())));
        }

        if (selectedLogLines.Count > 0)
        {
            ImGui.SameLine(0, Theme.Px(8));
            if (Theme.GhostButton("Deselect", Theme.Px(new Vector2(90, 30))))
                selectedLogLines.Clear();
        }

        ImGui.SameLine(0, Theme.Px(8));
        if (Theme.DangerButton("Clear", Theme.Px(new Vector2(70, 30))))
        {
            Plugin.Log.Clear();
            selectedLogLines.Clear();
            RefreshLogView();
        }

        ImGui.SameLine(0, Theme.Px(12));
        ImGui.AlignTextToFramePadding();
        ImGui.Checkbox("Auto-scroll", ref logAutoScroll);

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        DrawLogLines();

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        Theme.Callout(FontAwesomeIcon.UserSecret, "Check before you share",
            "The log can contain character names from your party. Feel free to remove anything you'd rather keep private " +
            "before posting. It only lives in memory and is cleared when the game closes.",
            Theme.TextMuted);
    }

    private void DrawLogLines()
    {
        var height = Math.Max(ImGui.GetContentRegionAvail().Y - Theme.Px(70f), Theme.Px(240f));
        using var card = Theme.Card("##LogCard", new Vector2(0, height));
        if (!card) return;

        using var rows = Theme.Region("##LogRows", Vector2.Zero, ImGuiWindowFlags.HorizontalScrollbar);
        if (!rows) return;

        if (visibleLogLines.Count == 0)
        {
            ImGui.TextColored(Theme.TextFaint, logViewKey.Level == 0 && logSearch.Length == 0
                ? "Nothing logged yet."
                : "No lines match the current filter.");
            return;
        }

        for (var i = 0; i < visibleLogLines.Count; i++)
        {
            var entry = visibleLogLines[i];
            var selected = selectedLogLines.Contains(entry);

            using (ImRaii.PushColor(ImGuiCol.Text, LevelColor(entry.Level)))
            {
                if (ImGui.Selectable($"{entry.Format()}##log{i}", selected))
                {
                    if (!selectedLogLines.Remove(entry))
                        selectedLogLines.Add(entry);
                }
            }

            using var popup = ImRaii.ContextPopupItem($"##logctx{i}");
            if (popup.Success && ImGui.Selectable("Copy this line"))
                ImGui.SetClipboardText(entry.Format());
        }

        if (logAutoScroll && scrolledRevision != Plugin.Log.Revision)
        {
            ImGui.SetScrollHereY(1f);
            scrolledRevision = Plugin.Log.Revision;
        }
    }

    private void RefreshLogView()
    {
        var key = (Plugin.Log.Revision, logLevelFilter, logSearch);
        if (key == logViewKey) return;
        logViewKey = key;

        var minLevel = (LogLevel)logLevelFilter;
        visibleLogLines = Plugin.Log.Snapshot()
            .Where(e => e.Level >= minLevel)
            .Where(e => logSearch.Length == 0
                        || e.Message.Contains(logSearch, StringComparison.OrdinalIgnoreCase)
                        || (e.Exception?.Contains(logSearch, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToList();

        // Lines that scrolled out of the buffer can't be copied any more.
        var all = Plugin.Log.Snapshot().ToHashSet();
        selectedLogLines.RemoveWhere(e => !all.Contains(e));
    }

    private IEnumerable<LogEntry> ReportLines()
    {
        return selectedLogLines.Count > 0
            ? selectedLogLines.OrderBy(e => e.Time)
            : visibleLogLines.Skip(Math.Max(0, visibleLogLines.Count - ReportLineLimit));
    }

    private string BuildReport()
    {
        var config = configService.Configuration;
        var sb = new StringBuilder();

        sb.AppendLine("### LootView diagnostics");
        sb.AppendLine($"- LootView: {Changelog.CurrentVersion}");
        sb.AppendLine($"- Dalamud: {typeof(Dalamud.Plugin.IDalamudPluginInterface).Assembly.GetName().Version}");
        sb.AppendLine($"- Game language: {Plugin.ClientState.ClientLanguage} (detection: {(plugin.LootTracker.UsesLogMessages ? "log messages" : "English chat")})");
        sb.AppendLine($"- Settings: party loot {OnOff(config.TrackAllPartyLoot)}, only my loot {OnOff(config.ShowOnlyOwnLoot)}, " +
                      $"roll window {OnOff(config.EnableRollTracking)}, history {OnOff(config.EnableHistoryTracking)}, " +
                      $"market prices {OnOff(config.EnableMarketPrices)}");
        sb.AppendLine($"- Generated: {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        sb.AppendLine("```text");
        foreach (var entry in ReportLines())
            sb.AppendLine(entry.Format());
        sb.AppendLine("```");

        return sb.ToString();

        static string OnOff(bool value) => value ? "on" : "off";
    }

    private static Vector4 LevelColor(LogLevel level) => level switch
    {
        LogLevel.Error => Theme.Bad,
        LogLevel.Warning => Theme.Warn,
        LogLevel.Info => Theme.Text,
        _ => Theme.TextMuted,
    };

    private static string NewIssueUrl(string label, string title, string body)
        => $"{RepoUrl}/issues/new?labels={label}&title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";

    private void DrawAbout()
    {
        Theme.SectionHeader("LootView", FontAwesomeIcon.Gem);

        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, $"Version {Changelog.CurrentVersion}  ·  by GitHixy");
        ImGui.SameLine(0, Theme.Px(12));
        if (Theme.GhostButton("What's new", Theme.Px(new Vector2(120, 0)), Theme.Gold))
        {
            plugin.ChangelogWindow.ShowAll();
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Math.Min(ImGui.GetContentRegionAvail().X, Theme.Px(420f)));
        ImGui.TextColored(Theme.Text,
            "A live loot tracker for Final Fantasy XIV: every drop you and your party earn, " +
            "with duty statistics, roll results and searchable history.");
        ImGui.PopTextWrapPos();

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("Support", FontAwesomeIcon.Heart);

        using (ImRaii.PushColor(ImGuiCol.Button, new Vector4(1.0f, 0.26f, 0.30f, 0.85f))
                   .Push(ImGuiCol.ButtonHovered, new Vector4(1.0f, 0.36f, 0.40f, 1.0f))
                   .Push(ImGuiCol.ButtonActive, new Vector4(0.85f, 0.20f, 0.24f, 1.0f))
                   .Push(ImGuiCol.Text, Theme.Text))
        {
            if (ImGui.Button("Support me on Patreon", Theme.Px(new Vector2(230, 34))))
                OpenUrl("https://www.patreon.com/GitHixy");
        }

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("Join the Discord", Theme.Px(new Vector2(150, 34)), Theme.DiscordBlurple))
            OpenUrl(Plugin.DiscordUrl);

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("GitHub", Theme.Px(new Vector2(110, 34))))
            OpenUrl(RepoUrl);

        ImGui.SameLine(0, Theme.Px(10));
        if (Theme.GhostButton("Report a problem", Theme.Px(new Vector2(150, 34))))
            section = Array.FindIndex(Sections, s => s.Label == "Diagnostics");

        ImGui.Dummy(new Vector2(0, Theme.Px(14)));
        Theme.SectionHeader("Shortcuts", FontAwesomeIcon.Keyboard);

        ShortcutRow("/lv", "Toggle the loot overlay");
        ShortcutRow("/lv config", "Open these settings");
        ShortcutRow("Right-click a row", "Blacklist or copy an item");
    }

    private static void ShortcutRow(string command, string description)
    {
        var dl = ImGui.GetWindowDrawList();
        var p = ImGui.GetCursorScreenPos();
        var ts = ImGui.CalcTextSize(command);
        var pad = Theme.Px(new Vector2(7, 2.5f));
        var keyMax = p + ts + pad * 2;

        dl.AddRectFilled(p, keyMax, Theme.U32(Theme.Panel, 0.95f), 4f);
        dl.AddRect(p, keyMax, Theme.U32(Theme.Line), 4f, ImDrawFlags.None, 1f);
        dl.AddText(p + pad, Theme.U32(Theme.GoldBright), command);

        ImGui.Dummy(new Vector2(Math.Max(keyMax.X - p.X, Theme.Px(130f)), keyMax.Y - p.Y));
        ImGui.SameLine(0, Theme.Px(12));
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Theme.TextMuted, description);
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
    }

    private static void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "Failed to open {Url}", url);
        }
    }
}
