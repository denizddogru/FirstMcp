using DbExplorerMcp.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

var connectionString = Environment.GetEnvironmentVariable("DB_CONNECTION_STRING")
    ?? "Host=localhost;Port=5433;Database=mcpdb;Username=mcpuser;Password=mcppassword";

// ── CLI modlari: --migrate, --seed ──
if (args.Contains("--migrate") || args.Contains("--seed"))
{
    var services = new ServiceCollection();
    services.AddDbContext<ZooDbContext>(opt => opt.UseNpgsql(connectionString));
    await using var sp = services.BuildServiceProvider();
    var db = sp.GetRequiredService<ZooDbContext>();

    if (args.Contains("--migrate"))
    {
        Console.WriteLine("Migration uygulanıyor...");
        await db.Database.MigrateAsync();
        Console.WriteLine("Migration tamamlandi.");
    }

    if (args.Contains("--seed"))
    {
        Console.WriteLine("Seed verisi ekleniyor...");
        await db.Database.MigrateAsync(); // seed oncesi migration garanti
        await ZooSeeder.SeedAsync(db);
        Console.WriteLine("Seed tamamlandi.");
    }

    return;
}

// ── Normal mod: MCP Server ──
var builder = Host.CreateApplicationBuilder(args);

// Route ALL logging to stderr — stdout is reserved for MCP JSON-RPC messages
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

// Register the MCP server with Stdio transport and auto-discover tools
builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new()
        {
            Name = "db-explorer",
            Version = "1.0.0"
        };
    })
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

// NpgsqlDataSource for MCP tools (raw SQL)
builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));

// ZooDbContext for EF Core (migration tool support)
builder.Services.AddDbContext<ZooDbContext>(opt => opt.UseNpgsql(connectionString));

await builder.Build().RunAsync();
