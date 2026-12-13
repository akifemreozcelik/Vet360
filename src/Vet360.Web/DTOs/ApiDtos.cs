using System.ComponentModel.DataAnnotations;
using Vet360.Web.Models.Enums;

namespace Vet360.Web.DTOs;

public sealed record ServiceDto(int Id, string Name, int DurationMinutes, decimal Price);
public sealed record VeterinarianDto(int Id, string FullName, string ProfessionalTitle, IReadOnlyList<string> Specializations, IReadOnlyList<string> Services);
public sealed record AvailableSlotDto(string StartTime, string Label);
public sealed record AppointmentDto(int Id, string PetName, string ServiceName, string VeterinarianName, DateTimeOffset StartUtc, DateTimeOffset EndUtc, int DurationMinutes, decimal Price, AppointmentStatus Status);
public sealed record AppointmentDetailDto(int Id, string PetName, string ServiceName, string VeterinarianName, DateTimeOffset StartUtc, DateTimeOffset EndUtc, int DurationMinutes, decimal Price, AppointmentStatus Status, string? ExaminationNotes);

public sealed class CreateAppointmentRequest
{
    [Range(1, int.MaxValue)] public int PetId { get; set; }
    [Range(1, int.MaxValue)] public int ServiceId { get; set; }
    [Range(1, int.MaxValue)] public int VeterinarianId { get; set; }
    [Required] public DateTimeOffset? StartDateTime { get; set; }
}
