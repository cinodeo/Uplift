using Uplift.API.DTOs;
using Uplift.API.Models;

namespace Uplift.API.Services;

public static class PaymentLedger
{
    public static PaymentSummary Calculate(Debt debt, IReadOnlyList<PaymentEntry> entries, DateOnly today)
    {
        var replaced = entries.Select(e => e.Replaces).ToHashSet();
        var history = entries.Select(e => new EntryResponse(e.Sequence, e.Kind, e.Amount, e.Date,
            e.RecordedAt, e.Replaces, e.Kind != "undo" && !replaced.Contains(e.Sequence),
            e.InstallmentDue)).ToArray();

        var balance = debt.ConfirmedBalance ??
            DebtService.ScheduledTotal(debt.MonthlyPayment, debt.LoanTermMonths);
        decimal paid = 0;
        DateOnly? settled = null;
        foreach (var entry in history.Where(e => e.Active))
        {
            if (entry.Kind == "settlement")
            {
                settled = entry.Date;
                continue;
            }
            var amount = entry.Amount!.Value;
            if (entry.Kind == "payment") paid += amount;
            // The creditor snapshot already includes all activity through its Manila date.
            if (entry.Date <= debt.BalanceAsOf) continue;
            balance += entry.Kind is "fee" or "increase" ? amount : -amount;
        }

        return new(today, entries.Count, paid, Math.Max(0, balance), Math.Max(0, -balance),
            settled, debt.ConfirmedBalance, debt.BalanceAsOf, Schedule(debt, paid, today), history,
            Achievements.DebtXp(settled), settled.HasValue ? GardenRewards.CoinsPerSettlement : 0);
    }

    private static List<Installment> Schedule(Debt debt, decimal paid, DateOnly today)
    {
        var schedule = new List<Installment>();
        if (debt.FirstDueDate is not { } first) return schedule;
        for (var index = 0; index < debt.LoanTermMonths; index++)
        {
            // Anchor each month independently so February cannot shift March.
            var due = first.AddMonths(index);
            var applied = Math.Min(paid, debt.MonthlyPayment);
            paid -= applied;
            var remaining = debt.MonthlyPayment - applied;
            schedule.Add(new(due, remaining, remaining > 0 && due < today));
        }
        return schedule;
    }

    public static string? Check(PaymentSummary current, PaymentRequest request)
    {
        if (request.Revision != current.Revision)
            return "The history changed. Refresh before recording another entry.";

        var target = current.History.FirstOrDefault(e => e.Sequence == request.Replaces && e.Active);
        if (current.SettledOn.HasValue && !(request.Kind == "undo" && target?.Kind == "settlement"))
            return "Undo settlement before changing the history.";
        if (request.Replaces.HasValue && (target == null ||
            request.Kind != "undo" && request.Kind != target.Kind))
            return "Choose an active entry of the same type.";
        if (request.Kind == "settlement" && current.History.Any(e => e.Active && e.Date > request.Date))
            return "Settlement cannot predate active entries.";

        if (request.InstallmentDue.HasValue)
        {
            var next = current.Installments.FirstOrDefault(i => i.Remaining > 0);
            if (next == null || next.Due != request.InstallmentDue || next.Remaining != request.Amount)
                return "Refresh and confirm the earliest unpaid installment and its exact remainder.";
        }
        return null;
    }
}
