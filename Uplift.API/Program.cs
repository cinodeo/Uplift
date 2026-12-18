using Microsoft.EntityFrameworkCore;
using Uplift.API.Data;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers().AddJsonOptions(options =>
    options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<Uplift.API.Services.DebtService>();
builder.Services.AddScoped<Uplift.API.Services.PaymentService>();
builder.Services.AddScoped<Uplift.API.Services.DashboardService>();
builder.Services.AddScoped<Uplift.API.Services.GardenShop>();
builder.Services.AddScoped<Uplift.API.Services.PathService>();
builder.Services.AddProblemDetails();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddDbContext<UpliftDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )
);
var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var error = context.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
    var status = error switch
    {
        DbUpdateConcurrencyException => 409,
        DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23503" } } => 409,
        _ => 500
    };
    await Results.Problem(statusCode: status).ExecuteAsync(context);
}));
app.Use(async (context, next) =>
{
    if (!app.Environment.IsDevelopment() ||
        context.Connection.RemoteIpAddress is { } ip && !System.Net.IPAddress.IsLoopback(ip) ||
        context.Request.Host.Host is not ("localhost" or "127.0.0.1" or "[::1]"))
    {
        context.Response.StatusCode = 403;
        return;
    }
    await next();
});
if (app.Configuration["ASPNETCORE_HTTPS_PORT"] is not null) app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
public partial class Program { }
