using System.ComponentModel;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Mcp;

[McpServerToolType]
public sealed class Vet360McpTools
{
    [McpServerTool(Name = "uygun_saatler", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Seçilen aktif veteriner ve hizmet için uygun randevu saatlerini güvenli biçimde listeler.")]
    public static async Task<object> AvailableSlots(
        int veterinarianId, int serviceId, DateOnly date, int? petId,
        IServiceProvider services, CancellationToken cancellationToken)
    {
        var (user, userId) = CurrentUser(services);
        if (!user.IsInRole(RoleNames.Member)) return Error("Bu araç yalnız üyelere açıktır.");
        var database = services.GetRequiredService<ApplicationDbContext>();
        if (petId.HasValue && !await database.Pets.AsNoTracking().AnyAsync(x => x.Id == petId && x.OwnerId == userId, cancellationToken))
            return Error("Evcil hayvan bulunamadı.");
        var service = await database.Services.AsNoTracking().Where(x => x.Id == serviceId && x.IsActive)
            .Select(x => new { x.Name, x.DurationMinutes }).FirstOrDefaultAsync(cancellationToken);
        if (service is null || date < IstanbulDate.Today) return Error("Hizmet veya tarih uygun değil.");
        var slots = await services.GetRequiredService<IAppointmentService>()
            .GetAvailableSlotsAsync(serviceId, veterinarianId, date, null, cancellationToken);
        return new { success = true, service = service.Name, durationMinutes = service.DurationMinutes,
            date, slots = slots.Select(x => x.Value).ToArray(), note = "Saatler Europe/Istanbul zaman dilimindedir." };
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Kimliği doğrulanmış üyenin kendi evcil hayvanlarının aşı takvimini gösterir.")]
    public static async Task<object> VaccinationScheduleTool(
        int? petId, IServiceProvider services, CancellationToken cancellationToken)
    {
        var (user, userId) = CurrentUser(services);
        if (!user.IsInRole(RoleNames.Member)) return Error("Bu araç yalnız üyelere açıktır.");
        var database = services.GetRequiredService<ApplicationDbContext>();
        if (petId.HasValue && !await database.Pets.AsNoTracking().AnyAsync(x => x.Id == petId && x.OwnerId == userId, cancellationToken))
            return Error("Evcil hayvan bulunamadı.");
        var query = database.VaccinationRecords.AsNoTracking().Where(x => x.Pet.OwnerId == userId);
        if (petId.HasValue) query = query.Where(x => x.PetId == petId);
        var records = await query.Select(x => new VaccinationListItemViewModel
        {
            Id = x.Id, PetId = x.PetId, PetName = x.Pet.Name, VaccineName = x.VaccineName,
            VaccinationDate = x.VaccinationDate, NextDoseDate = x.NextDoseDate,
            VeterinarianName = x.Veterinarian.ApplicationUser.FirstName + " " + x.Veterinarian.ApplicationUser.LastName
        }).ToListAsync(cancellationToken);
        var result = VaccinationSchedule.ApplyStatuses(records, IstanbulDate.Today)
            .Select(x => new { petName = x.PetName, vaccineName = x.VaccineName,
                lastVaccinationDate = x.VaccinationDate, nextDoseDate = x.NextDoseDate, status = x.Status });
        return new { success = true, vaccinations = result };
    }

    [McpServerTool(Name = "randevu_olustur", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Kullanıcı onayı gerektiren yazma işlemidir: üyenin kendi hayvanı için Pending randevu oluşturur.")]
    public static async Task<object> CreateAppointment(
        int petId, int serviceId, int veterinarianId, DateTimeOffset startTime,
        IServiceProvider services, CancellationToken cancellationToken)
    {
        var (user, userId) = CurrentUser(services);
        if (!user.IsInRole(RoleNames.Member)) return Error("Bu araç yalnız üyelere açıktır.");
        var local = TimeZoneInfo.ConvertTime(startTime, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"));
        var appointments = services.GetRequiredService<IAppointmentService>();
        var result = await appointments.CreateAsync(userId, petId, serviceId, veterinarianId,
            DateOnly.FromDateTime(local.DateTime), TimeOnly.FromDateTime(local.DateTime), cancellationToken);
        if (!result.Succeeded) return Error(result.Error ?? "Randevu oluşturulamadı.");
        var item = await appointments.GetAsync(new(userId, RoleNames.Member), result.AppointmentId!.Value, cancellationToken);
        return new { success = true, appointment = new { item!.Id, item.PetName, item.ServiceName,
            item.VeterinarianName, item.StartUtc, item.EndUtc, item.Price, item.Status } };
    }

    private static (ClaimsPrincipal User, string UserId) CurrentUser(IServiceProvider services)
    {
        var user = services.GetRequiredService<IHttpContextAccessor>().HttpContext?.User
            ?? throw new InvalidOperationException("Kimlik doğrulanamadı.");
        return (user, user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Kimlik doğrulanamadı."));
    }

    private static object Error(string message) => new { success = false, error = message };
}
