using System.ComponentModel.DataAnnotations;
using Vet360.Web.Models.Enums;
using Vet360.Web.Services;

namespace Vet360.Web.Models.ViewModels;

public sealed class AppointmentCreateViewModel
{
    [Range(1, int.MaxValue)] public int PetId { get; set; }
    [Range(1, int.MaxValue)] public int ServiceId { get; set; }
    [Range(1, int.MaxValue)] public int VeterinarianId { get; set; }
    [Required, DataType(DataType.Date)] public DateOnly? Date { get; set; }
    [Required] public TimeOnly? Time { get; set; }
    public IReadOnlyList<AppointmentOption> Pets { get; set; } = [];
    public IReadOnlyList<AppointmentOption> Services { get; set; } = [];
}

public sealed class AppointmentListViewModel
{
    public IReadOnlyList<AppointmentItem> Appointments { get; set; } = [];
    public DateOnly? Date { get; set; }
    public int? VeterinarianId { get; set; }
    public int? ServiceId { get; set; }
    public AppointmentStatus? Status { get; set; }
    public IReadOnlyList<AppointmentOption> Veterinarians { get; set; } = [];
    public IReadOnlyList<AppointmentOption> Services { get; set; } = [];
}

public sealed class ExaminationCreateViewModel
{
    public int AppointmentId { get; set; }
    [Required, StringLength(4000)] public string Notes { get; set; } = string.Empty;
}
