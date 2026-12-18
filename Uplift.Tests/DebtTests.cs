using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Uplift.API.Data;
using Uplift.API.DTOs;
using Uplift.API.Services;

public partial class DebtTests
{
    private const string Path = "/api/debts";
    private static JsonObject Valid() => new()
    {
        ["creditorName"] = "  Sage  ", ["principalAmount"] = 90,
        ["interestRate"] = 0, ["monthlyPayment"] = 33.33m, ["loanTermMonths"] = 3,
        ["totalPayable"] = 777
    };

    [Fact]
    public void EqualInstallments()
    {
        Assert.Equal(99.99m, DebtService.ScheduledTotal(33.33m, 3));
        Assert.Equal(599999999400m, DebtService.ScheduledTotal(999999999, 600));
        Assert.Equal(.01m, DebtService.ScheduledTotal(.01m, 1));
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2024, 2, 28, 16, 0, 0, TimeSpan.Zero);
    }

    private static WebApplicationFactory<Program> Factory(string schema = "public") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            var connection = Environment.GetEnvironmentVariable("UPLIFT_TEST_DB");
            Assert.StartsWith("Host=127.0.0.1;Port=", connection);
            Assert.Contains(";Database=uplift_test;", connection);
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection + ";Search Path=" + schema);
            builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(new Clock()));
        });

    [Theory]
    [InlineData("creditorName", "\"  \"")]
    [InlineData("creditorName", "\"a\\u0000b\"")]
    [InlineData("principalAmount", "0")]
    [InlineData("principalAmount", "1000000000")]
    [InlineData("principalAmount", "1.001")]
    [InlineData("interestRate", "-1")]
    [InlineData("interestRate", "10000")]
    [InlineData("interestRate", "0.00001")]
    [InlineData("interestPeriod", "\"weekly\"")]
    [InlineData("monthlyPayment", "0")]
    [InlineData("monthlyPayment", "0.015")]
    [InlineData("loanTermMonths", "0")]
    [InlineData("loanTermMonths", "601")]
    [InlineData("firstDueDate", "\"2023-02-29\"")]
    [InlineData("firstDueDate", "\"9999-12-31\"")]
    [InlineData("firstDueDate", "\"0001-01-01\"")]
    [InlineData("balanceAsOf", "\"2024-02-29\"")]
    [InlineData("confirmedBalance", "0")]
    [InlineData("confirmedBalance", "-1")]
    [InlineData("interestRate", null)]
    public async Task InvalidRequest(string field, string? json)
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        var body = Valid();
        if (json is null) body.Remove(field);
        else body[field] = JsonNode.Parse(json);
        var result = await client.PostAsJsonAsync(Path, body);
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        Assert.Equal("application/problem+json", result.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task MigrationAndLifecycle()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO "Debts" VALUES (gen_random_uuid(),'Legacy',10,1,12,6,2,'2024-01-01',now())
            """);
        await db.Database.MigrateAsync();
        async Task<DebtResponse[]> List() => (await client.GetFromJsonAsync<DebtResponse[]>(Path))!;
        var legacy = Assert.Single(await List());
        Assert.Equal("unknown", legacy.InterestPeriod);
        Assert.Null(legacy.FirstDueDate);
        Assert.Equal(new DateOnly(2024,1,1), legacy.LegacyDueDate);
        await client.DeleteAsync($"{Path}/{legacy.Id}");
        Assert.Empty(await List());
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("http://external.invalid/api/debts")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(Path + "/bad")).StatusCode);

        var body = Valid();
        var created = await client.PostAsJsonAsync(Path, body);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var url = created.Headers.Location!;
        var first = await client.GetFromJsonAsync<DebtResponse>(url);
        Assert.Equal("Sage", first!.CreditorName);
        Assert.Equal(99.99m, first.TotalPayable);
        Assert.Null(first.ConfirmedBalance);
        (await client.PostAsJsonAsync(Path, body)).EnsureSuccessStatusCode();
        Assert.Equal(2, (await List()).Length);
        Assert.Equal(first, (await List())[0]);

        body["interestRate"] = 9999;
        body["interestPeriod"] = "annual";
        body["monthlyPayment"] = 999999999;
        body["principalAmount"] = 999999999;
        body["loanTermMonths"] = 600;
        body["firstDueDate"] = "2024-02-29";
        body["confirmedBalance"] = 0;
        body["balanceAsOf"] = "2024-03-01";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(url, body)).StatusCode);
        body["balanceAsOf"] = "2024-02-29";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(url, body)).StatusCode);
        var saved = await client.GetFromJsonAsync<DebtResponse>(url);
        Assert.Equal(599999999400m, saved!.TotalPayable);
        Assert.Equal(0m, saved.ConfirmedBalance);
        Assert.Equal("annual", saved.InterestPeriod);
        Assert.Equal(new DateOnly(2024,2,29), saved.FirstDueDate);

        await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            db.Database.ExecuteSqlRawAsync("""UPDATE "Debts" SET "ConfirmedBalance" = -1"""));
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE history (debt uuid REFERENCES "Debts" ("Id") ON DELETE RESTRICT);
            ALTER TABLE "Debts" ADD CHECK ("CreditorName" <> 'Rejected');
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO history VALUES ({first.Id})");
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync(url)).StatusCode);
        body["creditorName"] = "Rejected";
        var failure = await client.PutAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.InternalServerError, failure.StatusCode);
        Assert.DoesNotContain("Postgres", await failure.Content.ReadAsStringAsync());
        Assert.Equal(saved, await client.GetFromJsonAsync<DebtResponse>(url));
        await db.Database.ExecuteSqlRawAsync("DELETE FROM history");
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(url, body)).StatusCode);
    }
}
