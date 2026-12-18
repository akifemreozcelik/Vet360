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
    public IReadOnlyList<AppointmentOption> Veterinarians { get; set; } = [];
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

public sealed class VeterinarianCalendarViewModel
{
    public required DateOnly WeekStart { get; init; }
    public required DateOnly Today { get; init; }
    public IReadOnlyList<VeterinarianCalendarDayViewModel> Days { get; init; } = [];
}

public sealed class VeterinarianCalendarDayViewModel
{
    public required DateOnly Date { get; init; }
    public required string DayName { get; init; }
    public IReadOnlyList<VeterinarianCalendarHoursViewModel> WorkingHours { get; init; } = [];
    public IReadOnlyList<AppointmentItem> Appointments { get; init; } = [];
}

public sealed record VeterinarianCalendarHoursViewModel(TimeOnly StartTime, TimeOnly EndTime);

public static class AppointmentStatusDisplay
{
    public static string ToTurkishText(this AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Onay Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };
}

public sealed class ExaminationCreateViewModel
{
    public int AppointmentId { get; set; }
    [Required, StringLength(4000)] public string Notes { get; set; } = string.Empty;
}
