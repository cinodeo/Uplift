using Microsoft.EntityFrameworkCore;
using Uplift.API.Data;
using Uplift.API.Models;

namespace Uplift.API.Services;

public enum ShopResult { Success, UnknownItem, NotOwned, InsufficientCoins }

public class GardenShop(UpliftDbContext db, DashboardService dashboard, TimeProvider clock)
{
    public async Task<ShopResult> UpdateAsync(string code, string action, CancellationToken token)
    {
        var accessory = GardenRewards.Catalog.SingleOrDefault(i => i.Code == code);
        if (accessory == null) return ShopResult.UnknownItem;

        await using var tx = await db.Database.BeginTransactionAsync(token);
        // Serialize the single local garden's purchases, including two different items.
        await db.Database.ExecuteSqlRawAsync(
            """LOCK TABLE "GardenItems" IN SHARE ROW EXCLUSIVE MODE""", token);
        var owned = await db.GardenItems.ToListAsync(token);
        var item = owned.Find(i => i.Code == code);
        if (action == "buy")
        {
            if (item != null) return ShopResult.Success;
            // Keep the settlement set stable until the price is recorded.
            await db.Database.ExecuteSqlRawAsync("""LOCK TABLE "PaymentEntries" IN SHARE MODE""", token);
            var view = await dashboard.ReadAsync(owned, token);
            if (view.Garden.Available < accessory.Price) return ShopResult.InsufficientCoins;
            item = new GardenItem
            {
                Code = code, Slot = accessory.Slot, PricePaid = accessory.Price,
                PurchasedAt = clock.GetUtcNow().UtcDateTime
            };
        }
        else if (item == null) return ShopResult.NotOwned;

        if (action == "remove") item.Equipped = false;
        else
        {
            var previous = owned.Find(i => i.Slot == item.Slot && i.Equipped && i.Code != code);
            if (previous != null)
            {
                // Release the unique equipped slot before filling it in the same transaction.
                previous.Equipped = false;
                await db.SaveChangesAsync(token);
            }
            if (action == "buy") db.GardenItems.Add(item);
            item.Equipped = true;
        }
        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return ShopResult.Success;
    }
}
