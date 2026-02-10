using ModelContextProtocol.Server;
using Npgsql;
using System.ComponentModel;
using System.Text;

namespace DbExplorerMcp.Tools;

[McpServerToolType]
public static class DatabaseTools
{
    [McpServerTool(Name = "list_tables")]
    [Description("Lists all user tables in the public schema of the PostgreSQL database.")]
    public static async Task<string> ListTables(NpgsqlDataSource db)
    {
        const string sql = """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_type = 'BASE TABLE'
            ORDER BY table_name;
            """;

        var tables = new List<string>();

        await using var cmd = db.CreateCommand(sql);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        if (tables.Count == 0)
            return "No tables found in the public schema.";

        var sb = new StringBuilder();
        sb.AppendLine($"Found {tables.Count} table(s) in the public schema:");
        sb.AppendLine();
        foreach (var table in tables)
        {
            sb.AppendLine($"  - {table}");
        }

        return sb.ToString();
    }

    [McpServerTool(Name = "describe_table")]
    [Description("Describes the schema of a specific table, showing column names, data types, and nullability.")]
    public static async Task<string> DescribeTable(
        NpgsqlDataSource db,
        [Description("The name of the table to describe")] string table_name)
    {
        const string sql = """
            SELECT column_name, data_type, is_nullable, column_default
            FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = @tableName
            ORDER BY ordinal_position;
            """;

        await using var cmd = db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("@tableName", table_name);
        await using var reader = await cmd.ExecuteReaderAsync();

        var sb = new StringBuilder();
        sb.AppendLine($"Schema for table '{table_name}':");
        sb.AppendLine();
        sb.AppendLine($"{"Column",-25} {"Type",-25} {"Nullable",-10} {"Default",-30}");
        sb.AppendLine(new string('-', 90));

        bool hasRows = false;
        while (await reader.ReadAsync())
        {
            hasRows = true;
            var colName = reader.GetString(0);
            var dataType = reader.GetString(1);
            var nullable = reader.GetString(2);
            var defaultVal = reader.IsDBNull(3) ? "(none)" : reader.GetString(3);

            sb.AppendLine($"{colName,-25} {dataType,-25} {nullable,-10} {defaultVal,-30}");
        }

        if (!hasRows)
            return $"Table '{table_name}' not found or has no columns.";

        return sb.ToString();
    }

    [McpServerTool(Name = "read_query")]
    [Description("Executes a read-only SQL query against the database and returns the results. Only SELECT statements are allowed.")]
    public static async Task<string> ReadQuery(
        NpgsqlDataSource db,
        [Description("The SQL SELECT query to execute. Write operations (INSERT, UPDATE, DELETE, DROP, etc.) are not allowed.")] string query)
    {
        // Validate: reject write operations
        var trimmed = query.TrimStart().ToUpperInvariant();
        string[] forbiddenPrefixes =
        [
            "INSERT", "UPDATE", "DELETE", "DROP", "ALTER",
            "TRUNCATE", "CREATE", "GRANT", "REVOKE", "COPY",
            "CALL", "DO", "LOCK", "VACUUM", "REINDEX"
        ];

        foreach (var prefix in forbiddenPrefixes)
        {
            if (trimmed.StartsWith(prefix, StringComparison.Ordinal))
            {
                return $"Error: Only read-only (SELECT) queries are allowed. Detected forbidden keyword: {prefix}";
            }
        }

        if (!trimmed.StartsWith("SELECT", StringComparison.Ordinal)
            && !trimmed.StartsWith("WITH", StringComparison.Ordinal)
            && !trimmed.StartsWith("EXPLAIN", StringComparison.Ordinal))
        {
            return "Error: Query must begin with SELECT, WITH, or EXPLAIN.";
        }

        try
        {
            await using var cmd = db.CreateCommand(query);
            await using var reader = await cmd.ExecuteReaderAsync();

            var colCount = reader.FieldCount;
            var colNames = new string[colCount];
            var colWidths = new int[colCount];

            for (int i = 0; i < colCount; i++)
            {
                colNames[i] = reader.GetName(i);
                colWidths[i] = colNames[i].Length;
            }

            // Read all rows to compute column widths
            var rows = new List<string[]>();
            while (await reader.ReadAsync())
            {
                var row = new string[colCount];
                for (int i = 0; i < colCount; i++)
                {
                    row[i] = reader.IsDBNull(i) ? "NULL" : reader.GetValue(i)?.ToString() ?? "NULL";
                    colWidths[i] = Math.Max(colWidths[i], row[i].Length);
                }
                rows.Add(row);
            }

            if (rows.Count == 0)
                return "Query returned no results.";

            var sb = new StringBuilder();

            // Header
            for (int i = 0; i < colCount; i++)
                sb.Append(colNames[i].PadRight(colWidths[i] + 2));
            sb.AppendLine();

            for (int i = 0; i < colCount; i++)
                sb.Append(new string('-', colWidths[i] + 2));
            sb.AppendLine();

            // Rows
            foreach (var row in rows)
            {
                for (int i = 0; i < colCount; i++)
                    sb.Append(row[i].PadRight(colWidths[i] + 2));
                sb.AppendLine();
            }

            sb.AppendLine();
            sb.Append($"({rows.Count} row(s))");

            return sb.ToString();
        }
        catch (Exception ex)
        {
            return $"Error executing query: {ex.Message}";
        }
    }
}
