using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.Extensions.Options;
using TecNM.Residency.Common.Settings;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Searches;
using TecNM.Residency.Searches.Dtos;

namespace RTecNM_V2_Backend.Tests;

public class PersistencePostgresTests
{
    private const string ConnectionVariable = "RESIDENCY_TEST_POSTGRES";

    private sealed class PostgresFactAttribute : FactAttribute
    {
        public PostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip = $"Set {ConnectionVariable} to a disposable PostgreSQL database to run this test.";
        }
    }

    private sealed record TestUser(UserRole RoleValue, long? CareerId = null) : ICurrentUserService
    {
        public long UserId => 1;
        public long? AdvisorId => null;
        public IReadOnlyList<long> CareerIds => [];
        public string Email => "test@example.invalid";
        public UserRole? Role => RoleValue;
        public bool IsAuthenticated => true;
        public bool IsInRole(UserRole role) => role == Role;
    }

    [PostgresFact]
    public async Task DeadlinesAreWrittenAndClearedOnlyForActiveStudents()
    {
        await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable(ConnectionVariable));
        await connection.OpenAsync();
        await using var fixture = new NpgsqlCommand("""
            CREATE TEMP TABLE system_settings (key text PRIMARY KEY, value text, description text, is_active boolean NOT NULL DEFAULT TRUE,
                created_by text, updated_by text, deleted_by text, created_at timestamptz, updated_at timestamptz, deleted_at timestamptz);
            CREATE TEMP TABLE students (id bigint, is_active boolean, formato_29_deadline timestamptz, formato_30_deadline timestamptz);
            INSERT INTO students VALUES (1,true,NULL,NULL),(2,false,NULL,NULL);
            """, connection);
        await fixture.ExecuteNonQueryAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        var service = new SystemSettingService(db, Options.Create(new SmtpOptions()));
        var date = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(true, (await service.UpdateGlobalDocumentDeadlinesAsync(new() { Formato29Deadline = date.ToLocalTime() }, 1)).IsSuccess);
        Assert.Equal(date, (await service.GetGlobalDocumentDeadlinesAsync()).Formato29Deadline);
        Assert.Equal(true, (await service.UpdateGlobalDocumentDeadlinesAsync(new() { Formato30Deadline = DateTime.SpecifyKind(date, DateTimeKind.Unspecified) }, 1)).IsSuccess);
        await using var values = new NpgsqlCommand("SELECT formato_29_deadline, formato_30_deadline FROM students ORDER BY id", connection);
        await using var reader = await values.ExecuteReaderAsync();
        Assert.Equal(true, await reader.ReadAsync());
        Assert.Equal(true, reader.IsDBNull(0));
        Assert.Equal(date, reader.GetDateTime(1));
        Assert.Equal(true, await reader.ReadAsync());
        Assert.Equal(true, reader.IsDBNull(0));
        Assert.Equal(true, reader.IsDBNull(1));
    }

    [PostgresFact]
    public async Task SearchPreservesFiltersPagingSortAndScope()
    {
        await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable(ConnectionVariable));
        await connection.OpenAsync();
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        await using var fixture = new NpgsqlCommand("""
            CREATE TEMP VIEW vw_search_students AS
            SELECT id, id AS user_id, label AS control_number, label AS full_name, ''::text AS email, career_id, is_active
            FROM (VALUES (1::bigint, 'Alpha', 1::bigint, true), (2, 'ALPINE', 1, true),
                         (3, 'Alpha', 2, true), (4, 'Alpha', 1, false)) AS v(id,label,career_id,is_active);
            CREATE TEMP VIEW vw_search_advisors AS
            SELECT 1::bigint AS id, 'Mentor'::text AS full_name, ''::text AS title, ''::text AS employee_code,
                'internal'::text AS advisor_type, 1::bigint AS department_id, ''::text AS email,
                23 AS assigned_students_count, true AS is_active;
            """, connection);
        await fixture.ExecuteNonQueryAsync();

        var user = new TestUser(UserRole.CareerHead, 1);
        var service = new SearchService(db, new SearchRegistry(), user, new AdvisorRepository(db, user));
        var request = new PagedSearchRequestDto { SourceKey = "students", SearchText = "alp", SortDirection = "DESC", PageSize = 1 };
        var result = await service.SearchPagedAsync(request);
        Assert.Equal(2, result.Pagination.TotalCount);
        Assert.Equal(2L, Assert.Single(result.Rows)["id"]);
        Assert.Equal(1L, result.Rows[0]["career_id"]);

        request.SearchText = "Alpha";
        request.MatchOption = "Exact";
        request.SearchColumn = "control_number";
        request.StatusFilter = "inactive";
        Assert.Equal(4L, Assert.Single((await service.SearchPagedAsync(request)).Rows)["id"]);

        var numeric = await service.SearchPagedAsync(new() { SourceKey = "ADVISORS", SearchText = "23" });
        Assert.Equal(23, Assert.Single(numeric.Rows)["assigned_students_count"]);

        var student = new TestUser(UserRole.Student);
        var restricted = new SearchService(db, new SearchRegistry(), student, new AdvisorRepository(db, student));
        Assert.Empty((await restricted.SearchPagedAsync(request)).Rows);
    }

    [PostgresFact]
    public async Task MigrationStopsOnDuplicatesAndConcurrentCreatesLeaveOneActiveProposal()
    {
        var schema = "proposal_test_" + Guid.NewGuid().ToString("N");
        var connectionString = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(ConnectionVariable))
            { SearchPath = schema, Pooling = false }.ConnectionString;
        await using var setup = new NpgsqlConnection(connectionString);
        await setup.OpenAsync();
        async Task Execute(string sql)
        {
            await using var command = new NpgsqlCommand(sql, setup);
            await command.ExecuteNonQueryAsync();
        }

        var sqlPath = "docs/database/migrations/20261211_01_active_proposal.sql";
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, sqlPath))) root = root.Parent;
        var migration = await File.ReadAllTextAsync(Path.Combine(root!.FullName, sqlPath));
        await Execute($"CREATE SCHEMA {schema}");
        try
        {
            await Execute("CREATE TABLE projects (student_id bigint, is_active boolean, status text); INSERT INTO projects VALUES (1, true, 'draft'), (1, true, 'approved')");
            var preflight = await Assert.ThrowsAsync<PostgresException>(() => Execute(migration));
            Assert.Contains("student_id 1", preflight.MessageText);
            await Execute("ROLLBACK");
            await using var count = new NpgsqlCommand("SELECT COUNT(*) FROM projects", setup);
            Assert.Equal(2L, await count.ExecuteScalarAsync());
            await Execute("UPDATE projects SET status = 'completed' WHERE status = 'approved'");
            await Execute(migration);
            await Execute("INSERT INTO projects VALUES (1,false,'draft'), (1,true,'cancelled'), (1,true,'rejected')");

            var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<string?> Create(string status)
            {
                await using var db = new NpgsqlConnection(connectionString);
                await db.OpenAsync();
                await start.Task;
                await using var command = new NpgsqlCommand("INSERT INTO projects VALUES (2, true, $1)", db);
                command.Parameters.Add(new NpgsqlParameter { Value = status });
                try { await command.ExecuteNonQueryAsync(); return null; }
                catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation) { return ex.ConstraintName; }
            }
            var first = Create("under_review");
            var second = Create("draft");
            start.SetResult();
            var outcomes = await Task.WhenAll(first, second);
            Assert.Single(outcomes, outcome => outcome is null);
            Assert.Single(outcomes, outcome => outcome == "ux_projects_one_active_per_student");
            await using var active = new NpgsqlCommand("SELECT count(*) FROM projects WHERE student_id = 2", setup);
            Assert.Equal(1L, await active.ExecuteScalarAsync());
        }
        finally
        {
            await Execute("ROLLBACK");
            await Execute($"DROP SCHEMA {schema} CASCADE");
        }
    }
}
