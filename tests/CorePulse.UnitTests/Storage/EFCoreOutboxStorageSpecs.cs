using System.Data.Common;
using CorePulse.Outbox;
using CorePulse.Storage.EFCore;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CorePulse.UnitTests.Storage;

public sealed class EFCoreOutboxStorageSpecs : IAsyncLifetime
{
    private readonly DbConnection _connection;
    private CorePulseDbContext _context = null!;

    public EFCoreOutboxStorageSpecs()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
    }

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        _context = new CorePulseDbContext(CreateOptions());
        await _context.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _connection.CloseAsync();
        _connection.Dispose();
    }

    private DbContextOptions<CorePulseDbContext> CreateOptions()
        => new DbContextOptionsBuilder<CorePulseDbContext>()
            .UseSqlite(_connection)
            .Options;

    private EFCoreOutboxStorage CreateStorage()
    {
        var factory = new TestDbContextFactory(CreateOptions());
        return new EFCoreOutboxStorage(factory);
    }

    private static OutboxMessage CreateSampleMessage(string id = "msg-1")
    {
        return new OutboxMessage(
            Guid.NewGuid(),
            id,
            "orders",
            "OrderCreated",
            [1, 2, 3],
            DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Enqueue_adds_message_to_database()
    {
        var storage = CreateStorage();
        var msg = CreateSampleMessage();

        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        var stored = await _context.OutboxMessages.FirstOrDefaultAsync();
        stored.Should().NotBeNull();
        stored!.MessageId.Should().Be("msg-1");
        stored.State.Should().Be(0);
    }

    [Fact]
    public async Task MarkDispatched_updates_state()
    {
        var storage = CreateStorage();
        var msg = CreateSampleMessage();
        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        await storage.MarkDispatchedAsync(msg.Id, CancellationToken.None);

        var stored = await _context.OutboxMessages.FindAsync(msg.Id);
        stored!.State.Should().Be(1);
        stored.DispatchedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task IncrementAttempt_updates_count_and_error()
    {
        var storage = CreateStorage();
        var msg = CreateSampleMessage();
        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        await storage.IncrementAttemptAsync(msg.Id, "timeout", CancellationToken.None);

        var stored = await _context.OutboxMessages.FindAsync(msg.Id);
        stored!.DispatchAttempts.Should().Be(1);
        stored.LastError.Should().Be("timeout");
    }

    [Fact]
    public async Task MarkDead_sets_state_to_dead()
    {
        var storage = CreateStorage();
        var msg = CreateSampleMessage();
        await storage.EnqueueAsync(msg, null, CancellationToken.None);

        await storage.MarkDeadAsync(msg.Id, CancellationToken.None);

        var stored = await _context.OutboxMessages.FindAsync(msg.Id);
        stored!.State.Should().Be(2);
    }

    [Fact(Skip = "SQLite provider cannot translate DateTimeOffset comparison; runs on SQL Server/PostgreSQL")]
    public void Purge_removes_dispatched_messages_older_than_threshold()
    {
    }

    private sealed class TestDbContextFactory : IDbContextFactory<CorePulseDbContext>
    {
        private readonly DbContextOptions<CorePulseDbContext> _options;
        public TestDbContextFactory(DbContextOptions<CorePulseDbContext> options) => _options = options;
        public CorePulseDbContext CreateDbContext() => new(_options);
        public async Task<CorePulseDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => await Task.FromResult(new CorePulseDbContext(_options));
    }
}
