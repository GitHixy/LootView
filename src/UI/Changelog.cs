using System;
using System.Collections.Generic;
using System.Linq;

namespace LootView.UI;

/// <summary>What a single release note is about, which drives its colour and tag.</summary>
public enum NoteKind
{
    Added,
    Changed,
    Improved,
    Fixed,
    Removed,
}

/// <summary>One line in a release's notes.</summary>
public readonly record struct Note(NoteKind Kind, string Text);

/// <summary>One published version and everything that went into it.</summary>
public readonly record struct Release(string Version, string Headline, Note[] Notes);

/// <summary>
/// The release notes shown after an update. Newest first - add a new entry at the top
/// whenever the assembly version in LootView.csproj changes.
/// </summary>
public static class Changelog
{
    public static readonly Release[] Releases =
    [
        new("1.6.8", "Unique items you already have",
        [
            new(NoteKind.Fixed, "When the game offers you a Unique item you already have in your inventory, armoury chest "
                                + "or equipped gear, the roll window now says so with a Unique badge and a warning, and "
                                + "greys out Need and Greed, which the game would reject. Pass still works."),
        ]),

        new("1.6.7", "Priority items in the roll window",
        [
            new(NoteKind.Added, "Choose which kinds of item come first in the roll window: mounts, orchestrion rolls, minions, "
                                + "Triple Triad cards, barding, emotes and hairstyles, fashion accessories, framer's kits or gear. "
                                + "Add them in Settings → Tracking → Priority items and drag them into your order. Items you "
                                + "still have to choose on always stay above the results; the priority sorts within each group."),
            new(NoteKind.Improved, "The roll window preview now includes a mount, so you can see your priority list at work "
                                   + "without entering a duty."),
        ]),

        new("1.6.6", "Currencies on their own",
        [
            new(NoteKind.Added, "The currencies can now have a window of their own: turn on Currencies on their own in "
                                + "Settings → General. It's a small currency HUD that stays on screen even with the loot "
                                + "window closed: move it, resize it from its edges, lock it in place and choose how "
                                + "see-through its background is. Show or hide it with the coin button or /lv currencies."),
            new(NoteKind.Added, "Put your currencies in your own order: drag one up or down, or right-click it and move it. "
                                + "Right-click a currency to hide it too; hidden ones come back from the same menu or from "
                                + "Settings, and Reset order goes back to the game's order. Works in the drawer as well."),
        ]),

        new("1.6.5", "A jar of its own, and a tidier ticker",
        [
            new(NoteKind.Added, "The loot jar can now live on its own, without the loot window around it: turn on Jar on its "
                                + "own in Settings → General. Just the glass, no frame: put it anywhere, resize it from its "
                                + "edges and lock it in place. It fades back while nothing is happening and comes forward when "
                                + "something drops in, and how far it fades is up to you."),
            new(NoteKind.Fixed, "The loot jar now holds exactly what the loot window lists: clearing the list pours it out, "
                                + "and drops that leave the list, by age, by the list's length or by its filters, leave the "
                                + "jar too. Before, it kept everything since the plugin loaded."),
            new(NoteKind.Added, "Ticker: Ctrl+click a drop to dismiss it, or pick Dismiss from its right-click menu. "
                                + "A broom button next to the ticker's controls clears every drop at once."),
        ]),

        new("1.6.4", "Dice reveal, a ticker and a loot jar",
        [
            new(NoteKind.Added, "Ticker: minimise the loot window and new drops slide in on a slim strip instead, then fade "
                                + "out. Drag it anywhere on screen and it works out which way to grow; repeat drops add up on "
                                + "one row, and hovering pauses it. Turn it on with the arrows button in the toolbar or in "
                                + "Settings → General."),
            new(NoteKind.Improved, "The roll window puts what still needs your choice on top, then results, then items you've "
                                   + "already chosen on. Results fold into a single line once revealed, so a big haul fits, "
                                   + "and nothing moves while your mouse is over the window."),
            new(NoteKind.Added, "Dice reveal: when an item is resolved, everyone's roll counts up from zero together and "
                                + "stops at its number. The lowest settle first, the last one still climbing takes the crown, "
                                + "then the rows slide into rank order. Turn it off in Settings → Tracking."),
            new(NoteKind.Added, "A soft chime when an item goes to someone else. The game sounds a fanfare for your own "
                                + "wins and nothing otherwise, so lost rolls were easy to miss. It follows the game's "
                                + "master and system volume, and has its own volume in Settings → Tracking."),
            new(NoteKind.Added, "Loot jar: a second view for the loot window, where your drops fall into a glass jar. "
                                + "Each item is a token with its icon, a repeat drop merges into the one already there, "
                                + "and currencies and crystals settle as sand, one labelled layer each. Grab a token to toss "
                                + "it around, or move the window to slosh the jar. Switch with the jar button in the toolbar, "
                                + "or try it with Preview loot jar in Settings → General."),
        ]),

        new("1.6.3", "Sharper at any UI scale",
        [
            new(NoteKind.Fixed, "With Dalamud's UI scale above 100%, the roll panel no longer stacks its text on top of "
                                + "itself: the decided and winner tags, the Need/Greed/Pass buttons and the player rows "
                                + "each keep their own space, and long names are shortened instead of running under the tags."),
            new(NoteKind.Fixed, "Settings, statistics, the loot table, the loot window and the currency drawer now grow "
                                + "with Dalamud's UI scale too, so spacing, buttons and columns keep up with the text."),
            new(NoteKind.Added, "A Preview roll window button in Settings → Tracking shows the roll panel with sample items, "
                                + "to check how it looks without a duty. Nothing in the preview is sent to the game."),
            new(NoteKind.Improved, "Routine messages such as item lookups and every single roll are now logged at Debug level, "
                                   + "keeping Dalamud's log quiet. The Diagnostics report still includes them."),
        ]),

        new("1.6.2", "Weekly limits and alliance rolls",
        [
            new(NoteKind.Added, "In duties with a weekly loot limit, the items that count toward it carry a Weekly limit "
                                + "tag in the roll panel. The first one you win, on Need or Greed alike, is your only one "
                                + "until the weekly reset."),
            new(NoteKind.Added, "If you've already rolled on another weekly item, a warning above the buttons tells you "
                                + "which: whichever you win first is the one you keep, and the game decides that order."),
            new(NoteKind.Improved, "In alliance raids the roll panel shows a counter, such as 7/24 decided, instead of a "
                                   + "row for every player. Once an item is resolved only the Need and Greed rolls are "
                                   + "listed, and everyone else is summed up in one line, with the names on hover."),
        ]),

        new("1.6.1", "Currencies, commendations and a scalable window",
        [
            new(NoteKind.Added, "A currency drawer slides out beside the loot window with every currency you hold: gil, "
                                + "tomestones, scrips, seals, MGP, PvP marks, tribal currencies and more, with each cap "
                                + "and the weekly tomestone limit. Gains flash as they come in. Open it with the coin "
                                + "button in the toolbar, and pick the side it opens on in Settings → General."),
            new(NoteKind.Added, "A large banner at the top of the screen when someone commends you. Commendations that "
                                + "arrive together are counted on one banner, and it waits for the loading screen to "
                                + "finish. Resize it, preview it or turn it off in Settings → Effects."),
            new(NoteKind.Added, "Loot window scale: shrink or enlarge everything in the loot window, from 60% to 140%, "
                                + "in Settings → Appearance. The window can now be made much smaller."),
            new(NoteKind.Improved, "The Need, Greed and Pass buttons now sit right under the item name, so rolls coming "
                                   + "in no longer push them away while you aim."),
            new(NoteKind.Fixed, "Locking the window from Settings → Appearance now takes effect straight away."),
        ]),

        new("1.6.0", "Roll from the roll window, try gear on",
        [
            new(NoteKind.Added, "LootView now works with every game language: Japanese, German and French clients see "
                                + "their drops and rolls just like English ones. Loot is read from the game's own log "
                                + "messages rather than English chat text."),
            new(NoteKind.Added, "Need, Greed and Pass buttons on every open item in the roll window, so you no longer "
                                + "need the game's loot window. Only the choices the game allows you are offered: Need "
                                + "is greyed out when your job can't use the item or the duty is Greed only. "
                                + "Turn them off in Settings → Tracking."),
            new(NoteKind.Added, "The game's own Need/Greed window now stays hidden, so every roll happens in LootView. "
                                + "A button in the roll panel's header brings it back whenever you want it, and you can "
                                + "turn this off in Settings → Tracking."),
            new(NoteKind.Added, "Minions, mounts, orchestrion rolls, Triple Triad cards, emotes, hairstyles, portrait "
                                + "frames and other collectibles carry a seal on their icon: a check if you already have "
                                + "them, a gold star if you don't. Handy for knowing what's worth a Need."),
            new(NoteKind.Added, "Hovering an item in the loot, roll or loot table window shows its full details: item "
                                + "level, jobs, damage or defense, bonuses (HQ included), materia slots, traits, "
                                + "description and market price."),
            new(NoteKind.Added, "Right-click an item in any of those windows to try it on in the Fitting Room, open it "
                                + "on Garland Tools or Universalis, or copy its name."),
            new(NoteKind.Added, "LootView now has a Discord server for help, ideas and news. Join from Settings → About, "
                                + "Settings → Diagnostics or the button below."),
        ]),

        new("1.5.1", "Support moves to Patreon",
        [
            new(NoteKind.Changed, "The support buttons in the loot window, Settings and What's New now open LootView's "
                                  + "Patreon page instead of Ko-fi. Everything stays free, as always."),
        ]),

        new("1.5.0", "Roll timers, passes and feedback",
        [
            new(NoteKind.Added, "Every item in the roll window shows how long is left to roll on it, with a bar that "
                                + "turns amber and then red as time runs out."),
            new(NoteKind.Added, "Passes now appear in the results, along with items you aren't allowed to roll on and "
                                + "party members who never chose."),
            new(NoteKind.Added, "While an item is open, the roll window lists who in your party still has to decide."),
            new(NoteKind.Improved, "Every loot session now reaches an end: items everyone passed on, items that timed out "
                                   + "and rolls you left the duty on all close properly."),
            new(NoteKind.Added, "When an item is awarded, its card lights up: a sweep of light, sparks from the "
                                + "winner's crown and rings from the item. Follows your particle effect settings."),
            new(NoteKind.Changed, "Each resolved item now leaves the roll window on its own after 20 seconds, with a "
                                  + "countdown on the card. Change how long in Settings → Tracking."),
            new(NoteKind.Added, "A Diagnostics page in Settings with LootView's live log, filterable by level and text, "
                                + "including the debug lines Dalamud normally hides."),
            new(NoteKind.Added, "Copy report puts your version, a few settings and the recent log (or just the lines you "
                                + "select) on the clipboard, ready to paste into a GitHub issue."),
            new(NoteKind.Added, "Report a bug and Suggest a feature buttons open a pre-filled GitHub issue. "
                                + "Feature ideas are very welcome there too."),
        ]),

        new("1.4.0", "A complete visual overhaul",
        [
            new(NoteKind.Changed, "Every window has been redesigned around a single Eorzean theme: dark glass panels, brass rules and crystal-blue highlights."),
            new(NoteKind.Removed, "The Compact and Neon layouts are gone. Classic is now the only view, and it received all of the design work."),
            new(NoteKind.Changed, "Settings moved from stacked collapsing headers to a sectioned window with a navigation rail and animated toggles."),
            new(NoteKind.Improved, "Statistics charts are now properly drawn, with hover tooltips, in place of the old text bars."),
            new(NoteKind.Improved, "The loot list highlights new drops with a brass sweep, marks rarity on every row and sizes its columns to the content."),
            new(NoteKind.Changed, "The roll window is now a set of rarity-tinted cards with a countdown ring and a crown on the winner."),
            new(NoteKind.Added, "Estimated market value of everything you loot, priced for your home world "
                                + "through Universalis. The running total is independent of how many items the list "
                                + "keeps, and has its own reset button."),
            new(NoteKind.Added, "Release notes - this window - appear once after each update."),
            new(NoteKind.Changed, "The overlay now waits until your character has finished logging in before it appears."),
            new(NoteKind.Fixed, "A drawing error inside a window could leave ImGui's window stack unbalanced."),
        ]),

        new("1.3.0", "Better tracking and a blacklist",
        [
            new(NoteKind.Added, "Item blacklist, managed from the right-click menu on any loot row."),
            new(NoteKind.Added, "Open the tracker automatically when a duty starts."),
            new(NoteKind.Improved, "Crafting recognises 'loop of' items and 'is added to your inventory' messages."),
            new(NoteKind.Fixed, "Item names beginning with 'The' are matched correctly."),
        ]),

        new("1.2.6", "Crafting and gathering fixes",
        [
            new(NoteKind.Improved, "Synthesis tracking understands coil, plank, length, stack and bolt measure words."),
            new(NoteKind.Added, "Support for 'sack of' items such as nuts."),
        ]),
    ];

