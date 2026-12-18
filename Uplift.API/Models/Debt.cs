namespace Uplift.API.Models;

public class Debt
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string CreditorName { get; set; } = string.Empty;

    public decimal PrincipalAmount { get; set; }

    public decimal InterestRate { get; set; }

    public decimal TotalPayable { get; set; }

    public decimal MonthlyPayment { get; set; }

    public int LoanTermMonths { get; set; }

    public string InterestPeriod { get; set; } = "unknown";
    public decimal? ConfirmedBalance { get; set; }
    public DateOnly? BalanceAsOf { get; set; }
    public DateOnly? FirstDueDate { get; set; }

    // Legacy date with unspecified meaning.
    public DateOnly? DueDate { get; set; }

    public int? PathPriority { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}