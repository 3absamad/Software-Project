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

if (builder.Configuration.GetValue<bool>("PayLink:ProvisionOnly"))
{
    await RuntimeSql.ProvisionAsync(connection ?? throw new InvalidOperationException("Missing SQL connection."),
        builder.Configuration["PayLink:RuntimePasswordFile"] ?? throw new InvalidOperationException("Missing runtime password path."));
    return;
}

builder.Services.AddControllersWithViews()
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
// Run migrations once, before hosted services start. Never create an ad-hoc schema.
var migrated = false;
if (builder.Configuration.GetValue<bool>("PayLink:VerifyRuntime"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await RuntimeSql.VerifyAsync(scope.ServiceProvider.GetRequiredService<PayLinkDbContext>(),
        connection ?? throw new InvalidOperationException("Missing SQL connection."));
    migrated = true;
}
else if (builder.Configuration.GetValue<bool>("PayLink:ApplyMigrations"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<PayLinkDbContext>();
    if (db.Database.GetMigrations().Any())
    {
        await db.Database.MigrateAsync();
        migrated = true;
    }
    else if (builder.Configuration.GetValue<bool>("PayLink:Outbox:Enabled"))
    {
        throw new InvalidOperationException("Merge the shared migrations before enabling the outbox.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseAuthentication();
// While the Accounts module is absent, protected routes must fail closed.
var schemes = app.Services.GetRequiredService<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>();
if (!(await schemes.GetAllSchemesAsync()).Any())
{
    app.Use(async (context, next) =>
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>() is not null)
        {
            await Results.Problem(statusCode: 503, title: "Authentication is unavailable.").ExecuteAsync(context);
            return;
        }
        await next();
    });
}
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
        var probe = new SqlConnectionStringBuilder(connection) { InitialCatalog = migrated ? new SqlConnectionStringBuilder(connection).InitialCatalog : "master", ConnectTimeout = 3 };
        await using var sql = new SqlConnection(probe.ConnectionString);
        await sql.OpenAsync(ct);
        await using var command = sql.CreateCommand();
        command.CommandText = migrated
            ? "SELECT TOP (0) Id FROM event_outbox; SELECT TOP (0) Id FROM notification_deliveries; SELECT TOP (0) Id FROM reconciliation_batches"
            : "SELECT 1";
        await command.ExecuteScalarAsync(ct);
        return Results.Ok(new { sqlServer = "ready", migrated });
    }
    catch (Exception ex) when (ex is SqlException or InvalidOperationException or ArgumentException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});
app.Run();

public partial class Program { }
