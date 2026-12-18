using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Uplift.API.Data;
using Uplift.API.DTOs;

public partial class DebtTests
{
    [Fact]
    public async Task RenameChangesOnlyOneCreditorLabelAndPreservesPaymentHistory()
    {
        await using var factory = Factory("tracker_tests");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpliftDbContext>();
        Assert.Equal("uplift_test", db.Database.GetDbConnection().Database);
        await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA tracker_tests");
        await db.Database.MigrateAsync();
        using var client = factory.CreateClient();

        async Task<DebtResponse> Create()
        {
            var response = await client.PostAsJsonAsync(Path, Valid());
            return (await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<DebtResponse>())!;
        }
        var first = await Create();
        var second = await Create();
        var url = $"{Path}/{first.Id}";
        (await client.PostAsJsonAsync(url + "/payments", Request(0, 12))).EnsureSuccessStatusCode();
        async Task<HttpStatusCode> Rename(string? name) =>
            (await client.PutAsJsonAsync(url + "/creditor", new { creditorName = name, monthlyPayment = 1 })).StatusCode;

        foreach (var invalid in new[] { null, "  ", "test\n", new string('x', 201) })
            Assert.Equal(HttpStatusCode.BadRequest, await Rename(invalid));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync(Path + "/bad/creditor", Valid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"{Path}/{Guid.NewGuid()}/creditor", Valid())).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, await Rename(new string('x', 200)));
        Assert.Equal(HttpStatusCode.NoContent, await Rename("  Clover  "));
        Assert.Equal(first with { CreditorName = "Clover" }, await client.GetFromJsonAsync<DebtResponse>(url));
        Assert.Equal(second, await client.GetFromJsonAsync<DebtResponse>($"{Path}/{second.Id}"));
        var view = await client.GetFromJsonAsync<DashboardResponse>("/api/dashboard");
        Assert.Equal(12m, view!.TotalPaid);
        Assert.Equal("Clover", Assert.Single(view.Recent).CreditorName);
        Assert.Equal("Clover", Assert.Single(view.Garden.Flowers).CreditorName);
    }
}
