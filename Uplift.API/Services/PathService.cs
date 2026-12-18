using Microsoft.EntityFrameworkCore;
using Uplift.API.Data;
using Uplift.API.DTOs;

namespace Uplift.API.Services;

public class PathService(UpliftDbContext db, TimeProvider clock)
{
    public async Task<bool> SaveAsync(PriorityRequest request, CancellationToken token)
    {
        await using var tx = await db.Database.BeginTransactionAsync(token);
        // Use the same row locks as payment writes. Acquire in ID order across concurrent saves.
        var debts = await db.Debts.FromSqlRaw("""SELECT * FROM "Debts" ORDER BY "Id" FOR UPDATE""")
            .ToListAsync(token);
        var entries = await db.PaymentEntries.AsNoTracking().OrderBy(e => e.DebtId)
            .ThenBy(e => e.Sequence).ToListAsync(token);
        var current = DashboardService.Calculate(debts, entries, ManilaCalendar.Today(clock)).Path;
        if (current.Manual != request.ExpectedManual || !current.Order.SequenceEqual(request.ExpectedOrder))
            return false;

        var positions = request.Order.Select((id, index) => (id, position: index + 1))
            .ToDictionary(pair => pair.id, pair => pair.position);
        foreach (var debt in debts)
            debt.PathPriority = positions.TryGetValue(debt.Id, out var priority) ? priority : null;

        await db.SaveChangesAsync(token);
        await tx.CommitAsync(token);
        return true;
    }
}
