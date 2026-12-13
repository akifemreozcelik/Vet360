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

    public static async Task AcquireAppointmentAsync(
        ApplicationDbContext database,
        int petId,
        int veterinarianId,
        CancellationToken cancellationToken = default)
    {
        var keys = new[]
        {
            ((long)36061 << 32) | (uint)petId,
            ((long)36062 << 32) | (uint)veterinarianId
        };
        Array.Sort(keys);
        foreach (var key in keys)
        {
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({key})", cancellationToken);
        }
    }
}
