using Microsoft.EntityFrameworkCore;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Models;

namespace Uplift.API.Services;

public class DebtService(UpliftDbContext db)
{
    public static decimal ScheduledTotal(decimal monthlyPayment, int months) =>
        monthlyPayment * months;

    public async Task<IEnumerable<DebtResponse>> ListAsync(CancellationToken token)
    {
        var debts = await db.Debts.AsNoTracking().OrderBy(d => d.CreditorName)
            .ThenBy(d => d.CreatedAt).ThenBy(d => d.Id).ToListAsync(token);
        return debts.Select(Map);
    }

    public async Task<DebtResponse?> GetAsync(Guid id, CancellationToken token)
    {
        var debt = await db.Debts.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, token);
        return debt is null ? null : Map(debt);
    }

    public async Task<DebtResponse> CreateAsync(DebtRequest request, CancellationToken token)
    {
        var debt = new Debt();
        Apply(debt, request);
        db.Debts.Add(debt);
        await db.SaveChangesAsync(token);
        return Map(debt);
    }

    public async Task<bool> UpdateAsync(Guid id, DebtRequest request, CancellationToken token)
    {
        var debt = await db.Debts.FindAsync([id], token);
        if (debt is null) return false;
        Apply(debt, request);
        await db.SaveChangesAsync(token);
        return true;
    }

    public async Task<bool> RenameAsync(Guid id, CreditorNameRequest request, CancellationToken token)
    {
        var name = request.CreditorName.Trim();
        return await db.Debts.Where(d => d.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(d => d.CreditorName, name), token) == 1;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken token)
    {
        var debt = await db.Debts.FindAsync([id], token);
        if (debt is null) return false;
        db.Remove(debt);
        await db.SaveChangesAsync(token);
        return true;
    }

    private static void Apply(Debt debt, DebtRequest request)
    {
        debt.CreditorName = request.CreditorName.Trim();
        debt.PrincipalAmount = request.PrincipalAmount;
        debt.InterestRate = request.InterestRate;
        debt.InterestPeriod = request.InterestPeriod;
        debt.MonthlyPayment = request.MonthlyPayment;
        debt.LoanTermMonths = request.LoanTermMonths;
        debt.TotalPayable = ScheduledTotal(request.MonthlyPayment, request.LoanTermMonths);
        debt.FirstDueDate = request.FirstDueDate;
        debt.ConfirmedBalance = request.ConfirmedBalance;
        debt.BalanceAsOf = request.BalanceAsOf;
    }

    internal static DebtResponse Map(Debt d) => new(d.Id, d.CreditorName, d.PrincipalAmount,
        d.InterestRate, d.InterestPeriod, d.MonthlyPayment, d.LoanTermMonths,
        ScheduledTotal(d.MonthlyPayment, d.LoanTermMonths), d.FirstDueDate, d.ConfirmedBalance,
        d.BalanceAsOf, d.DueDate, d.CreatedAt);
}
