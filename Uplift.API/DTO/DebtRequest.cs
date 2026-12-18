using Uplift.API.Services;
using System.ComponentModel.DataAnnotations;

namespace Uplift.API.DTOs;

public class CreditorNameRequest
{
    [Required]
    [MaxLength(200)]
    [RegularExpression(@"^[^\p{Cc}]+\z", ErrorMessage = "Remove control characters.")]
    public string CreditorName { get; set; } = string.Empty;
}

public class DebtRequest : CreditorNameRequest, IValidatableObject
{
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal PrincipalAmount { get; set; }

    [Range(typeof(decimal), "0", "9999")]
    public required decimal InterestRate { get; set; }

    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal MonthlyPayment { get; set; }

    [Range(1, 600)]
    public int LoanTermMonths { get; set; }

    [Required, RegularExpression("^(monthly|annual|unknown)\\z")]
    public string InterestPeriod { get; set; } = "unknown";

    public DateOnly? FirstDueDate { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal? ConfirmedBalance { get; set; }

    public DateOnly? BalanceAsOf { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var (field, value, digits) in new[]
        {
            (nameof(PrincipalAmount), PrincipalAmount, 2),
            (nameof(MonthlyPayment), MonthlyPayment, 2),
            (nameof(ConfirmedBalance), ConfirmedBalance ?? 0, 2),
            (nameof(InterestRate), InterestRate, 4)
        })
            if (decimal.Round(value, digits) != value)
                yield return new($"Use at most {digits} decimal places.", [field]);

        if (ConfirmedBalance.HasValue != BalanceAsOf.HasValue)
            yield return new("Supply both balance and date.", [nameof(BalanceAsOf)]);

        var clock = (TimeProvider)context.GetService(typeof(TimeProvider))!;
        var today = ManilaCalendar.Today(clock);
        if (BalanceAsOf > today || BalanceAsOf == DateOnly.MinValue)
            yield return new("Use a valid date through today.", [nameof(BalanceAsOf)]);
        if (FirstDueDate == DateOnly.MinValue || FirstDueDate > DateOnly.MaxValue.AddMonths(1 - LoanTermMonths))
            yield return new("Invalid first due date.", [nameof(FirstDueDate)]);
    }
}
