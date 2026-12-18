namespace Uplift.API.DTOs;

public record DebtResponse(Guid Id, string CreditorName, decimal PrincipalAmount,
    decimal InterestRate, string InterestPeriod, decimal MonthlyPayment, int LoanTermMonths,
    decimal TotalPayable, DateOnly? FirstDueDate, decimal? ConfirmedBalance,
    DateOnly? BalanceAsOf, DateOnly? LegacyDueDate, DateTime CreatedAt);
