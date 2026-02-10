# Database Explorer MCP Server — Learnings

## What This Project Does
A .NET 10 console application acting as an MCP Server over Stdio transport. It connects to PostgreSQL and exposes three database exploration tools that any MCP client (Claude Desktop, MCP Inspector, etc.) can invoke.

**Tools exposed:**
- `list_tables` — enumerate all tables in the public schema
- `describe_table` — show column names, types, nullability, defaults for a table
- `read_query` — execute a read-only SELECT query and return formatted results

---

## Key Architecture Decisions

### 1. MCP Server Setup Pattern (.NET Generic Host)
```
Host.CreateApplicationBuilder(args)
  .AddMcpServer(options => { ... })
  .WithStdioServerTransport()
  .WithToolsFromAssembly()
```
- The Generic Host handles lifetime, DI, logging, and graceful shutdown.
- `WithStdioServerTransport()` connects the server to stdin/stdout for JSON-RPC.
- `WithToolsFromAssembly()` auto-discovers classes marked with `[McpServerToolType]`.

### 2. Critical Rule: Logging to stderr Only
**ALL logging MUST go to stderr.** Stdout is the JSON-RPC channel — any stray output there corrupts the protocol and the client will disconnect.

```csharp
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});
```

Never use `Console.WriteLine` in tool code. Return strings from tool methods instead.

### 3. Tool Definition Pattern
- Class-level: `[McpServerToolType]` marks the class as containing tools
- Method-level: `[McpServerTool(Name = "...")]` exposes the method as a tool
- Parameter descriptions: `[Description("...")]` from `System.ComponentModel`
- DI injection: The SDK auto-distinguishes DI-registered services (like `NpgsqlDataSource`) from tool input parameters. DI params are resolved from the container; the rest become the tool's JSON schema.

### 4. NpgsqlDataSource as Singleton
- `NpgsqlDataSource` is thread-safe and manages its own connection pool internally
- Register once with `builder.Services.AddSingleton(NpgsqlDataSource.Create(connStr))`
- Use `db.CreateCommand(sql)` to create commands — no need to manually open/close connections

### 5. Read-Only Query Safety
Two-layer validation:
1. **Blocklist**: Reject queries starting with INSERT, UPDATE, DELETE, DROP, ALTER, TRUNCATE, CREATE, etc.
2. **Allowlist**: Require the query to start with SELECT, WITH (CTEs), or EXPLAIN

For production, also configure the PostgreSQL role with SELECT-only privileges or use `SET default_transaction_read_only = on`.

### 6. SQL Injection Prevention
The `describe_table` tool uses parameterized queries (`@tableName`) to prevent SQL injection through user-supplied table names. The `read_query` tool executes raw SQL by design (it's an exploration tool), but restricts to read-only operations.

---

## NuGet Packages
| Package | Purpose |
|---------|---------|
| `ModelContextProtocol` (prerelease) | Official C# MCP SDK — server, client, transport, tool attributes |
| `Microsoft.Extensions.Hosting` | Generic Host, DI container, logging infrastructure |
| `Npgsql` | ADO.NET data provider for PostgreSQL |

---

## How to Run & Test

### Start the database
```bash
docker compose up -d
```

### Run the server (stdio mode)
```bash
dotnet run --project DbExplorerMcp
```

### Test with MCP Inspector
```bash
npx @modelcontextprotocol/inspector dotnet run --project DbExplorerMcp
```
Opens a web UI to browse and invoke tools interactively.

### Configure for Claude Desktop
Add to `%APPDATA%\Claude\claude_desktop_config.json`:
```json
{
  "mcpServers": {
    "db-explorer": {
      "command": "dotnet",
      "args": ["run", "--project", "C:\\path\\to\\DbExplorerMcp\\DbExplorerMcp.csproj"]
    }
  }
}
```

---

## Common Pitfalls
1. **Stdout pollution** — Any logging or Console.Write to stdout breaks the JSON-RPC channel. Always route to stderr.
2. **Missing parameterized queries** — User-supplied table names must use `@param` syntax, not string interpolation.
3. **Package is prerelease** — `ModelContextProtocol` API may change between versions. Pin the version.
4. **Forgetting to register NpgsqlDataSource** — Tool methods that inject it will fail silently if it's not in the DI container.
5. **.slnx format** — .NET 10 creates `.slnx` (XML-based) instead of `.sln` by default. Both work with `dotnet build`.

---

## The Full MCP Lifecycle (What We Learned)
1. **Server starts** → waits on stdin for JSON-RPC messages
2. **Client connects** → sends `initialize` request, server responds with capabilities (tools list)
3. **Client calls `tools/list`** → server returns the 3 registered tools with their JSON schemas
4. **Client calls `tools/call`** → server executes the tool method, returns the result as text content
5. **Client disconnects** → server shuts down gracefully via the Generic Host
