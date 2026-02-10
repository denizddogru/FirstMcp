# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

This is a **Database Explorer MCP Server** — a .NET 10 console application that implements the Model Context Protocol (MCP) over Stdio transport. It connects to a PostgreSQL database and exposes tools for listing tables, describing schemas, and running read-only queries. MCP clients (Claude Desktop, MCP Inspector, etc.) spawn this server as a subprocess and invoke its tools.

## Build & Run Commands

```bash
# Build
dotnet build McpPgProject.slnx

# Start PostgreSQL (required before running the server)
docker compose up -d

# Run the MCP server (listens on stdio — not interactive)
dotnet run --project DbExplorerMcp

# Test with MCP Inspector (opens web UI to invoke tools)
npx @modelcontextprotocol/inspector dotnet run --project DbExplorerMcp
```

There are no tests currently. The solution uses the `.slnx` format (XML-based, .NET 10 default).

## Architecture

**This is an MCP Server, not a client.** The application uses the .NET Generic Host (`Host.CreateApplicationBuilder`) to wire up:

1. **MCP Server + Stdio Transport** — `AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly()` in `Program.cs`. The SDK auto-discovers tool classes via `[McpServerToolType]` attribute.
2. **NpgsqlDataSource singleton** — registered in DI, injected into tool methods automatically. The SDK distinguishes DI-injected parameters from tool input parameters.
3. **Tool definitions** — all in `DbExplorerMcp/Tools/DatabaseTools.cs` as static methods with `[McpServerTool]` and `[Description]` attributes.

### MCP Tools Exposed

| Tool | Input | SQL Source |
|------|-------|-----------|
| `list_tables` | (none) | `information_schema.tables` |
| `describe_table` | `table_name` | `information_schema.columns` (parameterized) |
| `read_query` | `query` | Raw SQL — validated to be SELECT/WITH/EXPLAIN only |

## Critical Constraints

- **Never write to stdout** in tool code or anywhere else — stdout is the JSON-RPC channel. All logging is routed to stderr via `LogToStandardErrorThreshold = LogLevel.Trace`. Use return values from tool methods, never `Console.WriteLine`.
- **`read_query` is read-only by design** — it rejects INSERT/UPDATE/DELETE/DROP/ALTER/TRUNCATE/CREATE and requires SELECT/WITH/EXPLAIN prefix. This is a client-side guard, not a security boundary.
- **`describe_table` uses parameterized queries** (`@tableName`) to prevent SQL injection. Maintain this pattern for any new tools that accept user-supplied identifiers.
- **Connection string** defaults to `Host=localhost;Port=5433;Database=mcpdb;Username=mcpuser;Password=mcppassword`, overridable via `DB_CONNECTION_STRING` environment variable. Port 5433 is used to avoid conflict with local PostgreSQL on 5432.

## Infrastructure

- `docker-compose.yml` — PostgreSQL 16-alpine on port 5433 (mapped from container's 5432)
- `init.sql` — auto-seeded on first container init (mounted to `/docker-entrypoint-initdb.d/`), creates `products` table with sample rows
- If the `pgdata` volume already exists with data, `init.sql` won't re-run. Use `docker compose down -v && docker compose up -d` to reset.

## Dependencies

| Package | Purpose |
|---------|---------|
| `ModelContextProtocol` (0.8.0-preview.1) | MCP SDK — server, transport, tool attributes (prerelease) |
| `Microsoft.Extensions.Hosting` | Generic Host, DI, logging |
| `Npgsql` | PostgreSQL ADO.NET provider |

## Additional Documentation

- [`bilgi.md`](bilgi.md) — MCP nedir, nasil calisir, bu projede ne yapilmali (Turkce rehber). MCP lifecycle, yeni arac ekleme, sik karsilasilan sorunlar ve kavram sozlugu icerir.
