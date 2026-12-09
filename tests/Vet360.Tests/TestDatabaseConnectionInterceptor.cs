using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Vet360.Tests;

internal sealed class TestDatabaseConnectionInterceptor : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result)
    {
        EnsureConnectionStringTargetsTestDatabase(connection);
        return result;
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        EnsureConnectionStringTargetsTestDatabase(connection);
        return ValueTask.FromResult(result);
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        => EnsureActualDatabase(connection);

    public override Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
        => EnsureActualDatabaseAsync(connection, cancellationToken);

    private static void EnsureConnectionStringTargetsTestDatabase(DbConnection connection)
    {
        var connectionString = new NpgsqlConnectionStringBuilder(connection.ConnectionString);
        var configuredDatabase = connectionString.Database;
        if (!string.Equals(
                configuredDatabase,
                TestDatabaseSettings.ExpectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Refusing test connection to unexpected database '{configuredDatabase}'.");
        }

        if (!string.Equals(
                connectionString.Username,
                TestDatabaseSettings.ExpectedUser,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Refusing test connection that does not use the dedicated test database role.");
        }
    }

    private static void EnsureActualDatabase(DbConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT current_database()";
        EnsureExpectedDatabase(command.ExecuteScalar()?.ToString());
    }

    private static async Task EnsureActualDatabaseAsync(
        DbConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT current_database()";
        var databaseName = await command.ExecuteScalarAsync(cancellationToken);
        EnsureExpectedDatabase(databaseName?.ToString());
    }

    private static void EnsureExpectedDatabase(string? actualDatabase)
    {
        if (!string.Equals(
                actualDatabase,
                TestDatabaseSettings.ExpectedDatabase,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Refusing test operation against unexpected database '{actualDatabase}'.");
        }
    }
}
