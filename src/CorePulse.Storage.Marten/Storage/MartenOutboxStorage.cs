using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using CorePulse.Outbox;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace CorePulse.Storage.Marten;

public sealed class MartenOutboxStorage : IOutboxStorage, IAsyncDisposable
{
    private readonly string _connectionString;
    private readonly ILogger<MartenOutboxStorage> _logger;
    private NpgsqlDataSource? _dataSource;

    public MartenOutboxStorage(string connectionString, ILogger<MartenOutboxStorage> logger)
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
            CREATE SCHEMA IF NOT EXISTS cp;

            CREATE TABLE IF NOT EXISTS cp.outbox_messages (
                id              UUID PRIMARY KEY,
                endpoint        TEXT NOT NULL,
                message_type    TEXT NOT NULL,
                body            JSONB NOT NULL,
                state           INT NOT NULL DEFAULT 0,
                attempt_count   INT NOT NULL DEFAULT 0,
                scheduled_for   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                last_error      TEXT,
                correlation_id  TEXT
            );

            CREATE INDEX IF NOT EXISTS idx_outbox_state_scheduled
                ON cp.outbox_messages (state, scheduled_for)
                WHERE state = 0;

            CREATE TABLE IF NOT EXISTS cp.inbox_messages (
                message_id      UUID NOT NULL,
                endpoint        TEXT NOT NULL,
                consumer_id     TEXT NOT NULL,
                state           INT NOT NULL DEFAULT 0,
                received_at     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                PRIMARY KEY (message_id, endpoint, consumer_id)
            );";

        await cmd.ExecuteNonQueryAsync(cancellationToken);

        _logger.LogInformation("Marten outbox schema initialized");
    }

    public async Task EnqueueAsync(OutboxMessage message, IDbTransaction? transaction = null, CancellationToken cancellationToken = default)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = @"
            INSERT INTO cp.outbox_messages (id, message_id, endpoint, type, payload, state, scheduled_for, correlation_id)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8)";

        cmd.Parameters.AddWithValue(message.Id);
        cmd.Parameters.AddWithValue(message.MessageId);
        cmd.Parameters.AddWithValue(message.Endpoint);
        cmd.Parameters.AddWithValue(message.Type);
        cmd.Parameters.AddWithValue(message.Payload);
        cmd.Parameters.AddWithValue((int)message.State);
        cmd.Parameters.AddWithValue((object?)message.ScheduledFor ?? DBNull.Value);
        cmd.Parameters.AddWithValue((object?)message.CorrelationId ?? DBNull.Value);

        await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    public async Task<IReadOnlyList<OutboxMessage>> LeaseAsync(int batchSize, CancellationToken cancellationToken)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = @"
            UPDATE cp.outbox_messages
            SET state = 1, attempt_count = attempt_count + 1
            WHERE id IN (
                SELECT id FROM cp.outbox_messages
                WHERE state = 0 AND scheduled_for <= NOW()
                ORDER BY scheduled_for
                LIMIT $1
                FOR UPDATE SKIP LOCKED
            )
            RETURNING id, message_id, endpoint, type, payload, state, attempt_count, scheduled_for, created_at, last_error, correlation_id";

        cmd.Parameters.AddWithValue(batchSize);

        var results = new List<OutboxMessage>();
        await using var reader = await ExecuteReaderAsync(cmd, cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(MapMessage(reader));
        }

        return results;
    }

    public async Task MarkDispatchedAsync(Guid messageId, CancellationToken cancellationToken)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = "UPDATE cp.outbox_messages SET state = 2 WHERE id = $1";
        cmd.Parameters.AddWithValue(messageId);
        await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    public async Task IncrementAttemptAsync(Guid messageId, string? lastError, CancellationToken cancellationToken)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = "UPDATE cp.outbox_messages SET attempt_count = attempt_count + 1, last_error = $2 WHERE id = $1";
        cmd.Parameters.AddWithValue(messageId);
        cmd.Parameters.AddWithValue((object?)lastError ?? DBNull.Value);
        await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    public async Task MarkDeadAsync(Guid messageId, CancellationToken cancellationToken)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = "UPDATE cp.outbox_messages SET state = 3 WHERE id = $1";
        cmd.Parameters.AddWithValue(messageId);
        await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    public async Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken cancellationToken)
    {
        await using var cmd = CreateCommand();
        cmd.CommandText = "DELETE FROM cp.outbox_messages WHERE created_at < $1 AND state IN (2, 3)";
        cmd.Parameters.AddWithValue(olderThan);
        return await ExecuteNonQueryAsync(cmd, cancellationToken);
    }

    private NpgsqlCommand CreateCommand()
    {
        var conn = _dataSource?.CreateConnection() ?? throw new InvalidOperationException("DataSource not initialized");
        var cmd = conn.CreateCommand();
        return cmd;
    }

    private static async Task<int> ExecuteNonQueryAsync(NpgsqlCommand cmd, CancellationToken cancellationToken)
    {
        await using var _ = cmd.Connection!;
        await cmd.Connection!.OpenAsync(cancellationToken);
        return await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<DbDataReader> ExecuteReaderAsync(NpgsqlCommand cmd, CancellationToken cancellationToken)
    {
        await using var _ = cmd.Connection!;
        await cmd.Connection!.OpenAsync(cancellationToken);
        return await cmd.ExecuteReaderAsync(cancellationToken);
    }

    private static OutboxMessage MapMessage(DbDataReader reader)
    {
        var id = reader.GetGuid(0);
        var messageId = reader.GetString(1);
        var endpoint = reader.GetString(2);
        var type = reader.GetString(3);
        var payload = reader.GetFieldValue<byte[]>(4);
        var state = (OutboxState)reader.GetInt32(5);
        var attemptCount = reader.GetInt32(6);
        var scheduledFor = reader.GetDateTime(7);
        var createdAt = reader.GetDateTime(8);
        var lastError = reader.IsDBNull(9) ? null : reader.GetString(9);
        var correlationId = reader.IsDBNull(10) ? null : reader.GetString(10);

        var msg = new OutboxMessage(id, messageId, endpoint, type, payload, createdAt, correlationId, null, scheduledFor);
        msg.State = state;
        msg.DispatchAttempts = attemptCount;
        msg.LastError = lastError;
        return msg;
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
