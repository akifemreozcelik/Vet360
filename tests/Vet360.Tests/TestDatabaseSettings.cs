using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Vet360.Tests;

internal static class TestDatabaseSettings
{
    internal const string ExpectedUser = "vet360_test_runner";
    private const string DefaultDatabase = "vet360_test_db";
    private static readonly string[] AllowedDatabases =
        [DefaultDatabase, "vet360_stage5_verify_db", "vet360_stage6_verify_db"];

    internal static string ExpectedDatabase
        => Environment.GetEnvironmentVariable("VET360_TEST_EXPECTED_DATABASE") ?? DefaultDatabase;

    internal static string GetValidatedConnectionString()
    {
        var expectedDatabase = ExpectedDatabase;
        if (!AllowedDatabases.Contains(expectedDatabase, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                $"The requested test database '{expectedDatabase}' is not in the explicit allowlist.");
        }

        var connectionString = Environment.GetEnvironmentVariable("VET360_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            var secrets = new ConfigurationBuilder()
                .AddUserSecrets<IdentityWebApplicationFactory>()
                .Build();
            connectionString = secrets.GetConnectionString("TestConnection");
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "The isolated test connection environment variable or TestConnection User Secret is required.");
        }

        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        if (!string.Equals(connection.Database, expectedDatabase, StringComparison.Ordinal)
            || !string.Equals(connection.Username, ExpectedUser, StringComparison.Ordinal)
            || !string.Equals(connection.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || connection.Port != 5432)
        {
            throw new InvalidOperationException(
                $"Tests require {expectedDatabase} on local PostgreSQL with the dedicated test role.");
        }

        return connectionString;
    }
}
