using Microsoft.EntityFrameworkCore;

namespace Vet360.Web.Data;

public static class PostgreSqlAdvisoryLocks
{
    public const long AdminManagement = 3606002;

    public static Task AcquireAdminManagementAsync(
        ApplicationDbContext database,
        CancellationToken cancellationToken = default)
    {
        return database.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({AdminManagement})",
            cancellationToken);
    }
}
