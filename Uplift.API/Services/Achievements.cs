using Uplift.API.DTOs;

namespace Uplift.API.Services;

public static class Achievements
{
    // The active settlement is the award. Changing this provisional value revalues all blooms.
    private const int XpPerSettlement = 100;

    public static int DebtXp(DateOnly? settledOn) => settledOn.HasValue ? XpPerSettlement : 0;

    public static (XpSummary Xp, Milestone[] Badges, string? Next) Calculate(
        IReadOnlyList<TrackedDebt> loans, IReadOnlyList<RecentPayment> payments)
    {
        var settlements = loans.Where(l => l.SettledOn.HasValue)
            .OrderBy(l => l.SettledOn).ThenBy(l => l.Debt.Id).ToArray();
        var total = loans.Count;
        var cleared = settlements.Length;
        var halfway = total / 2 + total % 2;
        var firstPayment = payments.Min(p => (DateOnly?)p.Date);

        // Dates describe the current set of debts, including after an undo or a new loan.
        Milestone ClearingBadge(string code, string name, int target) =>
            new(code, name, cleared, target, target > 0 && cleared >= target
                ? settlements[target - 1].SettledOn : null);

        Milestone[] badges =
        [
            new("first-payment", "First payment", payments.Count, 1, firstPayment),
            ClearingBadge("first-clear", "First debt cleared", 1),
            ClearingBadge("halfway", "Halfway there", halfway),
            ClearingBadge("debt-free", "All debts cleared", total)
        ];
        var next = total == cleared ? null : badges.First(b => !b.Reached).Name;
        var xp = new XpSummary((long)cleared * XpPerSettlement, XpPerSettlement,
            badges.Count(b => b.Reached));
        return (xp, badges, next);
    }
}
