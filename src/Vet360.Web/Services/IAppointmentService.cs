using Vet360.Web.Models.Enums;

namespace Vet360.Web.Services;

public sealed record AppointmentActor(string UserId, string Role);
public sealed record AppointmentOption(int Id, string Name);
public sealed record AppointmentSlot(string Value, string Label);
public sealed record AppointmentBookingOptions(
    IReadOnlyList<AppointmentOption> Pets,
    IReadOnlyList<AppointmentOption> Services);
public sealed record AppointmentItem(
    int Id, int PetId, int ServiceId, int VeterinarianId, string PetName, string ServiceName, string VeterinarianName,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, int DurationMinutes,
    decimal Price, AppointmentStatus Status, string OwnerId, string VeterinarianUserId,
    string? ExaminationNotes);
public sealed record AppointmentFilter(
    DateOnly? Date,
    int? VeterinarianId,
    int? ServiceId,
    AppointmentStatus? Status,
    DateOnly? EndDate = null);
public sealed record AppointmentCommandResult(bool Succeeded, string? Error, int? AppointmentId = null);

public interface IAppointmentService
{
    Task<AppointmentBookingOptions> GetBookingOptionsAsync(string ownerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppointmentOption>> GetVeterinariansAsync(int serviceId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppointmentSlot>> GetAvailableSlotsAsync(int serviceId, int veterinarianId, DateOnly date, int? excludingAppointmentId = null, CancellationToken cancellationToken = default);
    Task<AppointmentCommandResult> CreateAsync(string ownerId, int petId, int serviceId, int veterinarianId, DateOnly date, TimeOnly time, CancellationToken cancellationToken = default);
    Task<AppointmentCommandResult> UpdateAsync(AppointmentActor actor, int id, int petId, int serviceId, int veterinarianId, DateOnly date, TimeOnly time, CancellationToken cancellationToken = default);
    Task<AppointmentCommandResult> DeleteAsync(AppointmentActor actor, int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppointmentItem>> ListAsync(AppointmentActor actor, AppointmentFilter? filter = null, CancellationToken cancellationToken = default);
    Task<AppointmentItem?> GetAsync(AppointmentActor actor, int id, CancellationToken cancellationToken = default);
    Task<AppointmentCommandResult> ChangeStatusAsync(AppointmentActor actor, int id, AppointmentStatus target, CancellationToken cancellationToken = default);
    Task<AppointmentCommandResult> CompleteAsync(AppointmentActor actor, int id, string notes, CancellationToken cancellationToken = default);
}
