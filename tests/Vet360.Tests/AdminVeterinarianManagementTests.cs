using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.Enums;
using Vet360.Web.Security;
using Xunit;

namespace Vet360.Tests;

public class AdminVeterinarianManagementTests(IdentityWebApplicationFactory factory)
    : IClassFixture<IdentityWebApplicationFactory>
{
    private const string TestPassword = "Vet360Test!2026";
    private readonly IdentityWebApplicationFactory factory = factory;

    [Fact]
    public async Task Admin_CreatesVeterinarianAccountWithServerOwnedRoleAndClinic()
    {
        using var client = await LoginAdminAsync();
        var clinic = await EnsureClinicAsync();
        var email = NewEmail();
        using var response = await PostFormAsync(client, "/AdminVeterinarians/Create", new Dictionary<string, string>
        {
            ["FirstName"] = "Ayşe",
            ["LastName"] = "Yılmaz",
            ["Email"] = email,
            ["PhoneNumber"] = "02120000000",
            ["ProfessionalTitle"] = "Veteriner Hekim",
            ["Description"] = "Küçük hayvanlar",
            ["Password"] = TestPassword,
            ["ConfirmPassword"] = TestPassword,
            ["ClinicId"] = "999999",
            ["IsActive"] = "false",
            ["Role"] = RoleNames.Admin
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal(new[] { RoleNames.Veterinarian }, await users.GetRolesAsync(user));
        var profile = await database.Veterinarians.SingleAsync(veterinarian => veterinarian.ApplicationUserId == user.Id);
        Assert.Equal(clinic.Id, profile.ClinicId);
        Assert.True(profile.IsActive);
        Assert.Equal("Veteriner Hekim", profile.ProfessionalTitle);
    }

    [Fact]
    public async Task Admin_RejectsDuplicateEmailForVeterinarianAccount()
    {
        var existing = await CreateUserAsync(RoleNames.Member);
        using var client = await LoginAdminAsync();
        using var response = await PostFormAsync(client, "/AdminVeterinarians/Create", NewVeterinarianForm(existing.Email!));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("başka bir hesaba bağlı", await GetRenderedTextAsync(response));
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(1, await users.Users.CountAsync(user => user.Email == existing.Email));
    }

    [Fact]
    public async Task Admin_RejectsReservedDemoAdministratorEmailForVeterinarian()
    {
        using var client = await LoginAdminAsync();
        using var response = await PostFormAsync(
            client,
            "/AdminVeterinarians/Create",
            NewVeterinarianForm(DemoAdminDefaults.Email));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("kullanılamaz", await GetRenderedTextAsync(response));
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await database.Veterinarians.AnyAsync(veterinarian =>
            veterinarian.ApplicationUser.Email == DemoAdminDefaults.Email));
    }

    [Fact]
    public async Task ConcurrentMemberRegistrationAndVeterinarianCreation_KeepEmailUnique()
    {
        var email = NewEmail();
        using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var admin = await LoginAdminAsync();
        var registration = PostFormAsync(anonymous, "/Account/Register", new Dictionary<string, string>
        {
            ["FirstName"] = "Concurrent",
            ["LastName"] = "Member",
            ["Email"] = email,
            ["Password"] = TestPassword,
            ["ConfirmPassword"] = TestPassword
        });
        var veterinarian = PostFormAsync(admin, "/AdminVeterinarians/Create", NewVeterinarianForm(email));
        using var registrationResponse = await registration;
        using var veterinarianResponse = await veterinarian;

        Assert.Equal(1, new[] { registrationResponse.StatusCode, veterinarianResponse.StatusCode }
            .Count(status => status == HttpStatusCode.Redirect));
        Assert.Equal(1, new[] { registrationResponse.StatusCode, veterinarianResponse.StatusCode }
            .Count(status => status == HttpStatusCode.OK));
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Equal(1, await users.Users.CountAsync(user => user.Email == email));
    }

    [Fact]
    public async Task Admin_UpdatesVeterinarianProfileWithoutChangingItsRole()
    {
        var veterinarian = await CreateVeterinarianAsync();
        using var client = await LoginAdminAsync();
        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Edit/{veterinarian.Id}",
            new Dictionary<string, string>
            {
                ["Id"] = veterinarian.Id.ToString(),
                ["FirstName"] = "Güncel",
                ["LastName"] = "Veteriner",
                ["Email"] = veterinarian.ApplicationUser.Email!,
                ["PhoneNumber"] = "02121111111",
                ["ProfessionalTitle"] = "Uzman Veteriner Hekim",
                ["Description"] = "Güncel açıklama",
                ["IsActive"] = "true",
                ["Role"] = RoleNames.Admin
            });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var updated = await database.Veterinarians
            .Include(candidate => candidate.ApplicationUser)
            .SingleAsync(candidate => candidate.Id == veterinarian.Id);
        Assert.Equal("Güncel", updated.ApplicationUser.FirstName);
        Assert.Equal("Uzman Veteriner Hekim", updated.ProfessionalTitle);
        Assert.Equal(new[] { RoleNames.Veterinarian }, await users.GetRolesAsync(updated.ApplicationUser));
    }

    [Fact]
    public async Task Admin_SpecializationNamesAreTrimmedAndCaseInsensitiveDuplicatesAreRejected()
    {
        using var client = await LoginAdminAsync();
        using var first = await PostFormAsync(client, "/AdminSpecializations/Create", new Dictionary<string, string>
        {
            ["Name"] = "  Kardiyoloji  ",
            ["Description"] = "Kalp sağlığı"
        });
        using var duplicate = await PostFormAsync(client, "/AdminSpecializations/Create", new Dictionary<string, string>
        {
            ["Name"] = "kardiyoloji",
            ["Description"] = "Tekrar"
        });

        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("zaten kayıtlı", await GetRenderedTextAsync(duplicate));
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await database.Specializations.CountAsync(specialization =>
            specialization.Name.ToLower() == "kardiyoloji"));
    }

    [Fact]
    public async Task Admin_CanAssignSpecializationsAndCannotDeleteAnAssignedSpecialization()
    {
        var veterinarian = await CreateVeterinarianAsync();
        var specialization = await CreateSpecializationAsync("Dahiliye");
        using var client = await LoginAdminAsync();
        using var assignment = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Specializations/{veterinarian.Id}",
            new Dictionary<string, string> { ["SpecializationIds"] = specialization.Id.ToString() });

        Assert.Equal(HttpStatusCode.Redirect, assignment.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await database.VeterinarianSpecializations.AnyAsync(mapping =>
            mapping.VeterinarianId == veterinarian.Id && mapping.SpecializationId == specialization.Id));

        using var deletion = await PostFormAsync(
            client,
            $"/AdminSpecializations/Delete/{specialization.Id}",
            new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, deletion.StatusCode);
        Assert.True(await database.Specializations.AnyAsync(item => item.Id == specialization.Id));
    }

    [Fact]
    public async Task Admin_CanEditAndDeleteAnUnassignedSpecialization()
    {
        var specialization = await CreateSpecializationAsync("Göz Hastalıkları");
        using var client = await LoginAdminAsync();
        using var edit = await PostFormAsync(
            client,
            $"/AdminSpecializations/Edit/{specialization.Id}",
            new Dictionary<string, string>
            {
                ["Id"] = specialization.Id.ToString(),
                ["Name"] = "Oftalmoloji",
                ["Description"] = "Göz sağlığı"
            });
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);

        using var delete = await PostFormAsync(
            client,
            $"/AdminSpecializations/Delete/{specialization.Id}",
            new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, delete.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await database.Specializations.AnyAsync(item => item.Id == specialization.Id));
    }

    [Fact]
    public async Task Admin_RejectsUnknownSpecializationIdsWithoutChangingExistingAssignments()
    {
        var veterinarian = await CreateVeterinarianAsync();
        var specialization = await CreateSpecializationAsync("Dermatoloji");
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        database.VeterinarianSpecializations.Add(new VeterinarianSpecialization
        {
            VeterinarianId = veterinarian.Id,
            SpecializationId = specialization.Id
        });
        await database.SaveChangesAsync();

        using var client = await LoginAdminAsync();
        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Specializations/{veterinarian.Id}",
            new Dictionary<string, string> { ["SpecializationIds"] = "2147483000" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await database.VeterinarianSpecializations.AnyAsync(mapping =>
            mapping.VeterinarianId == veterinarian.Id && mapping.SpecializationId == specialization.Id));
    }

    [Fact]
    public async Task Admin_CanAssignActiveServicesButCannotNewlyAssignInactiveServices()
    {
        var veterinarian = await CreateVeterinarianAsync();
        var activeService = await CreateServiceAsync("Aşı");
        var inactiveService = await CreateServiceAsync("Eski Hizmet", isActive: false);
        using var client = await LoginAdminAsync();

        using var assigned = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Services/{veterinarian.Id}",
            new Dictionary<string, string> { ["ServiceIds"] = activeService.Id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, assigned.StatusCode);

        using var rejected = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Services/{veterinarian.Id}",
            new Dictionary<string, string> { ["ServiceIds"] = inactiveService.Id.ToString() });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Contains("Pasif hizmetler", await rejected.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await database.VeterinarianServices.AnyAsync(mapping =>
            mapping.VeterinarianId == veterinarian.Id && mapping.ServiceId == activeService.Id));
        Assert.False(await database.VeterinarianServices.AnyAsync(mapping =>
            mapping.VeterinarianId == veterinarian.Id && mapping.ServiceId == inactiveService.Id));
    }

    [Fact]
    public async Task Availability_RejectsOverlapsAndClosedClinicDays()
    {
        var veterinarian = await CreateVeterinarianAsync();
        await EnsureClinicHoursAsync();
        using var client = await LoginAdminAsync();
        var path = $"/AdminVeterinarians/CreateAvailability/{veterinarian.Id}";
        var getPath = $"/AdminVeterinarians/Availability/{veterinarian.Id}";

        using var outsideHours = await PostFormAsync(
            client,
            path,
            AvailabilityForm(DayOfWeek.Monday, "07:00", "08:30"),
            getPath);
        Assert.Equal(HttpStatusCode.OK, outsideHours.StatusCode);
        Assert.Contains("çalışma saatlerinin dışına", await GetRenderedTextAsync(outsideHours));

        using var first = await PostFormAsync(client, path, AvailabilityForm(DayOfWeek.Monday, "09:00", "12:00"), getPath);
        using var overlap = await PostFormAsync(client, path, AvailabilityForm(DayOfWeek.Monday, "11:00", "13:00"), getPath);
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, overlap.StatusCode);
        Assert.Contains("çakışamaz", await GetRenderedTextAsync(overlap));

        using var adjacent = await PostFormAsync(
            client,
            path,
            AvailabilityForm(DayOfWeek.Monday, "12:00", "13:00"),
            getPath);
        Assert.Equal(HttpStatusCode.Redirect, adjacent.StatusCode);

        await SetClinicDayClosedAsync(DayOfWeek.Tuesday);
        using var closedDay = await PostFormAsync(client, path, AvailabilityForm(DayOfWeek.Tuesday, "10:00", "11:00"), getPath);
        Assert.Equal(HttpStatusCode.OK, closedDay.StatusCode);
        Assert.Contains("kapalı olduğu gün", await GetRenderedTextAsync(closedDay));

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(2, await database.VeterinarianAvailabilities.CountAsync(item =>
            item.VeterinarianId == veterinarian.Id));
    }

    [Fact]
    public async Task Availability_RejectsEditingOrDeletingAnotherVeterinariansSchedule()
    {
        var owner = await CreateVeterinarianAsync();
        var other = await CreateVeterinarianAsync();
        var availability = new VeterinarianAvailability
        {
            VeterinarianId = other.Id,
            DayOfWeek = DayOfWeek.Friday,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(11, 0)
        };
        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            database.VeterinarianAvailabilities.Add(availability);
            await database.SaveChangesAsync();
        }

        using var client = await LoginAdminAsync();
        using var edit = await client.GetAsync(
            $"/AdminVeterinarians/EditAvailability/{owner.Id}?availabilityId={availability.Id}");
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);

        using var delete = await PostFormAsync(
            client,
            $"/AdminVeterinarians/DeleteAvailability/{owner.Id}?availabilityId={availability.Id}",
            new Dictionary<string, string>(),
            $"/AdminVeterinarians/Availability/{owner.Id}");
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        using var verifyScope = factory.Services.CreateScope();
        var verifyDatabase = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await verifyDatabase.VeterinarianAvailabilities.AnyAsync(item => item.Id == availability.Id));
    }

    [Fact]
    public async Task Availability_CanBeEditedAndDeletedThroughAntiforgeryProtectedActions()
    {
        var veterinarian = await CreateVeterinarianAsync();
        await EnsureClinicHoursAsync();
        var availability = new VeterinarianAvailability
        {
            VeterinarianId = veterinarian.Id,
            DayOfWeek = DayOfWeek.Friday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(11, 0)
        };
        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            database.VeterinarianAvailabilities.Add(availability);
            await database.SaveChangesAsync();
        }

        using var client = await LoginAdminAsync();
        var editPath = $"/AdminVeterinarians/EditAvailability/{veterinarian.Id}?availabilityId={availability.Id}";
        using var edit = await PostFormAsync(
            client,
            editPath,
            AvailabilityForm(DayOfWeek.Friday, "10:00", "12:00"));
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);

        using var scopeAfterEdit = factory.Services.CreateScope();
        var databaseAfterEdit = scopeAfterEdit.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var updated = await databaseAfterEdit.VeterinarianAvailabilities.SingleAsync(item => item.Id == availability.Id);
        Assert.Equal(new TimeOnly(10, 0), updated.StartTime);
        Assert.Equal(new TimeOnly(12, 0), updated.EndTime);

        using var deletion = await PostFormAsync(
            client,
            $"/AdminVeterinarians/DeleteAvailability/{veterinarian.Id}?availabilityId={availability.Id}",
            new Dictionary<string, string>(),
            $"/AdminVeterinarians/Availability/{veterinarian.Id}");
        Assert.Equal(HttpStatusCode.Redirect, deletion.StatusCode);
        Assert.False(await databaseAfterEdit.VeterinarianAvailabilities.AnyAsync(item => item.Id == availability.Id));
    }

    [Fact]
    public async Task ConcurrentAvailabilityRequests_CannotCreateOverlappingIntervals()
    {
        var veterinarian = await CreateVeterinarianAsync();
        await EnsureClinicHoursAsync();
        using var firstClient = await LoginAdminAsync();
        using var secondClient = await LoginAdminAsync();
        var path = $"/AdminVeterinarians/CreateAvailability/{veterinarian.Id}";
        var getPath = $"/AdminVeterinarians/Availability/{veterinarian.Id}";

        var firstTask = PostFormAsync(firstClient, path, AvailabilityForm(DayOfWeek.Wednesday, "09:00", "12:00"), getPath);
        var secondTask = PostFormAsync(secondClient, path, AvailabilityForm(DayOfWeek.Wednesday, "11:00", "13:00"), getPath);
        using var first = await firstTask;
        using var second = await secondTask;

        Assert.Equal(1, new[] { first.StatusCode, second.StatusCode }.Count(status => status == HttpStatusCode.Redirect));
        Assert.Equal(1, new[] { first.StatusCode, second.StatusCode }.Count(status => status == HttpStatusCode.OK));
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Single(await database.VeterinarianAvailabilities
            .Where(item => item.VeterinarianId == veterinarian.Id && item.DayOfWeek == DayOfWeek.Wednesday)
            .ToListAsync());
    }

    [Fact]
    public async Task WorkingHours_CannotBeShortenedPastExistingVeterinarianAvailability()
    {
        var veterinarian = await CreateVeterinarianAsync();
        await EnsureClinicHoursAsync();
        using var admin = await LoginAdminAsync();
        using var savedAvailability = await PostFormAsync(
            admin,
            $"/AdminVeterinarians/CreateAvailability/{veterinarian.Id}",
            AvailabilityForm(DayOfWeek.Thursday, "09:00", "12:00"),
            $"/AdminVeterinarians/Availability/{veterinarian.Id}");
        Assert.Equal(HttpStatusCode.Redirect, savedAvailability.StatusCode);

        using var response = await PostFormAsync(
            admin,
            "/Admin/WorkingHours",
            WorkingHoursForm(veterinarian.ClinicId, DayOfWeek.Thursday, "10:00", "17:00"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("mevcut veteriner müsaitliklerini kapsamalıdır", await GetRenderedTextAsync(response));
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var availability = await database.VeterinarianAvailabilities.SingleAsync(item =>
            item.VeterinarianId == veterinarian.Id && item.DayOfWeek == DayOfWeek.Thursday);
        Assert.Equal(new TimeOnly(9, 0), availability.StartTime);
    }

    [Fact]
    public async Task DisabledVeterinarianSession_LosesPanelAccessAndCanRegainItWhenReactivated()
    {
        var veterinarian = await CreateVeterinarianAsync();
        using var veterinarianClient = await LoginUserAsync(veterinarian.ApplicationUser.Email!);
        using var adminClient = await LoginAdminAsync();

        using var initialPanel = await veterinarianClient.GetAsync("/Veterinarian");
        Assert.Equal(HttpStatusCode.OK, initialPanel.StatusCode);

        using var deactivated = await PostFormAsync(
            adminClient,
            $"/AdminVeterinarians/Edit/{veterinarian.Id}",
            VeterinarianEditForm(veterinarian, isActive: false));
        Assert.Equal(HttpStatusCode.Redirect, deactivated.StatusCode);
        using var denied = await veterinarianClient.GetAsync("/Veterinarian");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(denied));

        using var activated = await PostFormAsync(
            adminClient,
            $"/AdminVeterinarians/Edit/{veterinarian.Id}",
            VeterinarianEditForm(veterinarian, isActive: true));
        Assert.Equal(HttpStatusCode.Redirect, activated.StatusCode);
        using var restoredPanel = await veterinarianClient.GetAsync("/Veterinarian");
        Assert.Equal(HttpStatusCode.OK, restoredPanel.StatusCode);
    }

    [Fact]
    public async Task VeterinarianPanel_UsesTheSignedInProfileAndIgnoresAnotherProfileId()
    {
        var ownProfile = await CreateVeterinarianAsync(firstName: "Kendi");
        var otherProfile = await CreateVeterinarianAsync(firstName: "Başka");
        using var client = await LoginUserAsync(ownProfile.ApplicationUser.Email!);

        using var ownResponse = await client.GetAsync("/Veterinarian");
        using var injectedResponse = await client.GetAsync($"/Veterinarian/Index/{otherProfile.Id}");
        var ownHtml = await ownResponse.Content.ReadAsStringAsync();
        var injectedHtml = await injectedResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, injectedResponse.StatusCode);
        Assert.Contains("Kendi", ownHtml);
        Assert.DoesNotContain("Başka", ownHtml);
        Assert.Contains("Kendi", injectedHtml);
        Assert.DoesNotContain("Başka", injectedHtml);
    }

    [Fact]
    public async Task VeterinarianRoleWithoutAnActiveProfile_CannotOpenTheVeterinarianPanel()
    {
        using var client = await LoginRoleAsync(RoleNames.Veterinarian);

        using var response = await client.GetAsync("/Veterinarian");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(response));
    }

    [Fact]
    public async Task VeterinarianDeletion_IsBlockedWhenHistoricalAppointmentExists()
    {
        var veterinarian = await CreateVeterinarianAsync();
        await CreateAppointmentAsync(veterinarian);
        using var client = await LoginAdminAsync();

        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Delete/{veterinarian.Id}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await database.Veterinarians.AnyAsync(item => item.Id == veterinarian.Id));
        Assert.True(await database.Users.AnyAsync(user => user.Id == veterinarian.ApplicationUserId));
    }

    [Fact]
    public async Task VeterinarianDeletion_IsBlockedWhenHistoricalVaccinationExists()
    {
        var veterinarian = await CreateVeterinarianAsync();
        await CreateVaccinationAsync(veterinarian);
        using var client = await LoginAdminAsync();

        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Delete/{veterinarian.Id}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await database.Veterinarians.AnyAsync(item => item.Id == veterinarian.Id));
    }

    [Fact]
    public async Task VeterinarianDeletion_IsBlockedWhenAccountHasAnotherRole()
    {
        var veterinarian = await CreateVeterinarianAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(veterinarian.ApplicationUserId);
            Assert.NotNull(user);
            Assert.True((await users.AddToRoleAsync(user, RoleNames.Member)).Succeeded);
        }

        using var client = await LoginAdminAsync();
        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Delete/{veterinarian.Id}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var verifyScope = factory.Services.CreateScope();
        var verifyDatabase = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await verifyDatabase.Veterinarians.AnyAsync(item => item.Id == veterinarian.Id));
        Assert.True(await verifyDatabase.Users.AnyAsync(user => user.Id == veterinarian.ApplicationUserId));
    }

    [Fact]
    public async Task VeterinarianDeletion_IsBlockedWhenAccountOwnsPets()
    {
        var veterinarian = await CreateVeterinarianAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            database.Pets.Add(NewPet(veterinarian.ApplicationUserId, "Owned Pet"));
            await database.SaveChangesAsync();
        }

        using var client = await LoginAdminAsync();
        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Delete/{veterinarian.Id}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var verifyScope = factory.Services.CreateScope();
        var verifyDatabase = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await verifyDatabase.Veterinarians.AnyAsync(item => item.Id == veterinarian.Id));
        Assert.True(await verifyDatabase.Users.AnyAsync(user => user.Id == veterinarian.ApplicationUserId));
    }

    [Fact]
    public async Task VeterinarianDeletion_RemovesAnIndependentVeterinarianProfileAndAccount()
    {
        var veterinarian = await CreateVeterinarianAsync();
        using var client = await LoginAdminAsync();

        using var response = await PostFormAsync(
            client,
            $"/AdminVeterinarians/Delete/{veterinarian.Id}",
            new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await database.Veterinarians.AnyAsync(item => item.Id == veterinarian.Id));
        Assert.False(await database.Users.AnyAsync(user => user.Id == veterinarian.ApplicationUserId));
    }

    [Fact]
    public async Task ManagementPosts_RequireAntiforgeryAndAdminAuthorization()
    {
        using var admin = await LoginAdminAsync();
        using var missingToken = await admin.PostAsync(
            "/AdminVeterinarians/Create",
            new FormUrlEncodedContent(NewVeterinarianForm(NewEmail())));
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);

        using var member = await LoginRoleAsync(RoleNames.Member);
        using var denied = await member.GetAsync("/AdminVeterinarians");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(denied));
    }

    private async Task<HttpClient> LoginAdminAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await PostFormAsync(
            client,
            "/Account/Login",
            new Dictionary<string, string>
            {
                ["Email"] = DemoAdminDefaults.Email,
                ["Password"] = factory.DemoAdminPassword,
                ["RememberMe"] = "false"
            });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private async Task<HttpClient> LoginRoleAsync(string roleName)
    {
        var user = await CreateUserAsync(roleName);
        return await LoginUserAsync(user.Email!);
    }

    private async Task<HttpClient> LoginUserAsync(string email)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var response = await PostFormAsync(
            client,
            "/Account/Login",
            new Dictionary<string, string>
            {
                ["Email"] = email,
                ["Password"] = TestPassword,
                ["RememberMe"] = "false"
            });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        Dictionary<string, string> fields,
        string? tokenPath = null)
    {
        var token = await GetAntiforgeryTokenAsync(client, tokenPath ?? path);
        fields["__RequestVerificationToken"] = token;
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        var match = Regex.Match(
            html,
            """<input\b(?=[^>]*\bname="__RequestVerificationToken")(?=[^>]*\bvalue="([^"]+)")[^>]*>""",
            RegexOptions.IgnoreCase);
        Assert.True(match.Success, $"The antiforgery token was not rendered for {path}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static string GetLocation(HttpResponseMessage response)
    {
        var location = response.Headers.Location
            ?? throw new InvalidOperationException("The response did not contain a redirect location.");
        return location.IsAbsoluteUri ? location.PathAndQuery : location.ToString();
    }

    private static async Task<string> GetRenderedTextAsync(HttpResponseMessage response)
    {
        var html = await response.Content.ReadAsStringAsync();
        return WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " "));
    }

    private async Task<ApplicationUser> CreateUserAsync(string roleName)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = NewEmail(),
            FirstName = "Stage",
            LastName = "Seven",
            EmailConfirmed = true
        };
        user.Email = user.UserName;
        var create = await users.CreateAsync(user, TestPassword);
        Assert.True(create.Succeeded, string.Join(", ", create.Errors.Select(error => error.Code)));
        var role = await users.AddToRoleAsync(user, roleName);
        Assert.True(role.Succeeded, string.Join(", ", role.Errors.Select(error => error.Code)));
        return user;
    }

    private async Task<Veterinarian> CreateVeterinarianAsync(string firstName = "Stage", string lastName = "Veterinarian")
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstOrDefaultAsync();
        if (clinic is null)
        {
            clinic = new Clinic { Name = "Stage Seven Clinic", Address = "Test Address" };
            database.Clinics.Add(clinic);
            await database.SaveChangesAsync();
        }

        var email = NewEmail();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName
        };
        var create = await users.CreateAsync(user, TestPassword);
        Assert.True(create.Succeeded, string.Join(", ", create.Errors.Select(error => error.Code)));
        var role = await users.AddToRoleAsync(user, RoleNames.Veterinarian);
        Assert.True(role.Succeeded, string.Join(", ", role.Errors.Select(error => error.Code)));

        var veterinarian = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = user.Id,
            ProfessionalTitle = "Veteriner Hekim",
            IsActive = true
        };
        database.Veterinarians.Add(veterinarian);
        await database.SaveChangesAsync();
        veterinarian.ApplicationUser = user;
        return veterinarian;
    }

    private async Task<Clinic> EnsureClinicAsync()
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstOrDefaultAsync();
        if (clinic is not null)
        {
            return clinic;
        }

        clinic = new Clinic { Name = "Stage Seven Clinic", Address = "Test Address" };
        database.Clinics.Add(clinic);
        await database.SaveChangesAsync();
        return clinic;
    }

    private async Task<Specialization> CreateSpecializationAsync(string name)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var specialization = new Specialization { Name = $"{name} {Guid.NewGuid():N}" };
        database.Specializations.Add(specialization);
        await database.SaveChangesAsync();
        return specialization;
    }

    private async Task<Service> CreateServiceAsync(string name, bool isActive = true)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstOrDefaultAsync()
            ?? new Clinic { Name = "Stage Seven Clinic", Address = "Test Address" };
        if (clinic.Id == 0)
        {
            database.Clinics.Add(clinic);
            await database.SaveChangesAsync();
        }

        var service = new Service
        {
            ClinicId = clinic.Id,
            Name = $"{name} {Guid.NewGuid():N}",
            DurationMinutes = 30,
            Price = 100m,
            IsActive = isActive
        };
        database.Services.Add(service);
        await database.SaveChangesAsync();
        return service;
    }

    private async Task EnsureClinicHoursAsync()
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstOrDefaultAsync()
            ?? new Clinic { Name = "Stage Seven Clinic", Address = "Test Address" };
        if (clinic.Id == 0)
        {
            database.Clinics.Add(clinic);
            await database.SaveChangesAsync();
        }

        var hours = await database.ClinicWorkingHours
            .Where(item => item.ClinicId == clinic.Id)
            .ToListAsync();
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var record = hours.SingleOrDefault(item => item.DayOfWeek == day);
            if (record is null)
            {
                record = new ClinicWorkingHour { ClinicId = clinic.Id, DayOfWeek = day };
                database.ClinicWorkingHours.Add(record);
            }

            record.IsClosed = false;
            record.StartTime = new TimeOnly(8, 0);
            record.EndTime = new TimeOnly(18, 0);
        }

        await database.SaveChangesAsync();
    }

    private async Task SetClinicDayClosedAsync(DayOfWeek day)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstAsync();
        var hours = await database.ClinicWorkingHours.SingleAsync(item =>
            item.ClinicId == clinic.Id && item.DayOfWeek == day);
        hours.IsClosed = true;
        await database.SaveChangesAsync();
    }

    private async Task CreateAppointmentAsync(Veterinarian veterinarian)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var owner = new ApplicationUser
        {
            UserName = NewEmail(),
            Email = NewEmail(),
            EmailConfirmed = true,
            FirstName = "Pet",
            LastName = "Owner"
        };
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var userResult = await users.CreateAsync(owner, TestPassword);
        Assert.True(userResult.Succeeded);

        var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstAsync();
        var service = new Service
        {
            ClinicId = clinic.Id,
            Name = $"History Service {Guid.NewGuid():N}",
            DurationMinutes = 30,
            Price = 100m
        };
        var pet = NewPet(owner.Id, "History Pet");
        database.Services.Add(service);
        database.Pets.Add(pet);
        await database.SaveChangesAsync();
        var start = DateTimeOffset.UtcNow.AddDays(1);
        database.Appointments.Add(new Appointment
        {
            PetId = pet.Id,
            VeterinarianId = veterinarian.Id,
            ServiceId = service.Id,
            StartDateTime = start,
            EndDateTime = start.AddMinutes(30),
            DurationMinutes = 30,
            Price = service.Price,
            Status = AppointmentStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync();
    }

    private async Task CreateVaccinationAsync(Veterinarian veterinarian)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var email = NewEmail();
        var owner = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = "Vaccine",
            LastName = "Owner"
        };
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var userResult = await users.CreateAsync(owner, TestPassword);
        Assert.True(userResult.Succeeded);

        var pet = NewPet(owner.Id, "Vaccine Pet");
        database.Pets.Add(pet);
        await database.SaveChangesAsync();
        database.VaccinationRecords.Add(new VaccinationRecord
        {
            PetId = pet.Id,
            VeterinarianId = veterinarian.Id,
            VaccineName = "Kuduz",
            VaccinationDate = DateOnly.FromDateTime(DateTime.UtcNow)
        });
        await database.SaveChangesAsync();
    }

    private static Pet NewPet(string ownerId, string name) => new()
    {
        OwnerId = ownerId,
        Name = name,
        Species = "Kedi",
        Breed = "Tekir",
        BirthDate = new DateOnly(2020, 1, 1),
        Weight = 4.5m
    };

    private static Dictionary<string, string> NewVeterinarianForm(string email) => new()
    {
        ["FirstName"] = "Yeni",
        ["LastName"] = "Veteriner",
        ["Email"] = email,
        ["PhoneNumber"] = "",
        ["ProfessionalTitle"] = "Veteriner Hekim",
        ["Description"] = "",
        ["Password"] = TestPassword,
        ["ConfirmPassword"] = TestPassword
    };

    private static Dictionary<string, string> VeterinarianEditForm(Veterinarian veterinarian, bool isActive) => new()
    {
        ["Id"] = veterinarian.Id.ToString(),
        ["FirstName"] = veterinarian.ApplicationUser.FirstName,
        ["LastName"] = veterinarian.ApplicationUser.LastName,
        ["Email"] = veterinarian.ApplicationUser.Email!,
        ["PhoneNumber"] = "",
        ["ProfessionalTitle"] = veterinarian.ProfessionalTitle,
        ["Description"] = "",
        ["IsActive"] = isActive.ToString().ToLowerInvariant()
    };

    private static Dictionary<string, string> AvailabilityForm(DayOfWeek day, string start, string end) => new()
    {
        ["DayOfWeek"] = ((int)day).ToString(),
        ["StartTime"] = start,
        ["EndTime"] = end
    };

    private static Dictionary<string, string> WorkingHoursForm(
        int clinicId,
        DayOfWeek shortenedDay,
        string start,
        string end)
    {
        var form = new Dictionary<string, string> { ["ClinicId"] = clinicId.ToString() };
        var index = 0;
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            var dayStart = day == shortenedDay ? start : "08:00";
            var dayEnd = day == shortenedDay ? end : "18:00";
            form[$"Days[{index}].Id"] = "0";
            form[$"Days[{index}].DayOfWeek"] = ((int)day).ToString();
            form[$"Days[{index}].DayName"] = day.ToString();
            form[$"Days[{index}].StartTime"] = dayStart;
            form[$"Days[{index}].EndTime"] = dayEnd;
            form[$"Days[{index}].IsClosed"] = "false";
            index++;
        }

        return form;
    }

    private static string NewEmail()
        => $"{IdentityWebApplicationFactory.TestEmailPrefix}{Guid.NewGuid():N}@example.test";
}
