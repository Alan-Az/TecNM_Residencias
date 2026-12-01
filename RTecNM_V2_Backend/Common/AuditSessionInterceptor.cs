using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace TecNM.Residency.Common;

/// <summary>
/// Propagates the authenticated application user ID into PostgreSQL transaction-local
/// setting <c>app.current_user_id</c> so <c>fn_audit_trigger()</c> attributes writes without
/// leaking identity across pooled connections.
/// </summary>
public sealed class AuditSessionInterceptor : DbTransactionInterceptor
{
    private readonly ICurrentUserService _currentUser;

    public AuditSessionInterceptor(ICurrentUserService currentUser)
    {
        _currentUser = currentUser;
    }

    public override DbTransaction TransactionStarted(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction transaction)
    {
        ApplyActor(connection, transaction);
        return transaction;
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction transaction,
        CancellationToken cancellationToken = default)
    {
        await ApplyActorAsync(connection, transaction, cancellationToken);
        return transaction;
    }

    public override DbTransaction TransactionUsed(
        DbConnection connection,
        TransactionEventData eventData,
        DbTransaction transaction)
    {
        ApplyActor(connection, transaction);
        return transaction;
    }

    public override async ValueTask<DbTransaction> TransactionUsedAsync(
        DbConnection connection,
        TransactionEventData eventData,
        DbTransaction transaction,
        CancellationToken cancellationToken = default)
    {
        await ApplyActorAsync(connection, transaction, cancellationToken);
        return transaction;
    }

    private string? GetActorId() =>
        _currentUser.IsAuthenticated && _currentUser.UserId > 0
            ? _currentUser.UserId.ToString(CultureInfo.InvariantCulture)
            : null;

    private static DbCommand CreateSetConfigCommand(DbConnection connection, DbTransaction transaction, string actorId)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT set_config('app.current_user_id', @userId, true)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@userId";
        parameter.Value = actorId;
        command.Parameters.Add(parameter);
        return command;
    }

    private void ApplyActor(DbConnection connection, DbTransaction transaction)
    {
        var actorId = GetActorId();
        if (actorId is null)
            return;

        using var command = CreateSetConfigCommand(connection, transaction, actorId);
        command.ExecuteNonQuery();
    }

    private async ValueTask ApplyActorAsync(
        DbConnection connection,
        DbTransaction transaction,
        CancellationToken cancellationToken)
    {
        var actorId = GetActorId();
        if (actorId is null)
            return;

        await using var command = CreateSetConfigCommand(connection, transaction, actorId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
