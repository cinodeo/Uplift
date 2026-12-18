using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Models;
using Uplift.API.Services;

public partial class DebtTests
{
    [Fact]
    public void OneFlowerTracksAmountsAndOnlySettlementUnlocksBloom()
    {
        var loan = Loan();
        var entries = new List<PaymentEntry>();
        Garden Read() => DashboardService.Calculate([loan], entries, Today).Garden;
        Flower Current() => Assert.Single(Read().Flowers);
        Assert.Empty(Read().Flowers);
        entries.Add(Activity(loan, 1, "payment", 25));
        Assert.Equal(25m, Current().PaidPercent);
        entries.Add(Activity(loan, 2, "payment", 25));
        Assert.Equal(50m, Current().PaidPercent);
        entries.Add(Activity(loan, 3, "fee", 50));
        Assert.Equal(33.3m, Current().PaidPercent);
        entries.Add(Activity(loan, 4, "payment", 100));
        Assert.Equal(100m, Current().PaidPercent);
        Assert.False(Current().Settled);
        entries.Add(Activity(loan, 5, "payment", 1));
        Assert.Equal(100m, Current().PaidPercent);
        Assert.False(Current().Settled);
        entries.Add(Activity(loan, 6, "settlement"));
        Assert.True(Current().Settled);
        entries.Add(Activity(loan, 7, "undo", replaces: 6));
        Assert.False(Current().Settled);
        entries.Add(Activity(loan, 8, "payment", 10, replaces: 4));
        Assert.Equal(40.6m, Current().PaidPercent);
    }

    [Fact]
    public void UnknownBalanceAndSettlementWithoutPaymentHaveDistinctFlowerStates()
    {
        var loan = Loan();
        loan.MonthlyPayment = 0;
        Flower Read(PaymentEntry entry) =>
            Assert.Single(DashboardService.Calculate([loan], [entry], Today).Garden.Flowers);
        Assert.Null(Read(Activity(loan, 1, "payment", 5)).PaidPercent);
        var cleared = Read(Activity(loan, 1, "settlement"));
        Assert.True(cleared.Settled);
        Assert.Null(cleared.PaidPercent);
        Assert.Equal(Today, cleared.Date);
        loan.ConfirmedBalance = 15;
        loan.BalanceAsOf = Today;
        Assert.Equal(25m, Read(Activity(loan, 1, "payment", 5)).PaidPercent);
    }

    [Fact]
    public void EachPaidDebtGetsOneFlowerEvenBeyondRecentHistory()
    {
        var loans = Enumerable.Range(0, 7).Select(_ => Loan()).ToArray();
        var entries = loans.Select((loan, i) => new PaymentEntry
        {
            DebtId = loan.Id, Sequence = 1, Kind = "payment", Amount = .01m, Date = Today,
            RecordedAt = DateTime.UnixEpoch.AddDays(i)
        }).ToList();
        Garden Read() => DashboardService.Calculate(loans, entries, Today).Garden;
        var original = Read();
        Assert.Equal(7, original.Flowers.Count);
        Assert.Equal(6, original.Flowers.Select(f => f.Species).Distinct().Count());
        Assert.Equal("lotus", original.Flowers.Single(f => f.DebtId == loans[0].Id).Species);
        Assert.Equal(0, original.Earned);
        entries.Add(Activity(loans[0], 2, "undo", replaces: 1));
        entries.Add(Activity(loans[1], 2, "fee", 1));
        entries.Add(Activity(loans[1], 3, "waiver", 1));
        var remaining = Read();
        Assert.Equal(original.Flowers.Where(f => f.DebtId != loans[0].Id), remaining.Flowers);
    }