    /// <summary>The running assembly's version, formatted the way the notes list them.</summary>
    public static string CurrentVersion
    {
        get
        {
            var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>The newest release, or null when the list is empty.</summary>
    public static Release? Latest => Releases.Length > 0 ? Releases[0] : null;

    /// <summary>
    /// Everything published since <paramref name="sinceVersion"/>. An unknown or missing
    /// version yields just the newest release, so an upgrade never dumps the whole history.
    /// </summary>
    public static IReadOnlyList<Release> Since(string sinceVersion)
    {
        if (!Version.TryParse(sinceVersion, out var seen))
            return Latest.HasValue ? [Latest.Value] : [];

        return Releases
            .Where(r => Version.TryParse(r.Version, out var v) && v > seen)
            .ToList();
    }

    /// <summary>True when the user has not yet dismissed the notes for the running version.</summary>
    public static bool HasUnseenNotes(string lastSeenVersion)
        => !string.Equals(lastSeenVersion, CurrentVersion, StringComparison.Ordinal)
           && Since(lastSeenVersion).Count > 0;

    public static string KindLabel(NoteKind kind) => kind switch
    {
        NoteKind.Added => "NEW",
        NoteKind.Changed => "CHANGED",
        NoteKind.Improved => "IMPROVED",
        NoteKind.Fixed => "FIXED",
        NoteKind.Removed => "REMOVED",
        _ => "NOTE",
    };

    public static System.Numerics.Vector4 KindColor(NoteKind kind) => kind switch
    {
        NoteKind.Added => Theme.Good,
        NoteKind.Changed => Theme.Crystal,
        NoteKind.Improved => Theme.Gold,
        NoteKind.Fixed => Theme.Warn,
        NoteKind.Removed => Theme.Bad,
        _ => Theme.TextMuted,
    };
}
