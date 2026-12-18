using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.Enums;

namespace Vet360.Web.Services;

public sealed class AppointmentService(ApplicationDbContext database) : IAppointmentService
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly AppointmentStatus[] BlockingStatuses =
        [AppointmentStatus.Pending, AppointmentStatus.Approved, AppointmentStatus.Completed];

    public async Task<AppointmentBookingOptions> GetBookingOptionsAsync(string ownerId, CancellationToken cancellationToken = default)
        => new(
            await database.Pets.AsNoTracking().Where(x => x.OwnerId == ownerId).OrderBy(x => x.Name)
                .Select(x => new AppointmentOption(x.Id, x.Name)).ToListAsync(cancellationToken),
            await database.Services.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
                .Select(x => new AppointmentOption(x.Id, x.Name + " — " + x.DurationMinutes + " dk — " + x.Price + " TL")).ToListAsync(cancellationToken));

    public async Task<IReadOnlyList<AppointmentOption>> GetVeterinariansAsync(int serviceId, CancellationToken cancellationToken = default)
        => await database.VeterinarianServices.AsNoTracking()
            .Where(x => x.ServiceId == serviceId && x.Service.IsActive && x.Veterinarian.IsActive)
            .OrderBy(x => x.Veterinarian.ApplicationUser.FirstName).ThenBy(x => x.Veterinarian.ApplicationUser.LastName)
            .Select(x => new AppointmentOption(x.VeterinarianId,
                x.Veterinarian.ApplicationUser.FirstName + " " + x.Veterinarian.ApplicationUser.LastName))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AppointmentSlot>> GetAvailableSlotsAsync(int serviceId, int veterinarianId, DateOnly date, int? excludingAppointmentId = null, CancellationToken cancellationToken = default)
    {
        var service = await database.Services.AsNoTracking().FirstOrDefaultAsync(x => x.Id == serviceId && x.IsActive, cancellationToken);
        var veterinarian = await database.Veterinarians.AsNoTracking().FirstOrDefaultAsync(x => x.Id == veterinarianId && x.IsActive, cancellationToken);
        if (service is null || veterinarian is null || !await database.VeterinarianServices.AnyAsync(x => x.ServiceId == serviceId && x.VeterinarianId == veterinarianId, cancellationToken)) return [];
        var clinic = await database.ClinicWorkingHours.AsNoTracking().FirstOrDefaultAsync(x => x.ClinicId == veterinarian.ClinicId && x.DayOfWeek == date.DayOfWeek, cancellationToken);
        var availability = await database.VeterinarianAvailabilities.AsNoTracking().FirstOrDefaultAsync(x => x.VeterinarianId == veterinarianId && x.DayOfWeek == date.DayOfWeek, cancellationToken);
        if (clinic is null || clinic.IsClosed || availability is null) return [];
        var start = clinic.StartTime > availability.StartTime ? clinic.StartTime : availability.StartTime;
        var end = clinic.EndTime < availability.EndTime ? clinic.EndTime : availability.EndTime;
        var dayStartUtc = ToUtc(date, start);
        var dayEndUtc = ToUtc(date, end);
        if (dayEndUtc <= DateTimeOffset.UtcNow) return [];
        var existing = await database.Appointments.AsNoTracking()
            .Where(x => x.VeterinarianId == veterinarianId && BlockingStatuses.Contains(x.Status)
                && x.StartDateTime < dayEndUtc && dayStartUtc < x.EndDateTime
                && (!excludingAppointmentId.HasValue || x.Id != excludingAppointmentId.Value))
            .Select(x => new { x.StartDateTime, x.EndDateTime }).ToListAsync(cancellationToken);
        var slots = new List<AppointmentSlot>();
        for (var time = start; time.AddMinutes(service.DurationMinutes) <= end; time = time.AddMinutes(15))
        {
            var slotStart = ToUtc(date, time); var slotEnd = slotStart.AddMinutes(service.DurationMinutes);
            if (slotStart <= DateTimeOffset.UtcNow || existing.Any(x => x.StartDateTime < slotEnd && slotStart < x.EndDateTime)) continue;
            slots.Add(new AppointmentSlot(time.ToString("HH:mm"), time.ToString("HH:mm")));
        }
        return slots;
    }

    public async Task<AppointmentCommandResult> CreateAsync(string ownerId, int petId, int serviceId, int veterinarianId, DateOnly date, TimeOnly time, CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAppointmentAsync(database, petId, veterinarianId, cancellationToken);
        if (!await database.Pets.AnyAsync(x => x.Id == petId && x.OwnerId == ownerId, cancellationToken)) return await Fail(transaction, "Evcil hayvan bulunamadı.", cancellationToken);
        var service = await database.Services.FirstOrDefaultAsync(x => x.Id == serviceId && x.IsActive, cancellationToken);
        if (service is null || !await database.VeterinarianServices.AnyAsync(x => x.VeterinarianId == veterinarianId && x.ServiceId == serviceId && x.Veterinarian.IsActive, cancellationToken)) return await Fail(transaction, "Hizmet veya veteriner uygun değil.", cancellationToken);
        var slots = await GetAvailableSlotsAsync(serviceId, veterinarianId, date, null, cancellationToken);
        if (!slots.Any(x => x.Value == time.ToString("HH:mm"))) return await Fail(transaction, "Seçilen saat artık uygun değil.", cancellationToken);
        var start = ToUtc(date, time); var end = start.AddMinutes(service.DurationMinutes);
        if (await HasConflict(petId, veterinarianId, start, end, null, cancellationToken)) return await Fail(transaction, "Randevu saati çakışıyor.", cancellationToken);
        var appointment = new Appointment { PetId = petId, ServiceId = serviceId, VeterinarianId = veterinarianId, StartDateTime = start, EndDateTime = end, DurationMinutes = service.DurationMinutes, Price = service.Price, Status = AppointmentStatus.Pending, CreatedAt = DateTimeOffset.UtcNow };
        database.Appointments.Add(appointment); await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
        return new(true, null, appointment.Id);
    }

    public async Task<AppointmentCommandResult> UpdateAsync(AppointmentActor actor, int id, int petId, int serviceId, int veterinarianId, DateOnly date, TimeOnly time, CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var appointment = await AuthorizedQuery(actor).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (appointment is null) return await Fail(transaction, "Randevu bulunamadı.", cancellationToken);
        if (actor.Role != RoleNames.Member || appointment.Pet.OwnerId != actor.UserId || appointment.Status != AppointmentStatus.Pending)
            return await Fail(transaction, "Yalnız kendi onay bekleyen randevunuzu düzenleyebilirsiniz.", cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAppointmentsAsync(database,
            [(appointment.PetId, appointment.VeterinarianId), (petId, veterinarianId)], cancellationToken);
        await database.Entry(appointment).ReloadAsync(cancellationToken);
        if (appointment.Status != AppointmentStatus.Pending)
            return await Fail(transaction, "Randevu artık düzenlenemez.", cancellationToken);
        if (!await database.Pets.AnyAsync(x => x.Id == petId && x.OwnerId == actor.UserId, cancellationToken))
            return await Fail(transaction, "Evcil hayvan bulunamadı.", cancellationToken);
        var service = await database.Services.FirstOrDefaultAsync(x => x.Id == serviceId && x.IsActive, cancellationToken);
        if (service is null || !await database.VeterinarianServices.AnyAsync(x => x.VeterinarianId == veterinarianId && x.ServiceId == serviceId && x.Veterinarian.IsActive, cancellationToken))
            return await Fail(transaction, "Hizmet veya veteriner uygun değil.", cancellationToken);
        var slots = await GetAvailableSlotsAsync(serviceId, veterinarianId, date, id, cancellationToken);
        if (!slots.Any(x => x.Value == time.ToString("HH:mm")))
            return await Fail(transaction, "Seçilen saat artık uygun değil.", cancellationToken);
        var start = ToUtc(date, time); var end = start.AddMinutes(service.DurationMinutes);
        if (await HasConflict(petId, veterinarianId, start, end, id, cancellationToken))
            return await Fail(transaction, "Randevu saati çakışıyor.", cancellationToken);
        appointment.PetId = petId; appointment.ServiceId = serviceId; appointment.VeterinarianId = veterinarianId;
        appointment.StartDateTime = start; appointment.EndDateTime = end;
        appointment.DurationMinutes = service.DurationMinutes; appointment.Price = service.Price;
        await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
        return new(true, null, id);
    }

    public async Task<AppointmentCommandResult> DeleteAsync(AppointmentActor actor, int id, CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var appointment = await AuthorizedQuery(actor).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (appointment is null) return await Fail(transaction, "Randevu bulunamadı.", cancellationToken);
        var isOwner = actor.Role == RoleNames.Member && appointment.Pet.OwnerId == actor.UserId;
        if (actor.Role != RoleNames.Admin && !isOwner)
            return await Fail(transaction, "Bu randevuyu silme yetkiniz yok.", cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAppointmentAsync(database, appointment.PetId, appointment.VeterinarianId, cancellationToken);
        await database.Entry(appointment).ReloadAsync(cancellationToken);
        if (appointment.Status is not (AppointmentStatus.Pending or AppointmentStatus.Rejected or AppointmentStatus.Cancelled))
            return await Fail(transaction, "Onaylanmış veya tamamlanmış randevu silinemez.", cancellationToken);
        database.Appointments.Remove(appointment);
        await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
        return new(true, null, id);
    }

    public async Task<IReadOnlyList<AppointmentItem>> ListAsync(AppointmentActor actor, AppointmentFilter? filter = null, CancellationToken cancellationToken = default)
    {
        var query = AuthorizedQuery(actor).AsNoTracking();
        if (filter?.Date is { } date)
        {
            var start = ToUtc(date, TimeOnly.MinValue);
            query = filter.EndDate.HasValue
                ? query.Where(x => x.StartDateTime >= start)
                : query.Where(x => x.StartDateTime >= start && x.StartDateTime < start.AddDays(1));
        }
        if (filter?.EndDate is { } endDate)
        {
            var end = ToUtc(endDate.AddDays(1), TimeOnly.MinValue);
            query = query.Where(x => x.StartDateTime < end);
        }
        if (filter?.VeterinarianId is { } veterinarianId) query = query.Where(x => x.VeterinarianId == veterinarianId);
        if (filter?.ServiceId is { } serviceId) query = query.Where(x => x.ServiceId == serviceId);
        if (filter?.Status is { } status) query = query.Where(x => x.Status == status);
        return await Project(query.OrderByDescending(x => x.StartDateTime)).ToListAsync(cancellationToken);
    }

    public Task<AppointmentItem?> GetAsync(AppointmentActor actor, int id, CancellationToken cancellationToken = default)
        => Project(AuthorizedQuery(actor).AsNoTracking().Where(x => x.Id == id)).FirstOrDefaultAsync(cancellationToken);

    public async Task<AppointmentCommandResult> ChangeStatusAsync(AppointmentActor actor, int id, AppointmentStatus target, CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var appointment = await AuthorizedQuery(actor).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (appointment is null) return await Fail(transaction, "Randevu bulunamadı.", cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAppointmentAsync(database, appointment.PetId, appointment.VeterinarianId, cancellationToken);
        await database.Entry(appointment).ReloadAsync(cancellationToken);
        var allowed = appointment.Status switch { AppointmentStatus.Pending => target is AppointmentStatus.Approved or AppointmentStatus.Rejected or AppointmentStatus.Cancelled, AppointmentStatus.Approved => target == AppointmentStatus.Cancelled, _ => false };
        var isAdmin = actor.Role == RoleNames.Admin; var isVet = actor.Role == RoleNames.Veterinarian && appointment.Veterinarian.ApplicationUserId == actor.UserId; var isMember = actor.Role == RoleNames.Member && appointment.Pet.OwnerId == actor.UserId;
        if (!allowed || target is AppointmentStatus.Approved or AppointmentStatus.Rejected && !(isAdmin || isVet) || target == AppointmentStatus.Cancelled && !(isAdmin || isMember)) return await Fail(transaction, "Bu durum değişikliğine yetkiniz yok.", cancellationToken);
        if (target == AppointmentStatus.Approved)
        {
            var local = TimeZoneInfo.ConvertTime(appointment.StartDateTime, Istanbul);
            var slots = await GetAvailableSlotsAsync(appointment.ServiceId, appointment.VeterinarianId,
                DateOnly.FromDateTime(local.DateTime), appointment.Id, cancellationToken);
            if (appointment.StartDateTime <= DateTimeOffset.UtcNow
                || !slots.Any(x => x.Value == TimeOnly.FromDateTime(local.DateTime).ToString("HH:mm"))
                || await HasConflict(appointment.PetId, appointment.VeterinarianId, appointment.StartDateTime, appointment.EndDateTime, appointment.Id, cancellationToken))
                return await Fail(transaction, "Randevu artık onaylanamaz.", cancellationToken);
        }
        if (target == AppointmentStatus.Cancelled && isMember && appointment.StartDateTime <= DateTimeOffset.UtcNow) return await Fail(transaction, "Geçmiş randevu iptal edilemez.", cancellationToken);
        appointment.Status = target; await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); return new(true, null, id);
    }

    public async Task<AppointmentCommandResult> CompleteAsync(AppointmentActor actor, int id, string notes, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(notes) || notes.Trim().Length > 4000) return new(false, "Muayene notu zorunludur.");
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var appointment = await database.Appointments.Include(x => x.Veterinarian).Include(x => x.ExaminationNote).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (appointment is null || actor.Role != RoleNames.Veterinarian || appointment.Veterinarian.ApplicationUserId != actor.UserId || !appointment.Veterinarian.IsActive) return await Fail(transaction, "Randevu bulunamadı.", cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAppointmentAsync(database, appointment.PetId, appointment.VeterinarianId, cancellationToken);
        if (appointment.Status != AppointmentStatus.Approved || appointment.StartDateTime > DateTimeOffset.UtcNow || appointment.ExaminationNote is not null) return await Fail(transaction, "Muayene kaydı oluşturulamaz.", cancellationToken);
        database.ExaminationNotes.Add(new ExaminationNote { AppointmentId = id, Notes = notes.Trim(), CreatedAt = DateTimeOffset.UtcNow }); appointment.Status = AppointmentStatus.Completed;
        await database.SaveChangesAsync(cancellationToken); await transaction.CommitAsync(cancellationToken); return new(true, null, id);
    }

    private IQueryable<Appointment> AuthorizedQuery(AppointmentActor actor)
    {
        var query = database.Appointments.Include(x => x.Pet).Include(x => x.Service).Include(x => x.Veterinarian).ThenInclude(x => x.ApplicationUser).Include(x => x.ExaminationNote);
        return actor.Role switch { RoleNames.Admin => query, RoleNames.Member => query.Where(x => x.Pet.OwnerId == actor.UserId), RoleNames.Veterinarian => query.Where(x => x.Veterinarian.ApplicationUserId == actor.UserId && x.Veterinarian.IsActive), _ => query.Where(_ => false) };
    }

    private static IQueryable<AppointmentItem> Project(IQueryable<Appointment> query) => query.Select(x => new AppointmentItem(x.Id, x.PetId, x.ServiceId, x.VeterinarianId, x.Pet.Name, x.Service.Name, x.Veterinarian.ApplicationUser.FirstName + " " + x.Veterinarian.ApplicationUser.LastName, x.StartDateTime, x.EndDateTime, x.DurationMinutes, x.Price, x.Status, x.Pet.OwnerId, x.Veterinarian.ApplicationUserId, x.ExaminationNote == null ? null : x.ExaminationNote.Notes));
    private Task<bool> HasConflict(int petId, int veterinarianId, DateTimeOffset start, DateTimeOffset end, int? excludingId, CancellationToken ct) => database.Appointments.AnyAsync(x => BlockingStatuses.Contains(x.Status) && (!excludingId.HasValue || x.Id != excludingId) && (x.VeterinarianId == veterinarianId || x.PetId == petId) && x.StartDateTime < end && start < x.EndDateTime, ct);
    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time) => new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified), Istanbul), TimeSpan.Zero);
    private static async Task<AppointmentCommandResult> Fail(Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction, string error, CancellationToken ct) { await transaction.RollbackAsync(ct); return new(false, error); }
}
