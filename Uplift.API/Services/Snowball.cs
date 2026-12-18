using Uplift.API.DTOs;
using Uplift.API.Models;

namespace Uplift.API.Services;

public static class Snowball
{
    private const int UpcomingDays = 7;

    public static RepaymentPath Calculate(IReadOnlyList<TrackedDebt> loans,
        IReadOnlyList<Debt> debts, DateOnly today)
    {
        var priorities = debts.Where(d => d.PathPriority.HasValue)
            .ToDictionary(d => d.Id, d => d.PathPriority!.Value);
        var open = loans.Where(l => l.SettledOn == null).ToArray();
        var ranked = open.Where(l => l.EstimatedBalance > 0)
            .OrderBy(l => priorities.GetValueOrDefault(l.Debt.Id, int.MaxValue))
            .ThenBy(l => l.EstimatedBalance)
            .ThenBy(l => l.Debt.CreatedAt)
            .ThenBy(l => l.Debt.Id)
            .Select(l => l.Debt.Id).ToArray();
        var review = open.Where(l => l.EstimatedBalance is null or <= 0)
            .Select(l => l.Debt.Id).ToArray();
        var urgent = open.Where(l => l.Next != null && l.Next.Due.DayNumber - today.DayNumber <= UpcomingDays)
            .OrderBy(l => l.Next!.Due).ThenBy(l => l.Debt.Id)
            .Select(l => l.Debt.Id).ToArray();
        return new(priorities.Count > 0, ranked, review, urgent);
    }
}