    [Fact]
    public async Task GardenUsesActivePaymentsAndSerializesPurchases()
    {
        await using var factory = Factory("garden_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA garden_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();
        async Task<Garden> View() => (await client.GetFromJsonAsync<DashboardResponse>("/api/dashboard"))!.Garden;
        async Task<HttpStatusCode> Use(string code, string action = "buy") =>
            (await client.PutAsJsonAsync($"/api/garden/items/{code}", new { action, price = 0, available = 999 })).StatusCode;
        async Task<string> NewLoan()
        {
            var response = await client.PostAsJsonAsync(Path, Valid());
            return response.EnsureSuccessStatusCode().Headers.Location + "/payments";
        }
        var url = await NewLoan();
        async Task<PaymentSummary> Post(PaymentRequest entry) =>
            (await (await client.PostAsJsonAsync(url, entry)).EnsureSuccessStatusCode()
                .Content.ReadFromJsonAsync<PaymentSummary>())!;
        Assert.Empty((await View()).Flowers);
        Assert.Equal(HttpStatusCode.NotFound, await Use("invalid"));
        Assert.Equal(HttpStatusCode.BadRequest, await Use("bow", "gift"));
        Assert.Equal(HttpStatusCode.Conflict, await Use("bow", "wear"));
        Assert.Equal(HttpStatusCode.Conflict, await Use("bow"));

        var partial = Request(0, .01m);
        await Post(partial);
        await Post(partial);
        Assert.Equal("lotus", Assert.Single((await View()).Flowers).Species);
        await Post(Request(1, 10, replaces: 1));
        Assert.Equal(2, Assert.Single((await View()).Flowers).Sequence);
        Assert.Equal(0, (await Post(Request(2, 89.99m))).SettlementCoins);
        Assert.Equal(3, Assert.Single((await View()).Flowers).Sequence);
        Assert.Equal(0, (await View()).Available);
        var settlement = Request(3, null, "settlement");
        Assert.Equal(10, (await Post(settlement)).SettlementCoins);
        await Post(settlement);
        Assert.Equal(10, (await View()).Available);

        var race = await Task.WhenAll(Use("sunhat"), Use("shades"));
        Assert.Single(race, s => s == HttpStatusCode.NoContent);
        Assert.Single(race, s => s == HttpStatusCode.Conflict);
        var won = Assert.Single((await View()).Items, i => i.Owned);
        Assert.True(won.Equipped);
        Assert.Equal(HttpStatusCode.NoContent, await Use(won.Code));
        Assert.Equal(won.Price, (await View()).Spent);
        Assert.Equal(HttpStatusCode.NoContent, await Use(won.Code, "remove"));
        Assert.DoesNotContain((await View()).Items, i => i.Equipped);
        Assert.Equal(HttpStatusCode.NoContent, await Use(won.Code, "wear"));
        await Post(Request(4, null, "undo", 4));
        var afterUndo = await View();
        Assert.Equal(0, afterUndo.Available);
        Assert.Equal(won.Price, afterUndo.Pending);
        Assert.Contains(afterUndo.Items, i => i.Owned && i.Equipped);
        Assert.Equal(HttpStatusCode.Conflict, await Use("bow"));
        await Post(Request(5, null, "settlement"));
        Assert.Equal(10 - won.Price, (await View()).Available);
        Assert.Equal(0, (await View()).Pending);

        url = await NewLoan();
        await Post(Request(0, null, "settlement"));
        var alternative = won.Code == "sunhat" ? "crown" : "glasses";
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "GardenItems" ADD CONSTRAINT fail_insert CHECK ("Code" NOT IN ('crown','glasses'))
            """);
        Assert.Equal(HttpStatusCode.InternalServerError, await Use(alternative));
        Assert.Equal(won.Code, Assert.Single((await View()).Items, i => i.Equipped).Code);
        await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "GardenItems" DROP CONSTRAINT fail_insert""");
        var retries = await Task.WhenAll(Use(alternative), Use(alternative));
        Assert.All(retries, status => Assert.Equal(HttpStatusCode.NoContent, status));
        var swapped = await View();
        Assert.Equal(2, swapped.Items.Count(i => i.Owned));
        Assert.Equal(alternative, Assert.Single(swapped.Items, i => i.Equipped).Code);
        Assert.Equal(20 - swapped.Items.Where(i => i.Owned).Sum(i => i.Price), swapped.Available);
        Assert.Equal(HttpStatusCode.NoContent, await Use(won.Code, "wear"));
        Assert.Equal(won.Code, Assert.Single((await View()).Items, i => i.Equipped).Code);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""UPDATE "GardenItems" SET "Equipped" = true"""));
    }
}
