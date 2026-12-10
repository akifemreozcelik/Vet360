namespace Vet360.Web.Models.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalServices { get; set; }
    public int ActiveServices { get; set; }
    public int TotalVeterinarians { get; set; }
    public int TotalPets { get; set; }
    public int TotalAppointments { get; set; }
    public int PendingAppointments { get; set; }
}
