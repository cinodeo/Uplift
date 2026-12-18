using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Services;

public partial class DebtTests
{
    [Theory]
    [InlineData(0, 0, false, false)]
    [InlineData(1, 0, false, false)]
    [InlineData(1, 1, true, true)]
    [InlineData(3, 1, false, false)]
    [InlineData(3, 2, true, false)]
    [InlineData(4, 2, true, false)]
    [InlineData(4, 3, true, false)]
    [InlineData(4, 4, true, true)]
    public void BadgeBoundaries(int total, int cleared, bool halfway, bool complete)
    {
        var loans = Enumerable.Range(0, total).Select(_ => Loan()).ToArray();
        var entries = loans.Take(cleared).Select((loan, i) =>
            Activity(loan, 1, "settlement", date: Today.AddDays(i - cleared))).Reverse();
        var view = DashboardService.Calculate(loans, entries, Today);
        Assert.Equal(cleared * 100L, view.Xp.Total);
        Assert.Equal(100, view.Xp.PerSettlement);
        Assert.Equal(4, view.Milestones.DistinctBy(m => m.Code).Count());
        var badges = view.Milestones.ToDictionary(m => m.Code);
        Assert.False(badges["first-payment"].Reached);
        Assert.Equal(cleared > 0, badges["first-clear"].Reached);
        Assert.Equal(halfway, badges["halfway"].Reached);
        Assert.Equal(complete, badges["debt-free"].Reached);
        Assert.Equal((total + 1) / 2, badges["halfway"].Target);
        Assert.Equal(cleared, badges["halfway"].Current);
        Assert.Equal(halfway ? Today.AddDays((total + 1) / 2 - 1 - cleared) : (DateOnly?)null,
            badges["halfway"].EarnedOn);
        Assert.Equal(view.Milestones.Count(m => m.Reached), view.Xp.BadgesEarned);
    }

    [Fact]
    public void OnlyActivePaymentsCountIncludingThoseOutsideRecentActivity()
    {
        var loan = Loan();
        loan.FirstDueDate = Today.AddYears(-2);
        loan.ConfirmedBalance = 0;
        loan.BalanceAsOf = Today;
        var history = Enumerable.Range(1, 7)
            .Select(n => Activity(loan, n, "payment", 20, date: Today.AddDays(n - 8))).ToList();
        DashboardResponse Read() => DashboardService.Calculate([loan], history, Today);
        Assert.Equal(Today.AddDays(-7), Read().Milestones[0].EarnedOn);
        history.Add(Activity(loan, 8, "payment", 100, 1));
        Assert.Equal(7, Read().Milestones[0].Current);
        Assert.Equal(Today.AddDays(-6), Read().Milestones[0].EarnedOn);
        Assert.Equal(0, Read().Xp.Total);
        for (int target = 2; target <= 8; target++)
            history.Add(Activity(loan, history.Count + 1, "undo", replaces: target));
        history.Add(Activity(loan, 16, "waiver", 5));
        history.Add(Activity(loan, 17, "fee", 5));
        Assert.Equal(new XpSummary(0, 100, 0), Read().Xp);
        Assert.Null(Read().Milestones[0].EarnedOn);
        Assert.Equal("First payment", Read().NextMilestone);
    }

    [Fact]
    public async Task RetriedSettlementUndoReconfirmationAndDebtRecreationCannotStackXp()
    {
        await using var factory = Factory("achievement_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA achievement_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();

        async Task<Uri> Create()
        {
            var input = Valid();
            input["xp"] = 99999;
            input["settledOn"] = "2024-02-29";
            var created = await client.PostAsJsonAsync(Path, input);
            return created.EnsureSuccessStatusCode().Headers.Location!;
        }
        async Task<DashboardResponse> View() =>
            (await client.GetFromJsonAsync<DashboardResponse>("/api/dashboard"))!;
        var debt = await Create();
        var url = debt + "/payments";
        async Task<PaymentSummary> Record(PaymentRequest request)
        {
            var result = await client.PostAsJsonAsync(url, request);
            return (await result.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PaymentSummary>())!;
        }

        Assert.Equal(0, (await View()).Xp.Total);
        Assert.Equal(0, (await Record(Request(0, 99.99m))).SettlementXp);
        Assert.Equal(new XpSummary(0, 100, 1), (await View()).Xp);
        var confirmation = Request(1, null, "settlement");
        var results = await Task.WhenAll(Record(confirmation), Record(confirmation));
        Assert.All(results, r => Assert.Equal(100, r.SettlementXp));
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, Request(2, null, "settlement"))).StatusCode);
        Assert.Equal(new XpSummary(100, 100, 4), (await View()).Xp);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync(debt)).StatusCode);
        Assert.Equal(0, (await Record(Request(2, null, "undo", 2))).SettlementXp);
        Assert.Equal(0, (await Record(confirmation)).SettlementXp);
        Assert.Equal(new XpSummary(0, 100, 1), (await View()).Xp);
        await Record(Request(3, null, "settlement"));
        var other = await Create();
        Assert.Equal(new XpSummary(100, 100, 3), (await View()).Xp);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(other)).StatusCode);
        Assert.Equal(100, (await View()).Xp.Total);
        await Create();
        using var reloaded = factory.CreateClient();
        var refreshed = await reloaded.GetFromJsonAsync<DashboardResponse>("/api/dashboard");
        Assert.Equal(new XpSummary(100, 100, 3), refreshed!.Xp);
        Assert.Equal("All debts cleared", refreshed.NextMilestone);
    }
}
