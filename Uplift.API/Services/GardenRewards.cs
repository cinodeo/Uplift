using Uplift.API.DTOs;
using Uplift.API.Models;

namespace Uplift.API.Services;

public static class GardenRewards
{
    public const int CoinsPerSettlement = 10;
    private static readonly string[] Species =
        ["lotus", "sunflower", "morning-glory", "hibiscus", "lavender", "dandelion"];

    public static IReadOnlyList<Accessory> Catalog { get; } = Array.AsReadOnly<Accessory>(
    [
        new("sunhat", "Honey sunhat", "head", 6),
        new("glasses", "Berry frames", "eyes", 4),
        new("scarf", "Sky scarf", "neck", 5),
        new("crown", "Lotus crown", "head", 10),
        new("shades", "Mint shades", "eyes", 8),
        new("bow", "Peach bow", "neck", 3)
    ]);

    public static Garden Calculate(IReadOnlyList<TrackedDebt> loans, IEnumerable<RecentPayment> payments,
        IEnumerable<PaymentEntry> history, IReadOnlyList<GardenItem> purchases)
    {
        // Include superseded entries when assigning species so undo cannot shuffle the garden.
        var species = history.Where(e => e.Kind is "payment" or "settlement")
            .OrderBy(e => e.RecordedAt).ThenBy(e => e.DebtId)
            .Select(e => e.DebtId).Distinct()
            .Select((id, i) => (id, species: Species[i % Species.Length]))
            .ToDictionary(p => p.id, p => p.species);
        var latest = payments.OrderByDescending(p => p.Date).ThenByDescending(p => p.Sequence)
            .DistinctBy(p => p.DebtId).ToDictionary(p => p.DebtId);
        var flowers = loans.Where(l => l.SettledOn.HasValue || latest.ContainsKey(l.Debt.Id))
            .Select(l => CreateFlower(l, latest.GetValueOrDefault(l.Debt.Id), species[l.Debt.Id]))
            .OrderByDescending(f => f.Date).ThenBy(f => f.DebtId).ToArray();

        var cleared = loans.Count(l => l.SettledOn.HasValue);
        var owned = purchases.ToDictionary(p => p.Code);
        var items = Catalog.Select(i => owned.TryGetValue(i.Code, out var purchase)
            ? i with { Owned = true, Equipped = purchase.Equipped } : i).ToArray();
        var earned = (long)cleared * CoinsPerSettlement;
        var spent = purchases.Sum(i => (long)i.PricePaid);
        return new(earned, spent, Math.Max(0, earned - spent), Math.Max(0, spent - earned),
            CoinsPerSettlement, items, flowers);
    }

    private static Flower CreateFlower(TrackedDebt loan, RecentPayment? latest, string species)
    {
        // A zero estimate can include an overpayment. Only settlement unlocks the bloom.
        decimal? percent = loan.EstimatedBalance is decimal remaining && loan.Paid > 0
            ? decimal.Floor(loan.Paid * 1000m / (loan.Paid + remaining)) / 10m
            : null;
        return new(loan.Debt.Id, loan.Debt.CreditorName, latest?.Sequence,
            loan.SettledOn ?? latest!.Date, species, percent, loan.SettledOn.HasValue);
    }
}
