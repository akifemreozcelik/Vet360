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
        await AcquireAppointmentsAsync(database, [(petId, veterinarianId)], cancellationToken);
    }

    public static async Task AcquireAppointmentsAsync(
        ApplicationDbContext database,
        IEnumerable<(int PetId, int VeterinarianId)> resources,
        CancellationToken cancellationToken = default)
    {
        var keys = resources.SelectMany(resource => new[]
            {
                ((long)36061 << 32) | (uint)resource.PetId,
                ((long)36062 << 32) | (uint)resource.VeterinarianId
            })
            .Distinct()
            .OrderBy(key => key)
            .ToArray();
        foreach (var key in keys)
        {
            await database.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({key})", cancellationToken);
        }
    }
}
