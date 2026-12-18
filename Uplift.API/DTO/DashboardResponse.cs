namespace Uplift.API.DTOs;

public record TrackedDebt(DebtResponse Debt, decimal Paid, decimal? EstimatedBalance,
    DateOnly? SettledOn, Installment? Next);
public record RecentPayment(Guid DebtId, string CreditorName, DateOnly Date, decimal Amount, int Sequence);
public record XpSummary(long Total, int PerSettlement, int BadgesEarned);
public record Milestone(string Code, string Name, int Current, int Target, DateOnly? EarnedOn)
{
    public bool Reached => EarnedOn.HasValue;
}
public record DashboardResponse(DateOnly AsOf, int Total, int Cleared, decimal ProgressPercent,
    decimal TotalPaid, decimal PaidThisMonth, decimal? EstimatedOutstanding, int UnknownBalances,
    IReadOnlyList<TrackedDebt> Loans, IReadOnlyList<RecentPayment> Recent,
    IReadOnlyList<Milestone> Milestones, string? NextMilestone, RepaymentPath Path, XpSummary Xp, Garden Garden);
