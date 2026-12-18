using System.Data;
using Microsoft.EntityFrameworkCore;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Models;

namespace Uplift.API.Services;

public class DashboardService(UpliftDbContext db, TimeProvider clock)
{
    public async Task<DashboardResponse> GetAsync(CancellationToken token)
    {
        // All queries must describe the same point in time, including during a correction.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var purchases = await db.GardenItems.AsNoTracking().ToListAsync(token);
        var result = await ReadAsync(purchases, token);
        await tx.CommitAsync(token);
        return result;
    }

    internal async Task<DashboardResponse> ReadAsync(IReadOnlyList<GardenItem> purchases, CancellationToken token)
    {
        var today = ManilaCalendar.Today(clock);
        var debts = await db.Debts.AsNoTracking().OrderBy(d => d.CreditorName)
            .ThenBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(token);
        var entries = await db.PaymentEntries.AsNoTracking().OrderBy(e => e.DebtId)
            .ThenBy(e => e.Sequence).ToListAsync(token);
        return Calculate(debts, entries, today, purchases);
    }

    public static DashboardResponse Calculate(IReadOnlyList<Debt> debts,
        IEnumerable<PaymentEntry> entries, DateOnly today, IReadOnlyList<GardenItem>? purchases = null)
    {
        var byDebt = entries.ToLookup(e => e.DebtId);
        var loans = new List<TrackedDebt>();
        var payments = new List<RecentPayment>();
        foreach (var debt in debts)
        {
            var ledger = PaymentLedger.Calculate(debt, byDebt[debt.Id].ToArray(), today);
            var hasBasis = debt.ConfirmedBalance.HasValue ||
                debt.MonthlyPayment > 0 && debt.LoanTermMonths > 0;
            var settled = ledger.SettledOn.HasValue;
            loans.Add(new(DebtService.Map(debt), ledger.Paid,
                settled || !hasBasis ? null : ledger.EstimatedBalance, ledger.SettledOn,
                settled ? null : ledger.Installments.FirstOrDefault(i => i.Remaining > 0)));
            payments.AddRange(ledger.History.Where(e => e.Active && e.Kind == "payment")
                .Select(e => new RecentPayment(debt.Id, debt.CreditorName, e.Date, e.Amount!.Value, e.Sequence)));
        }

        var total = loans.Count;
        var cleared = loans.Count(l => l.SettledOn.HasValue);
        var unknown = loans.Count(l => l.SettledOn == null && l.EstimatedBalance == null);
        // A partial subtotal must never appear to cover all outstanding balances.
        decimal? outstanding = unknown == 0 ? loans.Sum(l => l.EstimatedBalance ?? 0) : null;
        var percent = total == 0 ? 0 : decimal.Floor(cleared * 1000m / total) / 10m;
        var (xp, badges, next) = Achievements.Calculate(loans, payments);
        var recent = payments.OrderByDescending(p => p.Date).ThenBy(p => p.DebtId)
            .ThenByDescending(p => p.Sequence).Take(5).ToArray();
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        return new(today, total, cleared, percent, loans.Sum(l => l.Paid),
            payments.Where(p => p.Date >= monthStart && p.Date <= today).Sum(p => p.Amount),
            outstanding, unknown, loans, recent, badges, next,
            Snowball.Calculate(loans, debts, today), xp,
            GardenRewards.Calculate(loans, payments, byDebt.SelectMany(group => group), purchases ?? []));
    }
}
