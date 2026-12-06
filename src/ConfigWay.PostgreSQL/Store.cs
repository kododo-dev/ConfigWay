using Kododo.ConfigWay.Core.Model;
using Kododo.ConfigWay.Core.Store;
using Npgsql;

namespace Kododo.ConfigWay.PostgreSQL;

internal sealed class Store(string connectionString) : IStore
{
    private const string Schema = "configway";
    private const string SettingsTable = "settings";
    
    public async Task InitializeAsync(CancellationToken stoppingToken = default)
    {
        await using var conn = await OpenAsync(stoppingToken);
        await EnsureSchemaExistsAsync(conn, stoppingToken);
        await EnsureTableExistsAsync(conn, stoppingToken);
    }

    public async Task<IReadOnlyList<Setting>> GetAllAsync(CancellationToken stoppingToken = default)
    {
        await using var conn = await OpenAsync(stoppingToken);
 
        var sql = $"SELECT key, value FROM {Schema}.{SettingsTable}";
 
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync(stoppingToken);
 
        var results = new List<Setting>();
 
        while (await reader.ReadAsync(stoppingToken))
        {
            var key= reader.GetString(0);
            var value = reader.IsDBNull(1) ? null : reader.GetString(1);
            results.Add(new Setting(key, value));
        }
 
        return results;
    }

    public Task SetAsync(IReadOnlyCollection<Setting> settings, CancellationToken stoppingToken = default) =>
        UpdateAsync(settings, [], stoppingToken);

    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken stoppingToken = default) =>
        UpdateAsync([], keys, stoppingToken);

    public async Task UpdateAsync(
        IReadOnlyCollection<Setting> settings,
        IReadOnlyCollection<string> keysToDelete,
        CancellationToken stoppingToken = default)
    {
        if (settings.Count == 0 && keysToDelete.Count == 0)
            return;

        await using var conn = await OpenAsync(stoppingToken);
        await using var transaction = await conn.BeginTransactionAsync(stoppingToken);

        // Disposing the transaction without a commit rolls it back, also when the request was cancelled.
        await DeleteAsync(conn, transaction, keysToDelete, stoppingToken);
        await UpsertAsync(conn, transaction, settings, stoppingToken);
        await transaction.CommitAsync(stoppingToken);
    }

    private static async Task DeleteAsync(
        NpgsqlConnection conn, NpgsqlTransaction transaction, IReadOnlyCollection<string> keys, CancellationToken ct)
    {
        if (keys.Count == 0)
            return;

        var sql = $"DELETE FROM {Schema}.{SettingsTable} WHERE key = ANY(@keys)";
        await using var cmd = new NpgsqlCommand(sql, conn, transaction);
        cmd.Parameters.Add(new NpgsqlParameter("keys", NpgsqlTypes.NpgsqlDbType.Array | NpgsqlTypes.NpgsqlDbType.Text)
        {
            Value = keys.ToArray(),
        });
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task UpsertAsync(
        NpgsqlConnection conn, NpgsqlTransaction transaction, IReadOnlyCollection<Setting> settings, CancellationToken ct)
    {
        if (settings.Count == 0)
            return;

        const string sqlTemplate = """
                                   INSERT INTO {0}.{1} (key, value)
                                   VALUES (@key, @value)
                                   ON CONFLICT (key) DO UPDATE
                                       SET value = EXCLUDED.value;
                                   """;
        var sql = string.Format(sqlTemplate, Schema, SettingsTable);

        await using var cmd = new NpgsqlCommand(sql, conn, transaction);
        var keyParam = cmd.Parameters.Add(new NpgsqlParameter("key", NpgsqlTypes.NpgsqlDbType.Text));
        var valueParam = cmd.Parameters.Add(new NpgsqlParameter("value", NpgsqlTypes.NpgsqlDbType.Text));
        await cmd.PrepareAsync(ct);

        foreach (var setting in settings)
        {
            keyParam.Value = setting.Key;
            valueParam.Value = (object?)setting.Value ?? DBNull.Value;
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    private static async Task EnsureSchemaExistsAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            $"CREATE SCHEMA IF NOT EXISTS \"{Schema}\"", conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task EnsureTableExistsAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var sql = $"""
                   CREATE TABLE IF NOT EXISTS {Schema}.{SettingsTable} (
                       key        TEXT        NOT NULL,
                       value      TEXT        NULL,
                       CONSTRAINT pk_{SettingsTable} PRIMARY KEY (key)
                   );
                   """;

        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync(ct);
    }
    
    private async Task<NpgsqlConnection> OpenAsync(CancellationToken stoppingToken)
    {
        var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync(stoppingToken);
        return conn;
    }
}