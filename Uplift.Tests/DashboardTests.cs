using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Models;
using Uplift.API.Services;

public partial class DebtTests
{
    private static Debt Loan() => new()
    {
        CreditorName = "Sprout", MonthlyPayment = 25, LoanTermMonths = 4, FirstDueDate = Today
    };

    private static PaymentEntry Activity(Debt loan, int sequence, string kind,
        decimal? amount = null, int? replaces = null, DateOnly? date = null) => new()
    {
        DebtId = loan.Id, Sequence = sequence, Kind = kind, Amount = amount, Replaces = replaces,
        Date = date ?? Today
    };

    [Fact]
    public void UnknownLegacyBalanceDoesNotCountAsZero()
    {
        var legacy = new Debt();
        var valid = Loan();
        var result = DashboardService.Calculate([legacy, valid], [], Today);
        Assert.Null(result.EstimatedOutstanding);
        Assert.Equal(1, result.UnknownBalances);
        Assert.Null(result.Loans[0].EstimatedBalance);
        Assert.Equal(100m, result.Loans[1].EstimatedBalance);
        Assert.Equal("First payment", result.NextMilestone);
        legacy.ConfirmedBalance = 5;
        legacy.BalanceAsOf = Today;
        Assert.Equal(105m, DashboardService.Calculate([legacy, valid], [], Today).EstimatedOutstanding);
    }

    [Fact]
    public void ConfirmationsDriveProgressEvenWhenBalancesAndPaymentsDiffer()
    {
        var first = Loan();
        var second = Loan();
        var third = Loan();
        var entries = new List<PaymentEntry> { Activity(first, 1, "settlement"),
            Activity(second, 1, "payment", 125), Activity(third, 1, "fee", 20) };
        DashboardResponse Summary(params Debt[] loans) => DashboardService.Calculate(loans, entries, Today);
        var result = Summary(first, second, third);
        Assert.Equal(125m, result.TotalPaid);
        Assert.Equal(120m, result.EstimatedOutstanding);
        Assert.Equal(1, result.Cleared);
        Assert.Equal(33.3m, result.ProgressPercent);
        Assert.Equal("Halfway there", result.NextMilestone);
        Assert.Null(result.Loans[0].Next);
        Assert.Null(result.Loans[1].SettledOn);
        Assert.Equal(0m, result.Loans[1].EstimatedBalance);
        Assert.Equal(25m, result.Loans[2].Next!.Remaining);
        Assert.Equal("All debts cleared", Summary(first, second).NextMilestone);
        entries.Add(Activity(second, 2, "settlement"));
        var done = Summary(first, second);
        Assert.Equal(100m, done.ProgressPercent);
        Assert.Null(done.NextMilestone);
        Assert.All(done.Milestones, m => Assert.True(m.Reached));
        entries.Add(Activity(second, 3, "undo", replaces: 2));
        Assert.Equal(50m, Summary(first, second).ProgressPercent);
        Assert.Equal(25m, Summary(first, second, third, Loan()).ProgressPercent);
    }

    [Fact]
    public void RecentActivityIsBoundedAndOrderedWithoutLosingOlderPayments()
    {
        var loan = Loan();
        var entries = Enumerable.Range(1, 7).Select(i => Activity(loan, i, "payment", i,
            date: i == 7 ? new DateOnly(2024, 1, 31) : Today)).ToArray();
        var view = DashboardService.Calculate([loan], entries, Today);
        Assert.Equal(new[] { 6, 5, 4, 3, 2 }, view.Recent.Select(p => p.Sequence));
        Assert.Equal(28m, view.TotalPaid);
        Assert.Equal(21m, view.PaidThisMonth);
        Assert.Equal("First debt cleared", view.NextMilestone);
    }

    [Fact]
    public async Task DashboardReflectsCorrectionsAndSnapshotWithoutDoubleCounting()
    {
        await using var factory = Factory("dashboard_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA dashboard_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();
        async Task<DashboardResponse> Get()
        {
            var response = await client.GetAsync("/api/dashboard");
            Assert.True(response.Headers.CacheControl!.NoStore);
            return (await response.Content.ReadFromJsonAsync<DashboardResponse>())!;
        }
        var empty = await Get();
        Assert.Equal(Today, empty.AsOf);
        Assert.Equal(0, empty.Total);
        Assert.Equal(0m, empty.ProgressPercent);
        Assert.Equal(0m, empty.EstimatedOutstanding);
        Assert.Null(empty.NextMilestone);
        Assert.All(empty.Milestones, m => Assert.False(m.Reached));
        var input = Valid();
        input["confirmedBalance"] = 60;
        input["balanceAsOf"] = "2024-02-28";
        input["firstDueDate"] = "2024-01-31";
        var created = await client.PostAsJsonAsync(Path, input);
        var url = created.Headers.Location + "/payments";
        async Task Post(PaymentRequest request) =>
            (await client.PostAsJsonAsync(url, request)).EnsureSuccessStatusCode();
        await Post(Request(0, 10, date: Today.AddDays(-1)));
        await Post(Request(1, 20));
        await Post(Request(2, 15, replaces: 2));
        await Post(Request(3, 5, "fee"));
        var current = await Get();
        Assert.Equal(25m, current.TotalPaid);
        Assert.Equal(50m, current.EstimatedOutstanding);
        Assert.Equal(2, current.Recent.Count);
        Assert.Equal(8.33m, current.Loans[0].Next!.Remaining);
        Assert.True(current.Loans[0].Next!.Overdue);
        await Post(Request(4, null, "undo", 3));
        Assert.Equal(10m, (await Get()).TotalPaid);
        await Post(Request(5, null, "settlement"));
        var done = await Get();
        Assert.Equal(1, done.Cleared);
        Assert.Equal(0m, done.EstimatedOutstanding);
        Assert.Equal(10m, done.TotalPaid);
    }
}
