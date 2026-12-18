namespace Uplift.API.Models;

// Entries are appended. A correction or reversal references a previous entry on this debt.
public class PaymentEntry
{
    public Guid DebtId { get; init; }
    public int Sequence { get; init; }
    public Guid RequestId { get; init; }
    public required string Kind { get; init; }
    public decimal? Amount { get; init; }
    public DateOnly Date { get; init; }
    public DateOnly? InstallmentDue { get; init; }
    public int? Replaces { get; init; }
    public DateTime RecordedAt { get; init; }
}
