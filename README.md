# Database Explorer MCP Server

A Model Context Protocol (MCP) server that enables AI assistants like Claude to explore and query PostgreSQL databases. Built with .NET 10 and featuring a Zoo-themed demo schema with Entity Framework Core.

## Overview

This MCP server exposes three primary tools for database interaction:

- **list_tables** - Lists all user tables in the public schema
- **describe_table** - Shows column definitions, types, and constraints for a specific table
- **read_query** - Executes read-only SQL queries (SELECT, WITH, EXPLAIN)

The server uses stdio transport, making it compatible with Claude Desktop, MCP Inspector, and other MCP clients.

## Features

- Read-only database access with built-in query validation
- Parameterized queries to prevent SQL injection
- Entity Framework Core integration for schema management
- Zoo-themed demo data with complex relationships:
  - Table-Per-Hierarchy (TPH) inheritance for Animals
  - One-to-One relationships (Animal to MedicalRecord)
  - One-to-Many relationships (Zoo to Enclosure to Animal)
  - Many-to-Many relationships (Animal to Keeper)
- CLI modes for database migration and seeding
- Full MCP protocol compliance with JSON-RPC over stdio

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- [Node.js](https://nodejs.org/) (optional, for MCP Inspector)

## Installation

### 1. Clone the Repository

```bash
git clone https://github.com/YOUR_USERNAME/mcp-db-explorer.git
cd mcp-db-explorer
```

### 2. Start PostgreSQL

```bash
docker compose up -d
```

This starts PostgreSQL 16 on port 5433 with the following credentials:
- Database: `mcpdb`
- Username: `mcpuser`
- Password: `mcppassword`

### 3. Run Migrations and Seed Data

```bash
# Apply database schema
dotnet run --project DbExplorerMcp -- --migrate

# Populate with sample Zoo data
dotnet run --project DbExplorerMcp -- --seed
```

### 4. Build the Project

```bash
dotnet build McpPgProject.slnx
```

## Usage

### Running as MCP Server

```bash
dotnet run --project DbExplorerMcp
```

The server listens on stdin/stdout for JSON-RPC messages. This mode is intended for use by MCP clients, not direct terminal interaction.

### Testing with MCP Inspector

```bash
npx @modelcontextprotocol/inspector dotnet run --project DbExplorerMcp
```

Opens a web interface at `http://localhost:6274` where you can:
- View available tools
- Test tool invocations
- Inspect JSON-RPC messages
- Debug server responses

### Connecting to Claude Desktop

Add the following to your Claude Desktop config file:

**Location:** `%APPDATA%\Claude\claude_desktop_config.json` (Windows) or `~/Library/Application Support/Claude/claude_desktop_config.json` (macOS)

```json
{
  "mcpServers": {
    "db-explorer": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "C:\\path\\to\\mcp-db-explorer\\DbExplorerMcp\\DbExplorerMcp.csproj"
      ]
    }
  }
}
```

Restart Claude Desktop. You can now ask Claude to query your database:

```
"List all tables in the database"
"Describe the Animals table"
"Show me all mammals in the zoo"
```

## Architecture

### Project Structure

```
FirstMcp/
├── DbExplorerMcp/
│   ├── Data/
│   │   ├── ZooDbContext.cs       # EF Core DbContext
│   │   └── ZooSeeder.cs          # Sample data generation
│   ├── Models/
│   │   ├── Animal.cs             # TPH inheritance (Mammal, Bird, Reptile)
│   │   ├── Zoo.cs
│   │   ├── Enclosure.cs
│   │   ├── MedicalRecord.cs
│   │   └── Keeper.cs
│   ├── Tools/
│   │   └── DatabaseTools.cs      # MCP tool definitions
│   ├── Migrations/               # EF Core migrations
│   └── Program.cs                # Application entry point
├── docker-compose.yml            # PostgreSQL container config
├── init.sql                      # Initial database setup
└── README.md
```

### MCP Tools

#### list_tables

Lists all user-defined tables in the `public` schema.

**Parameters:** None

**Returns:** Formatted list of table names

#### describe_table

Shows the schema of a specific table including columns, data types, nullability, and default values.

**Parameters:**
- `table_name` (string) - The name of the table to describe

**Returns:** Formatted table schema

#### read_query

Executes a read-only SQL query. Automatically validates and rejects write operations (INSERT, UPDATE, DELETE, DROP, etc.).

**Parameters:**
- `query` (string) - The SQL query to execute (must start with SELECT, WITH, or EXPLAIN)

**Returns:** Query results formatted as a table

### Database Schema

The demo database implements a Zoo management system:

- **Zoo** (1) → **Enclosure** (N) → **Animal** (N)
- **Animal** (abstract) → **Mammal** | **Bird** | **Reptile** (TPH inheritance)
- **Animal** (1) ↔ **MedicalRecord** (1) (one-to-one)
- **Animal** (N) ↔ **Keeper** (N) (many-to-many)

Sample data includes 10 animals, 5 enclosures, 4 keepers, and 10 medical records.

## Environment Variables

- `DB_CONNECTION_STRING` - Override the default PostgreSQL connection string

Example:
```bash
export DB_CONNECTION_STRING="Host=production.db;Port=5432;Database=mydb;Username=user;Password=pass"
dotnet run --project DbExplorerMcp
```

## Security Considerations

- The `read_query` tool rejects all write operations at the application level
- All queries use parameterized statements to prevent SQL injection
- Default credentials are for local development only
- For production use, implement:
  - Database user with read-only permissions
  - Connection string via environment variables
  - Network-level access controls
  - Query timeouts and rate limiting

## Development

### Adding New Tools

1. Open `DbExplorerMcp/Tools/DatabaseTools.cs`
2. Add a new static method with `[McpServerTool]` attribute:

```csharp
[McpServerTool(Name = "count_rows")]
[Description("Returns the number of rows in a table")]
public static async Task<string> CountRows(
    NpgsqlDataSource db,
    [Description("Table name")] string table_name)
{
    // Implementation
}
```

3. Rebuild and restart the server

### Running Tests

No automated tests are included. Manual testing via MCP Inspector is recommended.

## Troubleshooting

### "Connection refused" or authentication errors

- Ensure Docker container is running: `docker ps`
- Verify port 5433 is available
- Check connection string matches docker-compose.yml credentials

### "init.sql didn't run"

The init script only runs on first container creation. To reset:

```bash
docker compose down -v
docker compose up -d
```

### "Server not responding"

- Check that no output is written to stdout (breaks JSON-RPC)
- Verify logging is configured to stderr only
- Review error messages in the terminal

## Documentation

- [CLAUDE.md](CLAUDE.md) - Repository guidance for Claude Code
- [bilgi.md](bilgi.md) - Turkish guide to MCP concepts and usage
- [mimari.md](mimari.md) - Architecture deep-dive (Turkish)

## License

MIT License - feel free to use this project as a template for your own MCP servers.

## Contributing

Contributions are welcome. Please:
1. Fork the repository
2. Create a feature branch
3. Submit a pull request with a clear description

## Acknowledgments

Built with the [Model Context Protocol SDK](https://github.com/modelcontextprotocol) by Anthropic.
