using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Security;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AdminVeterinariansController(
    ApplicationDbContext database,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    ILogger<AdminVeterinariansController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, bool? active, string? sort)
    {
        var query = database.Veterinarians.AsNoTracking()
            .Include(veterinarian => veterinarian.ApplicationUser)
            .Include(veterinarian => veterinarian.VeterinarianSpecializations)
                .ThenInclude(mapping => mapping.Specialization)
            .AsSplitQuery();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(veterinarian =>
                EF.Functions.ILike(veterinarian.ApplicationUser.FirstName, $"%{term}%")
                || EF.Functions.ILike(veterinarian.ApplicationUser.LastName, $"%{term}%"));
        }

        if (active.HasValue)
        {
            query = query.Where(veterinarian => veterinarian.IsActive == active.Value);
        }

        query = sort switch
        {
            "name-desc" => query.OrderByDescending(veterinarian => veterinarian.ApplicationUser.LastName)
                .ThenByDescending(veterinarian => veterinarian.ApplicationUser.FirstName),
            "title" => query.OrderBy(veterinarian => veterinarian.ProfessionalTitle)
                .ThenBy(veterinarian => veterinarian.ApplicationUser.LastName),
            "title-desc" => query.OrderByDescending(veterinarian => veterinarian.ProfessionalTitle)
                .ThenBy(veterinarian => veterinarian.ApplicationUser.LastName),
            "status" => query.OrderByDescending(veterinarian => veterinarian.IsActive)
                .ThenBy(veterinarian => veterinarian.ApplicationUser.LastName),
            _ => query.OrderBy(veterinarian => veterinarian.ApplicationUser.LastName)
                .ThenBy(veterinarian => veterinarian.ApplicationUser.FirstName)
        };

        var rows = await query.ToListAsync();
        return View(new VeterinarianIndexViewModel
        {
            Search = search,
            Active = active,
            Sort = sort,
            Veterinarians = rows.Select(veterinarian => new VeterinarianListItemViewModel
            {
                Id = veterinarian.Id,
                FirstName = veterinarian.ApplicationUser.FirstName,
                LastName = veterinarian.ApplicationUser.LastName,
                Email = veterinarian.ApplicationUser.Email ?? string.Empty,
                ProfessionalTitle = veterinarian.ProfessionalTitle,
                IsActive = veterinarian.IsActive,
                Specializations = veterinarian.VeterinarianSpecializations
                    .Select(mapping => mapping.Specialization.Name)
                    .OrderBy(name => name)
                    .ToList()
            }).ToList()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var veterinarian = await LoadDetailsAsync(id);
        return veterinarian is null ? NotFound() : View(await ToDetailsViewModelAsync(veterinarian));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        if (!await HasClinicAsync())
        {
            TempData["Error"] = "Veteriner eklemeden önce klinik bilgilerini oluşturun.";
            return RedirectToAction(nameof(AdminController.Clinic), "Admin");
        }

        return View(new VeterinarianCreateViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);

        var clinic = await database.Clinics.AsNoTracking()
            .OrderBy(candidate => candidate.Id)
            .FirstOrDefaultAsync();
        if (clinic is null)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Veteriner eklemeden önce klinik bilgilerini oluşturun.";
            return RedirectToAction(nameof(AdminController.Clinic), "Admin");
        }

        var email = model.Email.Trim();
        if (string.Equals(email, DemoAdminDefaults.Email, StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi veteriner hesabı için kullanılamaz.");
            return View(model);
        }

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi başka bir hesaba bağlı.");
            return View(model);
        }

        if (!await roleManager.RoleExistsAsync(RoleNames.Veterinarian))
        {
            await transaction.RollbackAsync();
            logger.LogError("The Veterinarian role is missing during account creation.");
            ModelState.AddModelError(string.Empty, "Veteriner rolü bulunamadığı için hesap oluşturulamadı.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            PhoneNumber = NormalizeOptional(model.PhoneNumber),
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim()
        };

        var createResult = await userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(createResult);
            return View(model);
        }

        IdentityResult roleResult;
        try
        {
            roleResult = await userManager.AddToRoleAsync(user, RoleNames.Veterinarian);
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Veterinarian role assignment failed for user {UserId}.", user.Id);
            ModelState.AddModelError(string.Empty, "Veteriner rolü atanamadığı için hesap oluşturulamadı.");
            return View(model);
        }

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(roleResult);
            return View(model);
        }

        database.Veterinarians.Add(new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = user.Id,
            ProfessionalTitle = model.ProfessionalTitle.Trim(),
            Description = NormalizeOptional(model.Description),
            IsActive = true
        });

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Veterinarian profile creation failed.");
            ModelState.AddModelError(string.Empty, "Veteriner hesabı oluşturulamadı. Bilgileri kontrol edin.");
            return View(model);
        }

        TempData["Success"] = "Veteriner hesabı ve profili oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var veterinarian = await database.Veterinarians.AsNoTracking()
            .Include(candidate => candidate.ApplicationUser)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (veterinarian is null)
        {
            return NotFound();
        }

        return View(new VeterinarianEditViewModel
        {
            Id = veterinarian.Id,
            FirstName = veterinarian.ApplicationUser.FirstName,
            LastName = veterinarian.ApplicationUser.LastName,
            Email = veterinarian.ApplicationUser.Email ?? string.Empty,
            PhoneNumber = veterinarian.ApplicationUser.PhoneNumber,
            ProfessionalTitle = veterinarian.ProfessionalTitle,
            Description = veterinarian.Description,
            IsActive = veterinarian.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianEditViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var veterinarian = await database.Veterinarians
            .Include(candidate => candidate.ApplicationUser)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (veterinarian is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var email = model.Email.Trim();
        if (string.Equals(email, DemoAdminDefaults.Email, StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi veteriner hesabı için kullanılamaz.");
            return View(model);
        }

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null && existingUser.Id != veterinarian.ApplicationUserId)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi başka bir hesaba bağlı.");
            return View(model);
        }

        var user = veterinarian.ApplicationUser;
        user.FirstName = model.FirstName.Trim();
        user.LastName = model.LastName.Trim();
        if (!string.Equals(user.Email, email, StringComparison.Ordinal))
        {
            var emailResult = await userManager.SetEmailAsync(user, email);
            if (!emailResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(emailResult);
                return View(model);
            }
        }

        if (!string.Equals(user.UserName, email, StringComparison.Ordinal))
        {
            var userNameResult = await userManager.SetUserNameAsync(user, email);
            if (!userNameResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(userNameResult);
                return View(model);
            }
        }

        var phoneNumber = NormalizeOptional(model.PhoneNumber);
        if (!string.Equals(user.PhoneNumber, phoneNumber, StringComparison.Ordinal))
        {
            var phoneResult = await userManager.SetPhoneNumberAsync(user, phoneNumber);
            if (!phoneResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(phoneResult);
                return View(model);
            }
        }

        veterinarian.ProfessionalTitle = model.ProfessionalTitle.Trim();
        veterinarian.Description = NormalizeOptional(model.Description);
        veterinarian.IsActive = model.IsActive;

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Veterinarian profile update failed for {VeterinarianId}.", id);
            ModelState.AddModelError(string.Empty, "Veteriner bilgileri güncellenemedi.");
            return View(model);
        }

        TempData["Success"] = "Veteriner bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var veterinarian = await LoadDetailsAsync(id);
        return veterinarian is null ? NotFound() : View(await ToDetailsViewModelAsync(veterinarian));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var veterinarian = await database.Veterinarians
            .Include(candidate => candidate.ApplicationUser)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (veterinarian is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var hasAppointments = await database.Appointments
            .AnyAsync(appointment => appointment.VeterinarianId == id);
        var hasVaccinations = await database.VaccinationRecords
            .AnyAsync(record => record.VeterinarianId == id);
        if (hasAppointments || hasVaccinations)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Geçmiş randevu veya aşı kaydı olan veteriner silinemez. Veterineri pasife alabilirsiniz.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        var roles = await userManager.GetRolesAsync(veterinarian.ApplicationUser);
        var hasPets = await database.Pets
            .AnyAsync(pet => pet.OwnerId == veterinarian.ApplicationUserId);
        if (hasPets || roles.Count != 1 || !roles.Contains(RoleNames.Veterinarian, StringComparer.Ordinal))
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Başka role veya evcil hayvan kaydına bağlı hesap korunuyor. Veterineri pasife alabilirsiniz.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        database.Veterinarians.Remove(veterinarian);
        try
        {
            await database.SaveChangesAsync();
            var userResult = await userManager.DeleteAsync(veterinarian.ApplicationUser);
            if (!userResult.Succeeded)
            {
                await transaction.RollbackAsync();
                logger.LogWarning(
                    "Veterinarian Identity account deletion failed for {VeterinarianId}: {ErrorCodes}",
                    id,
                    string.Join(", ", userResult.Errors.Select(error => error.Code)));
                TempData["Error"] = "Veteriner hesabı güvenli biçimde silinemedi.";
                return RedirectToAction(nameof(Delete), new { id });
            }

            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogWarning(exception, "Veterinarian deletion was blocked by related records for {VeterinarianId}.", id);
            TempData["Error"] = "İlişkili kayıtlar nedeniyle veteriner silinemedi. Hesabı pasife alabilirsiniz.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["Success"] = "Veteriner profili ve bağımsız hesabı silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Specializations(int id)
    {
        var viewModel = await BuildSpecializationsPageAsync(id);
        return viewModel is null ? NotFound() : View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Specializations(int id, VeterinarianSpecializationsViewModel model)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var veterinarian = await database.Veterinarians
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (veterinarian is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var selectedIds = (model.SpecializationIds ?? []).Distinct().ToArray();
        if (selectedIds.Any(selectedId => selectedId <= 0))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Geçersiz uzmanlık alanı seçildi.");
            return await ReturnSpecializationsFormAsync(id, selectedIds);
        }

        var validIds = await database.Specializations.AsNoTracking()
            .Where(specialization => selectedIds.Contains(specialization.Id))
            .Select(specialization => specialization.Id)
            .ToListAsync();
        if (validIds.Count != selectedIds.Length)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Seçilen uzmanlık alanlarından biri bulunamadı.");
            return await ReturnSpecializationsFormAsync(id, selectedIds);
        }

        var existing = await database.VeterinarianSpecializations
            .Where(mapping => mapping.VeterinarianId == id)
            .ToListAsync();
        database.VeterinarianSpecializations.RemoveRange(
            existing.Where(mapping => !selectedIds.Contains(mapping.SpecializationId)));

        var existingIds = existing.Select(mapping => mapping.SpecializationId).ToHashSet();
        foreach (var specializationId in selectedIds.Where(selectedId => !existingIds.Contains(selectedId)))
        {
            database.VeterinarianSpecializations.Add(new VeterinarianSpecialization
            {
                VeterinarianId = id,
                SpecializationId = specializationId
            });
        }

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Veterinarian specialization update failed for {VeterinarianId}.", id);
            ModelState.AddModelError(string.Empty, "Uzmanlık ilişkileri güncellenemedi.");
            return await ReturnSpecializationsFormAsync(id, selectedIds);
        }

        TempData["Success"] = "Veteriner uzmanlıkları güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Services(int id)
    {
        var viewModel = await BuildServicesViewModelAsync(id);
        return viewModel is null ? NotFound() : View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Services(int id, VeterinarianServicesViewModel model)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var veterinarian = await database.Veterinarians
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (veterinarian is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var selectedIds = (model.ServiceIds ?? []).Distinct().ToArray();
        if (selectedIds.Any(selectedId => selectedId <= 0))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Geçersiz hizmet seçildi.");
            return await ReturnServicesFormAsync(id, selectedIds);
        }

        var services = await database.Services.AsNoTracking()
            .Where(service => service.ClinicId == veterinarian.ClinicId && selectedIds.Contains(service.Id))
            .ToListAsync();
        if (services.Count != selectedIds.Length)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Seçilen hizmetlerden biri bulunamadı veya başka kliniğe ait.");
            return await ReturnServicesFormAsync(id, selectedIds);
        }

        var existing = await database.VeterinarianServices
            .Where(mapping => mapping.VeterinarianId == id)
            .ToListAsync();
        var existingIds = existing.Select(mapping => mapping.ServiceId).ToHashSet();
        if (services.Any(service => !service.IsActive && !existingIds.Contains(service.Id)))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Pasif hizmetler yeni eşleştirmeye eklenemez.");
            return await ReturnServicesFormAsync(id, selectedIds);
        }

        database.VeterinarianServices.RemoveRange(
            existing.Where(mapping => !selectedIds.Contains(mapping.ServiceId)));
        foreach (var serviceId in selectedIds.Where(selectedId => !existingIds.Contains(selectedId)))
        {
            database.VeterinarianServices.Add(new VeterinarianService
            {
                VeterinarianId = id,
                ServiceId = serviceId
            });
        }

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Veterinarian service update failed for {VeterinarianId}.", id);
            ModelState.AddModelError(string.Empty, "Hizmet ilişkileri güncellenemedi.");
            return await ReturnServicesFormAsync(id, selectedIds);
        }

        TempData["Success"] = "Veteriner hizmetleri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Availability(int id)
    {
        var viewModel = await BuildAvailabilityViewModelAsync(id);
        return viewModel is null ? NotFound() : View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAvailability(int id, VeterinarianAvailabilityViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var page = await BuildAvailabilityViewModelAsync(id, model);
            return page is null ? NotFound() : View(nameof(Availability), page);
        }

        return await SaveAvailabilityAsync(id, null, model);
    }

    [HttpGet]
    public async Task<IActionResult> EditAvailability(int id, int availabilityId)
    {
        var availability = await database.VeterinarianAvailabilities.AsNoTracking()
            .Include(candidate => candidate.Veterinarian)
                .ThenInclude(veterinarian => veterinarian.ApplicationUser)
            .FirstOrDefaultAsync(candidate =>
                candidate.Id == availabilityId && candidate.VeterinarianId == id);
        if (availability is null)
        {
            return NotFound();
        }

        ViewBag.VeterinarianId = id;
        ViewBag.VeterinarianName = FullName(availability.Veterinarian.ApplicationUser);
        ViewBag.AvailabilityId = availabilityId;
        return View(new VeterinarianAvailabilityViewModel
        {
            DayOfWeek = availability.DayOfWeek,
            StartTime = availability.StartTime,
            EndTime = availability.EndTime
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditAvailability(
        int id,
        int availabilityId,
        VeterinarianAvailabilityViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var veterinarian = await database.Veterinarians.AsNoTracking()
                .Include(candidate => candidate.ApplicationUser)
                .FirstOrDefaultAsync(candidate => candidate.Id == id);
            if (veterinarian is null)
            {
                return NotFound();
            }

            ViewBag.VeterinarianId = id;
            ViewBag.VeterinarianName = FullName(veterinarian.ApplicationUser);
            ViewBag.AvailabilityId = availabilityId;
            return View(model);
        }

        return await SaveAvailabilityAsync(id, availabilityId, model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAvailability(int id, int availabilityId)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var availability = await database.VeterinarianAvailabilities
            .FirstOrDefaultAsync(candidate =>
                candidate.Id == availabilityId && candidate.VeterinarianId == id);
        if (availability is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        database.VeterinarianAvailabilities.Remove(availability);
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Success"] = "Müsaitlik saati silindi.";
        return RedirectToAction(nameof(Availability), new { id });
    }

    private async Task<IActionResult> SaveAvailabilityAsync(
        int veterinarianId,
        int? availabilityId,
        VeterinarianAvailabilityViewModel model)
    {
        if (!Enum.IsDefined(model.DayOfWeek))
        {
            ModelState.AddModelError(nameof(model.DayOfWeek), "Geçerli bir gün seçin.");
        }

        if (!ModelState.IsValid)
        {
            if (availabilityId.HasValue)
            {
                var existing = await database.VeterinarianAvailabilities.AsNoTracking()
                    .Include(candidate => candidate.Veterinarian)
                        .ThenInclude(veterinarian => veterinarian.ApplicationUser)
                    .FirstOrDefaultAsync(candidate =>
                        candidate.Id == availabilityId.Value && candidate.VeterinarianId == veterinarianId);
                if (existing is null)
                {
                    return NotFound();
                }

                ViewBag.VeterinarianId = veterinarianId;
                ViewBag.VeterinarianName = FullName(existing.Veterinarian.ApplicationUser);
                ViewBag.AvailabilityId = availabilityId.Value;
                return View(nameof(EditAvailability), model);
            }

            var invalidPage = await BuildAvailabilityViewModelAsync(veterinarianId, model);
            return invalidPage is null ? NotFound() : View(nameof(Availability), invalidPage);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var veterinarian = await database.Veterinarians
            .Include(candidate => candidate.ApplicationUser)
            .FirstOrDefaultAsync(candidate => candidate.Id == veterinarianId);
        if (veterinarian is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var availability = availabilityId.HasValue
            ? await database.VeterinarianAvailabilities.FirstOrDefaultAsync(candidate =>
                candidate.Id == availabilityId.Value && candidate.VeterinarianId == veterinarianId)
            : null;
        if (availabilityId.HasValue && availability is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var clinicHours = await database.ClinicWorkingHours.AsNoTracking()
            .FirstOrDefaultAsync(hours =>
                hours.ClinicId == veterinarian.ClinicId && hours.DayOfWeek == model.DayOfWeek);
        if (clinicHours is null || clinicHours.IsClosed)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.DayOfWeek), "Kliniğin kapalı olduğu gün için müsaitlik girilemez.");
            return await ReturnAvailabilityFormAsync(veterinarianId, availabilityId, model, veterinarian.ApplicationUser);
        }

        var startTime = model.StartTime!.Value;
        var endTime = model.EndTime!.Value;
        if (startTime < clinicHours.StartTime || endTime > clinicHours.EndTime)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Müsaitlik saatleri klinik çalışma saatlerinin dışına çıkamaz.");
            return await ReturnAvailabilityFormAsync(veterinarianId, availabilityId, model, veterinarian.ApplicationUser);
        }

        var otherAvailabilities = await database.VeterinarianAvailabilities.AsNoTracking()
            .Where(candidate =>
                candidate.VeterinarianId == veterinarianId
                && candidate.DayOfWeek == model.DayOfWeek
                && (!availabilityId.HasValue || candidate.Id != availabilityId.Value))
            .Select(candidate => new { candidate.StartTime, candidate.EndTime })
            .ToListAsync();
        if (otherAvailabilities.Any(existing =>
            startTime < existing.EndTime && endTime > existing.StartTime))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Müsaitlik aralıkları aynı gün içinde çakışamaz.");
            return await ReturnAvailabilityFormAsync(veterinarianId, availabilityId, model, veterinarian.ApplicationUser);
        }

        if (availability is null)
        {
            availability = new VeterinarianAvailability { VeterinarianId = veterinarianId };
            database.VeterinarianAvailabilities.Add(availability);
        }

        availability.DayOfWeek = model.DayOfWeek;
        availability.StartTime = startTime;
        availability.EndTime = endTime;

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Veterinarian availability save failed for {VeterinarianId}.", veterinarianId);
            ModelState.AddModelError(string.Empty, "Müsaitlik saati kaydedilemedi.");
            return await ReturnAvailabilityFormAsync(veterinarianId, availabilityId, model, veterinarian.ApplicationUser);
        }

        TempData["Success"] = availabilityId.HasValue
            ? "Müsaitlik saati güncellendi."
            : "Müsaitlik saati eklendi.";
        return RedirectToAction(nameof(Availability), new { id = veterinarianId });
    }

    private async Task<IActionResult> ReturnAvailabilityFormAsync(
        int veterinarianId,
        int? availabilityId,
        VeterinarianAvailabilityViewModel model,
        ApplicationUser user)
    {
        ViewBag.VeterinarianId = veterinarianId;
        ViewBag.VeterinarianName = FullName(user);
        if (availabilityId.HasValue)
        {
            ViewBag.AvailabilityId = availabilityId.Value;
            return View(nameof(EditAvailability), model);
        }

        var page = await BuildAvailabilityViewModelAsync(veterinarianId, model);
        return page is null ? NotFound() : View(nameof(Availability), page);
    }

    private async Task<VeterinarianSpecializationsViewModel?> BuildSpecializationsPageAsync(
        int veterinarianId,
        int[]? selectedIds = null)
    {
        var veterinarian = await database.Veterinarians.AsNoTracking()
            .Include(candidate => candidate.ApplicationUser)
            .Include(candidate => candidate.VeterinarianSpecializations)
            .FirstOrDefaultAsync(candidate => candidate.Id == veterinarianId);
        if (veterinarian is null)
        {
            return null;
        }

        var currentlySelected = selectedIds?.ToHashSet()
            ?? veterinarian.VeterinarianSpecializations.Select(mapping => mapping.SpecializationId).ToHashSet();
        var options = await database.Specializations.AsNoTracking()
            .OrderBy(specialization => specialization.Name)
            .Select(specialization => new SpecializationOptionViewModel
            {
                Id = specialization.Id,
                Name = specialization.Name,
                IsSelected = currentlySelected.Contains(specialization.Id)
            })
            .ToListAsync();

        return new VeterinarianSpecializationsViewModel
        {
            VeterinarianName = FullName(veterinarian.ApplicationUser),
            SpecializationIds = currentlySelected.ToArray(),
            Options = options
        };
    }

    private async Task<IActionResult> ReturnSpecializationsFormAsync(int id, int[] selectedIds)
    {
        var viewModel = await BuildSpecializationsPageAsync(id, selectedIds);
        return viewModel is null ? NotFound() : View(nameof(Specializations), viewModel);
    }

    private async Task<VeterinarianServicesViewModel?> BuildServicesViewModelAsync(
        int veterinarianId,
        int[]? selectedIds = null)
    {
        var veterinarian = await database.Veterinarians.AsNoTracking()
            .Include(candidate => candidate.ApplicationUser)
            .Include(candidate => candidate.VeterinarianServices)
            .FirstOrDefaultAsync(candidate => candidate.Id == veterinarianId);
        if (veterinarian is null)
        {
            return null;
        }

        var currentlySelected = selectedIds?.ToHashSet()
            ?? veterinarian.VeterinarianServices.Select(mapping => mapping.ServiceId).ToHashSet();
        var options = await database.Services.AsNoTracking()
            .Where(service => service.ClinicId == veterinarian.ClinicId)
            .OrderBy(service => service.Name)
            .Select(service => new VeterinarianServiceOptionViewModel
            {
                Id = service.Id,
                Name = service.Name,
                IsActive = service.IsActive,
                IsAssigned = currentlySelected.Contains(service.Id)
            })
            .ToListAsync();

        return new VeterinarianServicesViewModel
        {
            VeterinarianName = FullName(veterinarian.ApplicationUser),
            ServiceIds = currentlySelected.ToArray(),
            Options = options
        };
    }

    private async Task<IActionResult> ReturnServicesFormAsync(int id, int[] selectedIds)
    {
        var viewModel = await BuildServicesViewModelAsync(id, selectedIds);
        return viewModel is null ? NotFound() : View(nameof(Services), viewModel);
    }

    private async Task<VeterinarianAvailabilityPageViewModel?> BuildAvailabilityViewModelAsync(
        int veterinarianId,
        VeterinarianAvailabilityViewModel? input = null)
    {
        var veterinarian = await database.Veterinarians.AsNoTracking()
            .Include(candidate => candidate.ApplicationUser)
            .FirstOrDefaultAsync(candidate => candidate.Id == veterinarianId);
        if (veterinarian is null)
        {
            return null;
        }

        var availabilities = await database.VeterinarianAvailabilities.AsNoTracking()
            .Where(availability => availability.VeterinarianId == veterinarianId)
            .OrderBy(availability => availability.DayOfWeek)
            .ThenBy(availability => availability.StartTime)
            .Select(availability => new VeterinarianAvailabilityListItemViewModel
            {
                Id = availability.Id,
                DayOfWeek = availability.DayOfWeek,
                DayName = GetTurkishDayName(availability.DayOfWeek),
                StartTime = availability.StartTime,
                EndTime = availability.EndTime
            })
            .ToListAsync();

        return new VeterinarianAvailabilityPageViewModel
        {
            VeterinarianId = veterinarian.Id,
            VeterinarianName = FullName(veterinarian.ApplicationUser),
            NewAvailability = input ?? new VeterinarianAvailabilityViewModel(),
            Availabilities = availabilities
        };
    }

    private async Task<bool> HasClinicAsync()
        => await database.Clinics.AsNoTracking().AnyAsync();

    private async Task<Veterinarian?> LoadDetailsAsync(int id)
    {
        return await database.Veterinarians.AsNoTracking()
            .Include(veterinarian => veterinarian.ApplicationUser)
            .Include(veterinarian => veterinarian.Clinic)
            .Include(veterinarian => veterinarian.VeterinarianSpecializations)
                .ThenInclude(mapping => mapping.Specialization)
            .Include(veterinarian => veterinarian.VeterinarianServices)
                .ThenInclude(mapping => mapping.Service)
            .Include(veterinarian => veterinarian.Availabilities)
            .AsSplitQuery()
            .FirstOrDefaultAsync(veterinarian => veterinarian.Id == id);
    }

    private async Task<VeterinarianDetailsViewModel> ToDetailsViewModelAsync(Veterinarian veterinarian)
    {
        var hasAppointments = await database.Appointments.AsNoTracking()
            .AnyAsync(appointment => appointment.VeterinarianId == veterinarian.Id);
        var hasVaccinations = await database.VaccinationRecords.AsNoTracking()
            .AnyAsync(record => record.VeterinarianId == veterinarian.Id);

        return new VeterinarianDetailsViewModel
        {
            Id = veterinarian.Id,
            FirstName = veterinarian.ApplicationUser.FirstName,
            LastName = veterinarian.ApplicationUser.LastName,
            Email = veterinarian.ApplicationUser.Email ?? string.Empty,
            PhoneNumber = veterinarian.ApplicationUser.PhoneNumber,
            ProfessionalTitle = veterinarian.ProfessionalTitle,
            Description = veterinarian.Description,
            ClinicName = veterinarian.Clinic.Name,
            IsActive = veterinarian.IsActive,
            HasHistory = hasAppointments || hasVaccinations,
            Specializations = veterinarian.VeterinarianSpecializations
                .Select(mapping => mapping.Specialization.Name)
                .OrderBy(name => name)
                .ToList(),
            Services = veterinarian.VeterinarianServices
                .Select(mapping => new VeterinarianServiceListItemViewModel
                {
                    Id = mapping.ServiceId,
                    Name = mapping.Service.Name,
                    IsActive = mapping.Service.IsActive
                })
                .OrderBy(service => service.Name)
                .ToList(),
            Availabilities = veterinarian.Availabilities
                .Select(availability => new VeterinarianAvailabilityListItemViewModel
                {
                    Id = availability.Id,
                    DayOfWeek = availability.DayOfWeek,
                    DayName = GetTurkishDayName(availability.DayOfWeek),
                    StartTime = availability.StartTime,
                    EndTime = availability.EndTime
                })
                .OrderBy(availability => availability.DayOfWeek)
                .ThenBy(availability => availability.StartTime)
                .ToList()
        };
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            var message = error.Code switch
            {
                "DuplicateEmail" or "DuplicateUserName" => "Bu e-posta adresi başka bir hesaba bağlı.",
                "InvalidEmail" => "Geçerli bir e-posta adresi giriniz.",
                "PasswordTooShort" or "PasswordRequiresDigit" or "PasswordRequiresLower"
                    or "PasswordRequiresUpper" or "PasswordRequiresNonAlphanumeric"
                    => "Parola güçlü parola kurallarını karşılamıyor.",
                _ => "Hesap bilgileri kaydedilemedi."
            };
            ModelState.AddModelError(string.Empty, message);
        }
    }

    private static string FullName(ApplicationUser user)
        => string.Join(' ', new[] { user.FirstName, user.LastName }.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string GetTurkishDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        DayOfWeek.Sunday => "Pazar",
        _ => day.ToString()
    };
}
