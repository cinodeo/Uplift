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
    private static readonly DateOnly Today = new(2024, 2, 29);

    [Fact]
    public void ScheduleClampsWithoutDriftAndRecalculates()
    {
        var debt = new Debt { MonthlyPayment = 33.33m, LoanTermMonths = 3 };
        PaymentSummary Summary() => PaymentLedger.Calculate(debt, [], Today);
        Assert.Empty(Summary().Installments);
        Assert.Equal(99.99m, Summary().EstimatedBalance);
        debt.FirstDueDate = new(2024, 1, 31);
        Assert.Equal(new Installment(new(2024, 1, 31), 33.33m, true), Summary().Installments[0]);
        Assert.Equal(new Installment(Today, 33.33m, false), Summary().Installments[1]);
        Assert.Equal(new DateOnly(2024, 3, 31), Summary().Installments[2].Due);
        debt.FirstDueDate = new(2023, 1, 30);
        Assert.Equal(new DateOnly(2023, 2, 28), Summary().Installments[1].Due);
        Assert.Equal(new DateOnly(2023, 3, 30), Summary().Installments[2].Due);
        debt.LoanTermMonths = 600;
        Assert.Equal(600, Summary().Installments.Count);
    }

    [Fact]
    public void SnapshotAndScheduleAreIndependent()
    {
        var debt = new Debt { MonthlyPayment = 33.33m, LoanTermMonths = 3,
            FirstDueDate = new(2024, 1, 31), ConfirmedBalance = 40, BalanceAsOf = Today.AddDays(-1) };
        PaymentEntry Entry(int n, string kind, decimal amount, int offset = 0) =>
            new() { Sequence = n, Kind = kind, Amount = amount, Date = Today.AddDays(offset) };
        var result = PaymentLedger.Calculate(debt, [
            Entry(1, "payment", 10, -2), Entry(2, "payment", 20, -1), Entry(3, "payment", 69.98m),
            Entry(4, "fee", 5), Entry(5, "waiver", 2), Entry(6, "increase", 1),
            Entry(7, "decrease", 3), Entry(8, "fee", 50, -1)], Today);
        Assert.Equal(99.98m, result.Paid);
        Assert.Equal(40m, result.ConfirmedBalance);
        Assert.Equal(28.98m, result.Excess);
        Assert.Equal(0m, result.EstimatedBalance);
        Assert.Null(result.SettledOn);
        Assert.False(result.Installments[0].Overdue);
        Assert.Equal(.01m, result.Installments[^1].Remaining);
    }

    private static PaymentRequest Request(int revision, decimal? amount, string kind = "payment",
        int? replaces = null, DateOnly? due = null, DateOnly? date = null) => new()
    {
        RequestId = Guid.NewGuid(), Revision = revision, Amount = amount, Kind = kind,
        Replaces = replaces, InstallmentDue = due, Date = date ?? Today
    };

    [Fact]
    public async Task RepeatedPaymentNeedsConfirmationForTheCurrentDebtAndRevision()
    {
        await using var factory = Factory("duplicate_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA duplicate_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();
        async Task<string> Create() =>
            (await client.PostAsJsonAsync(Path, Valid())).EnsureSuccessStatusCode().Headers.Location + "/payments";
        var url = await Create();
        Task<HttpResponseMessage> Post(PaymentRequest entry) => client.PostAsJsonAsync(url, entry);
        async Task Save(PaymentRequest entry) => (await Post(entry)).EnsureSuccessStatusCode();
        await Save(Request(0, 10));
        (await client.PostAsJsonAsync(await Create(), Request(0, 10))).EnsureSuccessStatusCode();
        await Save(Request(1, 10, date: Today.AddDays(-1)));
        await Save(Request(2, 10, "fee"));
        await Save(Request(3, 10, replaces: 1));
        var repeat = Request(4, 10.00m);
        var warning = await Post(repeat);
        Assert.Equal(HttpStatusCode.Conflict, warning.StatusCode);
        Assert.Equal(4, (await warning.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>())
            .GetProperty("duplicateSequence").GetInt32());
        Assert.Equal(4, (await client.GetFromJsonAsync<PaymentSummary>(url))!.Revision);
        PaymentRequest Confirm(Guid id, int match) => new()
        {
            RequestId = id, Revision = 4, Amount = 10, Date = Today, Kind = "payment",
            ConfirmDuplicateOf = match
        };
        Assert.Equal(HttpStatusCode.Conflict, (await Post(Confirm(repeat.RequestId, 1))).StatusCode);
        var accepted = Confirm(repeat.RequestId, 4);
        var race = await Task.WhenAll(Post(accepted), Post(Confirm(Guid.NewGuid(), 4)));
        Assert.Single(race, r => r.IsSuccessStatusCode);
        Assert.Single(race, r => r.StatusCode == HttpStatusCode.Conflict);
        await Save(Request(5, null, "undo", 5));
        await Save(Request(6, null, "undo", 4));
        await Save(Request(7, 10));
        Assert.Equal(20m, (await client.GetFromJsonAsync<PaymentSummary>(url))!.Paid);
    }

    [Fact]
    public async Task PaymentHistoryIsAtomicAndRetrySafe()
    {
        await using var factory = Factory("payment_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        // Isolate this test from the existing migration lifecycle test.
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA payment_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();
        var input = Valid();
        input["firstDueDate"] = "2024-01-31";
        var created = await client.PostAsJsonAsync(Path, input);
        var debtUrl = created.Headers.Location!;
        var url = debtUrl + "/payments";
        Task<HttpResponseMessage> Post(PaymentRequest r) => client.PostAsJsonAsync(url, r);
        async Task<PaymentSummary> Get() => (await client.GetFromJsonAsync<PaymentSummary>(url))!;
        async Task<PaymentSummary> Save(PaymentRequest r) =>
            (await (await Post(r)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<PaymentSummary>())!;
        async Task Conflict(PaymentRequest r) => Assert.Equal(HttpStatusCode.Conflict, (await Post(r)).StatusCode);
        var missing = $"{Path}/{Guid.NewGuid()}/payments";
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(missing)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync(missing, Request(0, 1))).StatusCode);
        Assert.Empty((await Get()).History);
        foreach (var invalid in new[] {
            Request(0, 0), Request(0, -1), Request(0, 1.001m), Request(0, 1000000000),
            Request(0, null), Request(0, 1, "invalid"), Request(0, 1, "settlement"),
            Request(0, null, "undo"), Request(0, 1, "fee", due: Today),
            Request(0, 1, date: Today.AddDays(1)), Request(0, 1, date: DateOnly.MinValue),
            new PaymentRequest { Revision = 0, RequestId = Guid.Empty, Date = Today, Kind = "payment", Amount = 1 }
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(invalid)).StatusCode);

        var partial = Request(0, 10);
        var retries = await Task.WhenAll(Post(partial), Post(partial));
        Assert.All(retries, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        var saved = await Get();
        Assert.Single(saved.History);
        Assert.Equal(89.99m, saved.EstimatedBalance);
        Assert.Equal(23.33m, saved.Installments[0].Remaining);
        await Conflict(new PaymentRequest { RequestId = partial.RequestId, Revision = 0,
            Date = Today, Kind = "payment", Amount = 11 });
        await Conflict(new PaymentRequest { RequestId = partial.RequestId, Revision = 0,
            Date = Today, Kind = "payment", Amount = 10, Replaces = 1 });
        await Conflict(Request(1, 33.33m, due: Today));
        await Conflict(Request(1, 1, due: new(2024, 1, 31)));
        await Conflict(Request(1, 33.33m, due: new(2024, 1, 31)));
        PaymentRequest Tick() => Request(1, 23.33m, due: new(2024, 1, 31));
        var race = await Task.WhenAll(Post(Tick()), Post(Tick()));
        Assert.Single(race, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(race, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(33.33m, (await Get()).Paid);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync(debtUrl)).StatusCode);
        await Conflict(Request(2, 1, "fee", 1));
        var corrected = await Save(Request(2, 100, replaces: 1));
        Assert.False(corrected.History[0].Active);
        Assert.Equal(123.33m, corrected.Paid);
        Assert.Equal(23.34m, corrected.Excess);
        Assert.Null(corrected.SettledOn);
        await Conflict(Request(3, null, "undo", 1));
        await Conflict(Request(3, 1, due: Today));
        var undone = await Save(Request(3, null, "undo", 3));
        Assert.Equal(23.33m, undone.Paid);
        Assert.Equal(10m, undone.Installments[0].Remaining);
        await Conflict(Request(4, null, "settlement", date: Today.AddDays(-1)));
        Assert.Equal(Today, (await Save(Request(4, null, "settlement"))).SettledOn);
        await Conflict(Request(5, 1));
        await Conflict(Request(5, null, "undo", 99));
        await Conflict(Request(5, null, "undo", 2));
        Assert.Null((await Save(Request(5, null, "undo", 5))).SettledOn);
        Assert.Equal(6, (await Save(partial)).Revision);

        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "PaymentEntries" ADD CONSTRAINT test_failure CHECK ("Amount" <> 77)
            """);
        var failed = await Post(Request(6, 77));
        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.DoesNotContain("test_failure", await failed.Content.ReadAsStringAsync());
        Assert.Equal(6, (await Get()).Revision);
        Assert.Equal(77.66m, (await Save(Request(6, 1, "fee"))).EstimatedBalance);
        input["firstDueDate"] = "2024-02-29";
        input["confirmedBalance"] = 12;
        input["balanceAsOf"] = "2024-02-29";
        (await client.PutAsJsonAsync(debtUrl, input)).EnsureSuccessStatusCode();
        var revised = await Get();
        Assert.Equal(12m, revised.EstimatedBalance);
        Assert.Equal(Today, revised.Installments[0].Due);
        Assert.Equal(10m, revised.Installments[0].Remaining);
        await Conflict(Request(7, 10, due: new(2024, 1, 31)));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""UPDATE "PaymentEntries" SET "Amount" = 0 WHERE "Sequence" = 1"""));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""
                UPDATE "PaymentEntries" SET "RequestId" =
                (SELECT "RequestId" FROM "PaymentEntries" WHERE "Sequence" = 1)
                WHERE "Sequence" = 2
                """));
    }
}
