using System.ComponentModel.DataAnnotations;
using Uplift.API.Services;

namespace Uplift.API.DTOs;

public sealed class PaymentRequest : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int? ConfirmDuplicateOf { get; init; }
    public required Guid RequestId { get; init; }
    [Range(0, int.MaxValue)]
    public required int Revision { get; init; }
    [Required, RegularExpression(@"^(payment|fee|waiver|increase|decrease|settlement|undo)\z")]
    public required string Kind { get; init; }
    public required DateOnly Date { get; init; }
    [Range(typeof(decimal), "0.01", "999999999")]
    public decimal? Amount { get; init; }
    public DateOnly? InstallmentDue { get; init; }
    [Range(1, int.MaxValue)]
    public int? Replaces { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var clock = (TimeProvider)context.GetService(typeof(TimeProvider))!;
        if (RequestId == Guid.Empty)
            yield return new("Supply a nonempty request ID.", [nameof(RequestId)]);
        if (Date == DateOnly.MinValue || Date > ManilaCalendar.Today(clock))
            yield return new("Use a date through today in Manila.", [nameof(Date)]);
        if ((Kind is "undo" or "settlement") == Amount.HasValue ||
            Amount is decimal amount && decimal.Round(amount, 2) != amount)
            yield return new("Use a positive amount in centavos only for monetary entries.", [nameof(Amount)]);
        if (Kind == "undo" && Replaces is null || Kind == "settlement" && Replaces is not null)
            yield return new("Invalid entry reference.", [nameof(Replaces)]);
        if (InstallmentDue.HasValue && (Kind != "payment" || Replaces.HasValue))
            yield return new("Only new payments can complete installments.", [nameof(InstallmentDue)]);
    }
}

public record Installment(DateOnly Due, decimal Remaining, bool Overdue);
public record EntryResponse(int Sequence, string Kind, decimal? Amount, DateOnly Date,
    DateTime RecordedAt, int? Replaces, bool Active, DateOnly? InstallmentDue);
public record PaymentSummary(DateOnly Today, int Revision, decimal Paid, decimal EstimatedBalance,
    decimal Excess, DateOnly? SettledOn, decimal? ConfirmedBalance, DateOnly? BalanceAsOf,
    IReadOnlyList<Installment> Installments, IReadOnlyList<EntryResponse> History, int SettlementXp, int SettlementCoins);
