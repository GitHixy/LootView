using System;
using System.Collections.Generic;
using Item = Lumina.Excel.Sheets.Item;

namespace LootView.Services;

/// <summary>The kinds of item the player can move to the top of the roll window.</summary>
public enum RollPriorityCategory
{
    Mount,
    OrchestrionRoll,
    Minion,
    TripleTriadCard,
    Barding,
    /// <summary>Emotes, hairstyles and the other unlocks the game files under the same item action.</summary>
    EmotesAndHairstyles,
    FashionAccessories,
    FramersKit,
    Gear,
}

/// <summary>
/// Which priority category an item falls in. Collectibles are told apart by what using them does
/// rather than by their item category, since mounts, for one, share theirs with plain miscellany.
/// </summary>
public static class RollPriority
{
    public static readonly RollPriorityCategory[] All = Enum.GetValues<RollPriorityCategory>();

    public static string Label(RollPriorityCategory category) => category switch
    {
        RollPriorityCategory.Mount => "Mounts",
        RollPriorityCategory.OrchestrionRoll => "Orchestrion rolls",
        RollPriorityCategory.Minion => "Minions",
        RollPriorityCategory.TripleTriadCard => "Triple Triad cards",
        RollPriorityCategory.Barding => "Chocobo barding",
        RollPriorityCategory.EmotesAndHairstyles => "Emotes, hairstyles and other unlocks",
        RollPriorityCategory.FashionAccessories => "Fashion accessories and glasses",
        RollPriorityCategory.FramersKit => "Framer's kits",
        RollPriorityCategory.Gear => "Gear",
        _ => category.ToString(),
    };

    // Category of each item looked up so far, or null for items outside every category.
    private static readonly Dictionary<uint, RollPriorityCategory?> Cache = new();

    public static RollPriorityCategory? CategoryOf(uint itemId)
    {
        if (itemId == 0)
            return null;
        if (Cache.TryGetValue(itemId, out var cached))
            return cached;

        RollPriorityCategory? category = null;
        try
        {
            if (Plugin.DataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var item))
                category = Classify(item);
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, $"Could not read the category of item {itemId}");
        }

        Cache[itemId] = category;
        return category;
    }

    public static RollPriorityCategory? Classify(Item item)
    {
        if (item.EquipSlotCategory.RowId != 0)
            return RollPriorityCategory.Gear;

        if (!item.ItemAction.IsValid)
            return null;

        return item.ItemAction.Value.Action.RowId switch
        {
            ActionMount => RollPriorityCategory.Mount,
            ActionOrchestrionRoll => RollPriorityCategory.OrchestrionRoll,
            ActionCompanion => RollPriorityCategory.Minion,
            ActionTripleTriadCard => RollPriorityCategory.TripleTriadCard,
            ActionBuddyEquip => RollPriorityCategory.Barding,
            ActionUnlockLink => RollPriorityCategory.EmotesAndHairstyles,
            ActionOrnament or ActionGlasses => RollPriorityCategory.FashionAccessories,
            ActionFramersKit => RollPriorityCategory.FramersKit,
            _ => (RollPriorityCategory?)null,
        };
    }

    // Values of ItemAction.Action, as in Dalamud's own (internal) ItemActionAction enum.
    private const uint ActionCompanion = 853;
    private const uint ActionBuddyEquip = 1013;
    private const uint ActionMount = 1322;
    private const uint ActionUnlockLink = 2633;
    private const uint ActionTripleTriadCard = 3357;
    private const uint ActionOrnament = 20086;
    private const uint ActionOrchestrionRoll = 25183;
    private const uint ActionFramersKit = 29459;
    private const uint ActionGlasses = 37312;

    /// <summary>
    /// Where an item stands in the player's list: its category's place, or after every listed one
    /// when its category isn't listed.
    /// </summary>
    public static int Rank(uint itemId, IReadOnlyList<RollPriorityCategory> order)
    {
        if (order.Count == 0 || CategoryOf(itemId) is not { } category)
            return int.MaxValue;

        for (var i = 0; i < order.Count; i++)
            if (order[i] == category)
                return i;
        return int.MaxValue;
    }
}
