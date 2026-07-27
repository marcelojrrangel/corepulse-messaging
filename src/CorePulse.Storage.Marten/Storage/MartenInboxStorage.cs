using System;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Inbox;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CorePulse.Storage.Marten;

public sealed class MartenInboxStorage : IInboxStorage, IAsyncDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<MartenInboxStorage> _logger;
    private NpgsqlDataSource? _dataSource;

    public MartenInboxStorage(string connectionString, ILogger<MartenInboxStorage> logger)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        _dataSource = NpgsqlDataSource.Create(_connectionString);

        await using var conn = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var cmd = conn.CreateCommand();

        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS cp.inbox_messages (
                message_id      TEXT NOT NULL,
                endpoint        TEXT NOT NULL,
                consumer_id     TEXT,
                state           INT NOT NULL DEFAULT 0,
                received_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                processed_at    TIMESTAMPTZ,
                PRIMARY KEY (message_id, endpoint, COALESCE(consumer_id, ''))
            );

            CREATE INDEX IF NOT EXISTS idx_inbox_purge
                ON cp.inbox_messages (processed_at)
                WHERE state = 1;";

        await cmd.ExecuteNonQueryAsync(cancellationToken);

        _logger.LogInformation("Marten inbox schema initialized");
    }

    public async Task<bool> AlreadyHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = @"
            SELECT 1 FROM cp.inbox_messages
            WHERE message_id = $1 AND endpoint = $2 AND (consumer_id = $3 OR (consumer_id IS NULL AND $3 IS NULL))";

        cmd.Parameters.AddWithValue(messageId);
        cmd.Parameters.AddWithValue(endpoint);
        cmd.Parameters.AddWithValue((object?)consumerId ?? DBNull.Value);

        await using var reader = await ExecuteReaderAsync(cmd, cancellationToken);
        return await reader.ReadAsync(cancellationToken);
    }

    public async Task MarkHandledAsync(string messageId, string endpoint, string? consumerId = null, CancellationToken cancellationToken = default)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cp.inbox_messages (message_id, endpoint, consumer_id, state, received_at, processed_at)
            VALUES ($1, $2, $3, 1, NOW(), NOW())
            ON CONFLICT (message_id, endpoint, COALESCE(consumer_id, '')) DO NOTHING";

        cmd.Parameters.AddWithValue(messageId);
        cmd.Parameters.AddWithValue(endpoint);
        cmd.Parameters.AddWithValue((object?)consumerId ?? DBNull.Value);

        await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    public async Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = "DELETE FROM cp.inbox_messages WHERE state = 1 AND processed_at < $1";
        cmd.Parameters.AddWithValue(olderThan);
        return await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    private NpgsqlCommand CreateCommand()
    {
        var conn = _dataSource?.CreateConnection() ?? throw new InvalidOperationException("DataSource not initialized");
        return conn.CreateCommand();
    }

    private static async Task<int> ExecuteNonQueryAsync(NpgsqlCommand cmd, CancellationToken cancellationToken)
    {
        await using var _ = cmd.Connection!;
        await cmd.Connection!.OpenAsync(cancellationToken);
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<NpgsqlDataReader> ExecuteReaderAsync(NpgsqlCommand cmd, CancellationToken cancellationToken)
    {
        await using var _ = cmd.Connection!;
        await cmd.Connection!.OpenAsync(cancellationToken);
        return await cmd.ExecuteReaderAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
            _dataSource = null;
        }
    }
}
