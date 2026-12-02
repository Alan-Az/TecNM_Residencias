using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Npgsql;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;

namespace RTecNM_V2_Backend.Tests;

public class AuditSessionInterceptorTests
{
    [Fact]
    public async Task TransactionStartedAsync_SetsParameterizedLocalSetting_WhenAuthenticated()
    {
        var currentUser = CreateUser(42, isAuthenticated: true);
        var interceptor = new AuditSessionInterceptor(currentUser);
        var connection = new FakeDbConnection();
        var transaction = new FakeDbTransaction(connection);

        await interceptor.TransactionStartedAsync(connection, eventData: null!, transaction);

        var cmd = Assert.Single(connection.ExecutedCommands);
        Assert.Equal("SELECT set_config('app.current_user_id', @userId, true)", cmd.CommandText);
        Assert.Same(transaction, cmd.Transaction);
        var param = Assert.Single(cmd.Parameters.Cast<DbParameter>());
        Assert.Equal("@userId", param.ParameterName);
        Assert.Equal("42", param.Value);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(42, false)]
    [InlineData(-5, true)]
    public async Task TransactionStartedAsync_DoesNothing_WhenUnauthenticatedOrZeroId(long userId, bool isAuthenticated)
    {
        var currentUser = CreateUser(userId, isAuthenticated);
        var interceptor = new AuditSessionInterceptor(currentUser);
        var connection = new FakeDbConnection();
        var transaction = new FakeDbTransaction(connection);

        await interceptor.TransactionStartedAsync(connection, eventData: null!, transaction);

        Assert.Empty(connection.ExecutedCommands);
    }

