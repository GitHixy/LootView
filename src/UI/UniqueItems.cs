using System;
using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game;
using Item = Lumina.Excel.Sheets.Item;

namespace LootView.UI;

/// <summary>
/// Unique items you already carry. The game rejects a Need or Greed on one of those, so the roll
/// window warns about it instead of letting the click fail.
/// </summary>
public static class UniqueItems
{
    // Whether each item is Unique: that never changes, unlike what you carry.
    private static readonly Dictionary<uint, bool> Unique = new();

    // What you carry is read at most this often per item, not every frame.
    private static readonly TimeSpan OwnedRefresh = TimeSpan.FromSeconds(1);
    private static readonly Dictionary<uint, (bool Owned, DateTime ReadAt)> Owned = new();

    public static bool IsUnique(uint itemId)
    {
        if (itemId == 0)
            return false;

        if (!Unique.TryGetValue(itemId, out var unique))
        {
            unique = Plugin.DataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var item) && item.IsUnique;
            Unique[itemId] = unique;
        }
        return unique;
    }

    /// <summary>
    /// True when the item is Unique and one is already in your inventory, armoury chest or
    /// equipped gear, NQ or HQ.
    /// </summary>
    public static bool AlreadyOwned(uint itemId)
    {
        if (!IsUnique(itemId) || !Plugin.ClientState.IsLoggedIn)
            return false;

        var now = DateTime.Now;
        if (Owned.TryGetValue(itemId, out var cached) && now - cached.ReadAt < OwnedRefresh)
            return cached.Owned;

        var owned = CountCarried(itemId) > 0;
        Owned[itemId] = (owned, now);
        return owned;
    }

    private static unsafe int CountCarried(uint itemId)
    {
        try
        {
            var inventory = InventoryManager.Instance();
            if (inventory == null)
                return 0;

            return inventory->GetInventoryItemCount(itemId, false, true, true) +
                   inventory->GetInventoryItemCount(itemId, true, true, true);
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, $"Could not count item {itemId} in your inventory");
            return 0;
        }
    }

    public const string OwnedNote =
        "This item is Unique and you already have one in your inventory, armoury chest or equipped gear. " +
        "The game won't let you Need or Greed on it: pass, or let the timer run out.";
}
