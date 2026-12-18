using Microsoft.EntityFrameworkCore;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Models;

namespace Uplift.API.Services;

public record PaymentResult(PaymentSummary? Summary = null, string? Conflict = null, int? DuplicateSequence = null);

public class PaymentService(UpliftDbContext db, TimeProvider clock)
{
    private Task<List<PaymentEntry>> HistoryAsync(Guid id, CancellationToken token) =>
        db.PaymentEntries.AsNoTracking().Where(e => e.DebtId == id)
            .OrderBy(e => e.Sequence).ToListAsync(token);

    public async Task<PaymentSummary?> GetAsync(Guid id, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, token);
        var debt = await db.Debts.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, token);
        if (debt is null) return null;
        var entries = await HistoryAsync(id, token);
        await tx.CommitAsync(token);
        return PaymentLedger.Calculate(debt, entries, ManilaCalendar.Today(clock));
    }

    public async Task<PaymentResult> RecordAsync(
        Guid id, PaymentRequest request, CancellationToken token)
    {
        // Serialize writes per debt, including simultaneous retries and debt edits.
        await using var tx = await db.Database.BeginTransactionAsync(token);
        var debt = await db.Debts.FromSqlInterpolated(
            $"""SELECT * FROM "Debts" WHERE "Id" = {id} FOR UPDATE""")
            .AsNoTracking().SingleOrDefaultAsync(token);
        if (debt is null) return new();

        var entries = await HistoryAsync(id, token);
        var today = ManilaCalendar.Today(clock);
        var current = PaymentLedger.Calculate(debt, entries, today);
        var prior = entries.Find(e => e.RequestId == request.RequestId);
        if (prior != null)
        {
            if (prior.Sequence - 1 != request.Revision || prior.Kind != request.Kind ||
                prior.Amount != request.Amount || prior.Date != request.Date ||
                prior.InstallmentDue != request.InstallmentDue || prior.Replaces != request.Replaces)
                return new(Conflict: "This request ID was already used for a different entry.");
            return new(current);
        }

        var conflict = PaymentLedger.Check(current, request);
        if (conflict != null) return new(Conflict: conflict);
        if (request.Kind == "payment")
        {
            var match = current.History.LastOrDefault(e => e.Active && e.Kind == "payment" &&
                e.Sequence != request.Replaces && e.Date == request.Date && e.Amount == request.Amount);
            if (match != null && request.ConfirmDuplicateOf != match.Sequence)
                return new(Conflict: "A payment for this amount and date already exists.",
                    DuplicateSequence: match.Sequence);
        }

        var entry = new PaymentEntry
        {
            DebtId = id, Sequence = current.Revision + 1, RequestId = request.RequestId,
            Kind = request.Kind, Amount = request.Amount, Date = request.Date,
            InstallmentDue = request.InstallmentDue, Replaces = request.Replaces,
            RecordedAt = clock.GetUtcNow().UtcDateTime
        };
        db.PaymentEntries.Add(entry);
        await db.SaveChangesAsync(token);
        entries.Add(entry);
        var updated = PaymentLedger.Calculate(debt, entries, today);
        await tx.CommitAsync(token);
        return new(updated);
    }
}