    [Fact]
    public async Task NpgsqlPoolSizeOne_IsolatesActorAcrossCommitsRollbacksSavepointsDirectSqlAndConcurrency()
    {
        var connStr = Environment.GetEnvironmentVariable("AUDIT_TEST_CONN");
        if (string.IsNullOrWhiteSpace(connStr))
            return; // Executed via scripts/test-audit-npgsql-pool.py against isolated PostgreSQL 18.

        await using var dataSource = NpgsqlDataSource.Create(connStr);

        await using (var db101 = CreateDbContext(dataSource, CreateUser(101, true)))
        {
            db101.Items.Add(new AuditTarget { Id = 1, Name = "commit-101" });
            await db101.SaveChangesAsync();
        }

        // Same pooled physical connection, unauthenticated background work -> app_user_id must be NULL.
        await using (var dbAnon = CreateDbContext(dataSource, CreateUser(0, false)))
        {
            dbAnon.Items.Add(new AuditTarget { Id = 2, Name = "anon-after-101" });
            await dbAnon.SaveChangesAsync();
        }

        // Explicit transaction + savepoint (mirrors ProjectRepository.UpdateWithObjectivesAsync).
        await using (var db202 = CreateDbContext(dataSource, CreateUser(202, true)))
        {
            await using var tx = await db202.Database.BeginTransactionAsync();
            db202.Items.Add(new AuditTarget { Id = 3, Name = "explicit-202" });
            await db202.SaveChangesAsync();
            await tx.CreateSavepointAsync("sp1");
            db202.Items.Add(new AuditTarget { Id = 4, Name = "rolled-back-savepoint" });
            await db202.SaveChangesAsync();
            await tx.RollbackToSavepointAsync("sp1");
            db202.Items.Add(new AuditTarget { Id = 5, Name = "after-savepoint-202" });
            await db202.SaveChangesAsync();
            await tx.CommitAsync();
        }

        // Rolled back transaction must leave neither audit row nor leaked actor on pooled connection.
        await using (var db303 = CreateDbContext(dataSource, CreateUser(303, true)))
        {
            await using var tx = await db303.Database.BeginTransactionAsync();
            db303.Items.Add(new AuditTarget { Id = 6, Name = "rollback-303" });
            await db303.SaveChangesAsync();
            await tx.RollbackAsync();
        }

        await using (var dbAnon2 = CreateDbContext(dataSource, CreateUser(0, false)))
        {
            dbAnon2.Items.Add(new AuditTarget { Id = 7, Name = "anon-after-rollback" });
            await dbAnon2.SaveChangesAsync();
        }

        // Direct SQL inside explicit transaction (mirrors SystemSettingService).
        await using (var db606 = CreateDbContext(dataSource, CreateUser(606, true)))
        {
            await using var tx = await db606.Database.BeginTransactionAsync();
            await db606.Database.ExecuteSqlRawAsync(
                "INSERT INTO audit_targets (id, name) VALUES ({0}, {1})", 8L, "direct-sql-606");
            await tx.CommitAsync();
        }

        // Concurrent tasks contending for pool size 1.
        await Task.WhenAll(
            Task.Run(async () =>
            {
                await using var db404 = CreateDbContext(dataSource, CreateUser(404, true));
                db404.Items.Add(new AuditTarget { Id = 9, Name = "concurrent-404" });
                await db404.SaveChangesAsync();
            }),
            Task.Run(async () =>
            {
                await using var db505 = CreateDbContext(dataSource, CreateUser(505, true));
                db505.Items.Add(new AuditTarget { Id = 10, Name = "concurrent-505" });
                await db505.SaveChangesAsync();
            }));

        var actual = new Dictionary<string, string?>();
        await using (var conn = await dataSource.OpenConnectionAsync())
        await using (var cmd = new NpgsqlCommand("SELECT record_id, app_user_id FROM audit_logs ORDER BY id", conn))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                actual[reader.GetString(0)] = reader.IsDBNull(1) ? null : reader.GetString(1);
            }
        }

        Assert.Equal("101", actual["1"]);
        Assert.Null(actual["2"]);
        Assert.Equal("202", actual["3"]);
        Assert.False(actual.ContainsKey("4"));
        Assert.Equal("202", actual["5"]);
        Assert.False(actual.ContainsKey("6"));
        Assert.Null(actual["7"]);
        Assert.Equal("606", actual["8"]);
        Assert.Equal("404", actual["9"]);
        Assert.Equal("505", actual["10"]);
    }

    private static TestAuditDbContext CreateDbContext(NpgsqlDataSource dataSource, ICurrentUserService user)
    {
        var options = new DbContextOptionsBuilder<TestAuditDbContext>()
            .UseNpgsql(dataSource)
            .AddInterceptors(new AuditSessionInterceptor(user))
            .Options;
        return new TestAuditDbContext(options);
    }

    private static ICurrentUserService CreateUser(long userId, bool isAuthenticated)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.SetupGet(x => x.UserId).Returns(userId);
        mock.SetupGet(x => x.IsAuthenticated).Returns(isAuthenticated);
        return mock.Object;
    }

    private sealed class AuditTarget
    {
        public long Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private sealed class TestAuditDbContext : DbContext
    {
        public TestAuditDbContext(DbContextOptions<TestAuditDbContext> options) : base(options)
        {
            Database.AutoTransactionBehavior = AutoTransactionBehavior.Always;
        }
        public DbSet<AuditTarget> Items => Set<AuditTarget>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<AuditTarget>(e =>
            {
                e.ToTable("audit_targets");
                e.HasKey(x => x.Id);
                e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
                e.Property(x => x.Name).HasColumnName("name");
            });
        }
    }

    private sealed class FakeDbConnection : DbConnection
    {
        public List<FakeDbCommand> ExecutedCommands { get; } = new();
        public override string ConnectionString { get; set; } = string.Empty;
        public override string Database => "fake";
        public override string DataSource => "fake";
        public override string ServerVersion => "18.0";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) { }
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => new FakeDbTransaction(this);
        protected override DbCommand CreateDbCommand() => new FakeDbCommand(this);
    }

    private sealed class FakeDbTransaction : DbTransaction
    {
        private readonly DbConnection _conn;
        public FakeDbTransaction(DbConnection conn) => _conn = conn;
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        protected override DbConnection DbConnection => _conn;
        public override void Commit() { }
        public override void Rollback() { }
    }

    private sealed class FakeDbCommand : DbCommand
    {
        private readonly FakeDbConnection _conn;
        private readonly FakeParameterCollection _params = new();
        public FakeDbCommand(FakeDbConnection conn) => _conn = conn;
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbParameterCollection DbParameterCollection => _params;
        protected override DbTransaction? DbTransaction { get; set; }
        public override void Cancel() { }
        public override int ExecuteNonQuery()
        {
            _conn.ExecutedCommands.Add(this);
            return 1;
        }
        public override object? ExecuteScalar() => null;
        public override void Prepare() { }
        protected override DbParameter CreateDbParameter() => new FakeDbParameter();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
    }

    private sealed class FakeDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; }
        public override bool IsNullable { get; set; }
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }
        public override void ResetDbType() { }
    }

    private sealed class FakeParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = new();
        public override int Count => _items.Count;
        public override object SyncRoot => _items;
        public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
        public override void AddRange(Array values) { foreach (DbParameter v in values) _items.Add(v); }
        public override void Clear() => _items.Clear();
        public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => _items.Any(p => p.ParameterName == value);
        public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)_items).CopyTo(array, index);
        public override System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => _items.FindIndex(p => p.ParameterName == parameterName);
        public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => _items.Remove((DbParameter)value);
        public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => _items.RemoveAll(p => p.ParameterName == parameterName);
        protected override DbParameter GetParameter(int index) => _items[index];
        protected override DbParameter GetParameter(string parameterName) => _items.First(p => p.ParameterName == parameterName);
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
        protected override void SetParameter(string parameterName, DbParameter value)
        {
            var idx = IndexOf(parameterName);
            if (idx >= 0) _items[idx] = value; else _items.Add(value);
        }
    }
}
