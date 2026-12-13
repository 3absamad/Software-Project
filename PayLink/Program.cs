using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PayLink.Data;
using PayLink.Modules;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("DefaultConnection");
var passwordFile = builder.Configuration["PayLink:SqlPasswordFile"];
if (!string.IsNullOrWhiteSpace(passwordFile))
{
    if (string.IsNullOrWhiteSpace(connection))
    {
        throw new InvalidOperationException("DefaultConnection is required with a SQL password file.");
    }

    var password = File.ReadAllText(passwordFile).TrimEnd('\r', '\n');
    if (string.IsNullOrWhiteSpace(password))
    {
        throw new InvalidOperationException("The configured SQL password file is empty.");
    }

    connection = new SqlConnectionStringBuilder(connection) { Password = password }.ConnectionString;
}

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDbContext<PayLinkDbContext>(options => options.UseSqlServer(connection));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();
builder.Services.AddAccounts(builder.Configuration);
builder.Services.AddCheckout(builder.Configuration);
builder.Services.AddBillers(builder.Configuration);
builder.Services.AddMessaging(builder.Configuration);

var app = builder.Build();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "up" }));
app.MapGet("/ready", async Task<IResult> (CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(connection))
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    try
    {
        // This starter probes the SQL Server instance before the first migration exists.
        var probe = new SqlConnectionStringBuilder(connection) { InitialCatalog = "master", ConnectTimeout = 3 };
        await using var sql = new SqlConnection(probe.ConnectionString);
        await sql.OpenAsync(ct);
        await using var command = sql.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(ct);
        return Results.Ok(new { sqlServer = "ready" });
    }
    catch (Exception ex) when (ex is SqlException or InvalidOperationException or ArgumentException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});
app.Run();

public partial class Program { }
