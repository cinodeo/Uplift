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
    public void SnowballUsesTheLedgerAndKeepsUrgentObligationsSeparate()
    {
        var small = Loan();
        small.FirstDueDate = Today.AddDays(8);
        var large = Loan();
        large.FirstDueDate = Today.AddDays(-1);
        var unknown = new Debt();
        var zero = Loan();
        zero.ConfirmedBalance = 0;
        zero.BalanceAsOf = Today;
        var settled = Loan();
        var upcoming = Loan();
        upcoming.FirstDueDate = Today.AddDays(7);
        upcoming.ConfirmedBalance = 60;
        upcoming.BalanceAsOf = Today;
        Debt[] loans = [unknown, large, small, settled, zero, upcoming];
        var entries = new List<PaymentEntry> {
            Activity(small, 1, "payment", 99.99m),
            Activity(settled, 1, "settlement"),
            Activity(upcoming, 1, "payment", 10)
        };
        RepaymentPath PathNow() => DashboardService.Calculate(loans, entries, Today).Path;
        var path = PathNow();
        Assert.False(path.Manual);
        Assert.Equal(new[] { small.Id, upcoming.Id, large.Id }, path.Order);
        Assert.Equal(new[] { unknown.Id, zero.Id }, path.Review);
        Assert.Equal(new[] { large.Id, zero.Id, upcoming.Id }, path.Urgent);
        entries.Add(Activity(large, 1, "payment", 80));
        Assert.Equal(new[] { small.Id, large.Id, upcoming.Id }, PathNow().Order);
        entries.Add(Activity(small, 2, "fee", 70));
        Assert.Equal(new[] { large.Id, upcoming.Id, small.Id }, PathNow().Order);
        entries.Add(Activity(large, 2, "undo", replaces: 1));
        Assert.Equal(new[] { upcoming.Id, small.Id, large.Id }, PathNow().Order);
    }

    [Fact]
    public void EqualBalancesUseCreationThenIdEvenWithTheSameCreditor()
    {
        var loans = new[] { Loan(), Loan(), Loan() };
        for (var i = 0; i < loans.Length; i++)
        {
            loans[i].CreatedAt = DateTime.UnixEpoch.AddDays(i == 0 ? 1 : 0);
            loans[i].Id = new Guid(i + 1, 0, 0, new byte[8]);
        }
        var expected = new[] { loans[1].Id, loans[2].Id, loans[0].Id };
        Assert.Equal(expected, DashboardService.Calculate(loans, [], Today).Path.Order);
        Assert.Equal(expected, DashboardService.Calculate(loans.Reverse().ToArray(), [], Today).Path.Order);
        Assert.Empty(DashboardService.Calculate([], [], Today).Path.Order);
    }

    [Fact]
    public async Task ManualPriorityPersistsAndCanBeResetWithoutRestrictingPayments()
    {
        await using var factory = Factory("path_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA path_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();
        async Task<Guid> Create(decimal amount)
        {
            var input = Valid();
            input["monthlyPayment"] = amount;
            var created = await client.PostAsJsonAsync(Path, input);
            return (await created.Content.ReadFromJsonAsync<DebtResponse>())!.Id;
        }
        async Task<RepaymentPath> Read() =>
            (await client.GetFromJsonAsync<DashboardResponse>("/api/dashboard"))!.Path;
        const string endpoint = "/api/dashboard/path";
        async Task<HttpStatusCode> Save(RepaymentPath current, params Guid[] order) =>
            (await client.PutAsJsonAsync(endpoint, new {
                expectedManual = current.Manual, expectedOrder = current.Order, order
            })).StatusCode;

        var a = await Create(10);
        var b = await Create(20);
        var c = await Create(30);
        var initial = await Read();
        Assert.Equal(new[] { a, b, c }, initial.Order);
        Assert.Equal(HttpStatusCode.BadRequest, await Save(initial, b, b, a));
        Assert.Equal(HttpStatusCode.BadRequest, await Save(initial, Guid.Empty, b, c));
        Assert.Equal(HttpStatusCode.BadRequest, await Save(initial, a, b));
        Assert.Equal(HttpStatusCode.BadRequest, await Save(initial, a, b, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync(endpoint, new { expectedManual = false, expectedOrder = initial.Order })).StatusCode);

        var concurrent = await Task.WhenAll(Save(initial, b, a, c), Save(initial, c, a, b));
        Assert.Single(concurrent, code => code == HttpStatusCode.NoContent);
        Assert.Single(concurrent, code => code == HttpStatusCode.Conflict);
        var custom = await Read();
        Assert.True(custom.Manual);
        Assert.Equal(concurrent[0] == HttpStatusCode.NoContent ? new[] { b, a, c } : new[] { c, a, b },
            custom.Order);
        Assert.Equal(HttpStatusCode.NoContent, await Save(custom, c, a, b));
        var beforePayment = await Read();
        Assert.Equal(new[] { c, a, b }, beforePayment.Order);
        (await client.PostAsJsonAsync($"{Path}/{b}/payments", Request(0, 59))).EnsureSuccessStatusCode();
        Assert.Equal(beforePayment.Order, (await Read()).Order);
        var d = await Create(1);
        var added = await Read();
        Assert.Equal(new[] { c, a, b, d }, added.Order);
        Assert.Equal(HttpStatusCode.Conflict, await Save(beforePayment));
        Assert.Equal(HttpStatusCode.NoContent, await Save(added));
        var reset = await Read();
        Assert.False(reset.Manual);
        Assert.Equal(new[] { b, d, a, c }, reset.Order);
        (await client.PostAsJsonAsync($"{Path}/{a}/payments", Request(0, null, "settlement")))
            .EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, await Save(reset, c, b, d, a));
        Assert.Equal(new[] { b, d, c }, (await Read()).Order);

        await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""UPDATE "Debts" SET "PathPriority" = 0"""));
        await db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "Debts" ADD CONSTRAINT fail_priority CHECK ("PathPriority" <> 2)
            """);
        Assert.Equal(HttpStatusCode.InternalServerError, await Save(await Read(), c, d, b));
        Assert.False((await Read()).Manual);
        Assert.All(await db.Debts.AsNoTracking().ToListAsync(), debt => Assert.Null(debt.PathPriority));
    }
}
