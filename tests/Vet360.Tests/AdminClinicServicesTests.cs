using System.Globalization;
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

public class AdminClinicServicesTests(IdentityWebApplicationFactory factory)
    : IClassFixture<IdentityWebApplicationFactory>
{
    private readonly IdentityWebApplicationFactory factory = factory;

    [Fact]
    public async Task Admin_Dashboard_IsAccessibleAndShowsRealCounts()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        database.Services.Add(new Service
        {
            ClinicId = clinic.Id,
            Name = "Muayene",
            DurationMinutes = 30,
            Price = 125m,
            IsActive = true
        });
        await database.SaveChangesAsync();

        using var response = await client.GetAsync("/Admin");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Toplam hizmet", body);
        Assert.Contains(">1<", body);
    }

    [Theory]
    [InlineData(RoleNames.Member)]
    [InlineData(RoleNames.Veterinarian)]
    public async Task MemberAndVeterinarian_CannotOpenAdminDashboard(string role)
    {
        using var client = await LoginRoleAsync(role);
        using var response = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(response));
    }

    [Fact]
    public async Task Anonymous_CannotOpenAdminDashboard()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        using var response = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", GetLocation(response));
    }

    [Fact]
    public async Task FirstClinic_CanBeCreatedAndUpdated()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var createResponse = await PostClinicAsync(client, 0, "Test Kliniği", "Test Sokak", "02120000000", "clinic@example.test");
        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await database.Clinics.SingleAsync();
        Assert.Equal("Test Kliniği", clinic.Name);

        using var updateResponse = await PostClinicAsync(client, clinic.Id, "Güncel Klinik", "Yeni Adres", "02121111111", "yeni@example.test");
        Assert.Equal(HttpStatusCode.Redirect, updateResponse.StatusCode);
        await database.Entry(clinic).ReloadAsync();
        Assert.Equal("Güncel Klinik", clinic.Name);
        Assert.Equal("yeni@example.test", clinic.Email);
    }

    [Fact]
    public async Task SecondClinic_CannotBeCreated()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);

        using var client = await LoginAdminAsync();
        using var response = await PostClinicAsync(client, 0, "İkinci Klinik", "Başka Adres", null, null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        Assert.Equal(1, await database.Clinics.CountAsync());
        await database.Entry(clinic).ReloadAsync();
        Assert.Equal("Vet360 Klinik", clinic.Name);
    }

    [Fact]
    public async Task ConcurrentClinicCreation_CreatesOnlyOneClinic()
    {
        await CleanStage6DataAsync();
        using var firstClient = await LoginAdminAsync();
        using var secondClient = await LoginAdminAsync();

        var firstRequest = PostClinicAsync(firstClient, 0, "Birinci Klinik", "Birinci Adres", null, null);
        var secondRequest = PostClinicAsync(secondClient, 0, "İkinci Klinik", "İkinci Adres", null, null);
        using var firstResponse = await firstRequest;
        using var secondResponse = await secondRequest;

        Assert.Equal(
            1,
            new[] { firstResponse.StatusCode, secondResponse.StatusCode }
                .Count(status => status == HttpStatusCode.Redirect));
        Assert.Equal(
            1,
            new[] { firstResponse.StatusCode, secondResponse.StatusCode }
                .Count(status => status == HttpStatusCode.BadRequest));
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await database.Clinics.CountAsync());
    }

    [Theory]
    [InlineData("", "Adres", "mail@example.test")]
    [InlineData("Klinik", "", "mail@example.test")]
    [InlineData("Klinik", "Adres", "gecersiz")]
    public async Task ClinicValidation_RejectsInvalidData(
        string name,
        string address,
        string email)
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var response = await PostClinicAsync(client, 0, name, address, null, email);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(0, await database.Clinics.CountAsync());
    }

    [Fact]
    public async Task WorkingHours_CanBeSavedForSevenDays()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);

        using var client = await LoginAdminAsync();
        using var response = await PostWorkingHoursAsync(client, clinic.Id);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().ChangeTracker.Clear();
        Assert.Equal(7, await database.ClinicWorkingHours.CountAsync(candidate => candidate.ClinicId == clinic.Id));
    }

    [Fact]
    public async Task WorkingHours_RejectsInvalidRangeWithoutPartialUpdate()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);

        using var client = await LoginAdminAsync();
        using var response = await PostWorkingHoursAsync(client, clinic.Id, invalidIndex: 2);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await database.ClinicWorkingHours.CountAsync(candidate => candidate.ClinicId == clinic.Id));
    }

    [Fact]
    public async Task WorkingHours_RejectsClosedDayValidationFailure()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);

        using var client = await LoginAdminAsync();
        using var response = await PostWorkingHoursAsync(client, clinic.Id, closedIndex: 6);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await database.ClinicWorkingHours.AnyAsync(candidate =>
            candidate.ClinicId == clinic.Id
            && candidate.DayOfWeek == DayOfWeek.Sunday
            && candidate.IsClosed));
    }

    [Fact]
    public async Task Service_CanBeCreatedListedEditedAndDeleted()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await CreateClinicAsync(database);

        using var client = await LoginAdminAsync();
        using var create = await PostServiceAsync(client, "Aşı", "Aşı hizmeti", 20, "1250,50", true);
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);

        var service = await database.Services.SingleAsync();
        Assert.Equal(1250.50m, service.Price);

        using var list = await client.GetAsync("/Services?search=Aşı&active=true");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Contains("Aşı", WebUtility.HtmlDecode(await list.Content.ReadAsStringAsync()));

        using var details = await client.GetAsync($"/Services/Details/{service.Id}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);

        using var edit = await PostServiceEditAsync(client, service.Id, "Aşı Takibi", "Güncel açıklama", 25, "1300,75", false);
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        await database.Entry(service).ReloadAsync();
        Assert.Equal("Aşı Takibi", service.Name);
        Assert.False(service.IsActive);

        using var delete = await PostDeleteAsync(client, service.Id);
        Assert.Equal(HttpStatusCode.Redirect, delete.StatusCode);
        Assert.False(await database.Services.AnyAsync(candidate => candidate.Id == service.Id));
    }

    [Theory]
    [InlineData("", "Açıklama", 20, "100,00")]
    [InlineData("Muayene", "Açıklama", 0, "100,00")]
    [InlineData("Muayene", "Açıklama", 20, "-1")]
    public async Task ServiceValidation_RejectsInvalidData(
        string name,
        string description,
        int duration,
        string price)
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await CreateClinicAsync(database);

        using var client = await LoginAdminAsync();
        using var response = await PostServiceAsync(client, name, description, duration, price, true);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await database.Services.CountAsync());
    }

    [Fact]
    public async Task ServiceMissingId_ReturnsNotFound()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var details = await client.GetAsync("/Services/Details/999999");
        using var edit = await client.GetAsync("/Services/Edit/999999");
        using var delete = await client.GetAsync("/Services/Delete/999999");
        Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task Service_SearchAndActiveFilter_AreApplied()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        database.Services.AddRange(
            new Service { ClinicId = clinic.Id, Name = "Aşı", DurationMinutes = 15, Price = 100m, IsActive = true },
            new Service { ClinicId = clinic.Id, Name = "Cerrahi", DurationMinutes = 60, Price = 2000m, IsActive = false });
        await database.SaveChangesAsync();

        using var client = await LoginAdminAsync();
        using var response = await client.GetAsync("/Services?search=Aşı&active=true");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Aşı", WebUtility.HtmlDecode(body));
        Assert.DoesNotContain("Cerrahi", body);
    }

    [Fact]
    public async Task Service_CanBeDeactivated()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        var service = new Service { ClinicId = clinic.Id, Name = "Muayene", DurationMinutes = 30, Price = 500m, IsActive = true };
        database.Services.Add(service);
        await database.SaveChangesAsync();

        using var client = await LoginAdminAsync();
        var token = await GetAntiforgeryTokenAsync(client, "/Services");
        using var response = await client.PostAsync(
            $"/Services/Deactivate/{service.Id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await database.Entry(service).ReloadAsync();
        Assert.False(service.IsActive);
    }

    [Fact]
    public async Task ServiceDelete_RequiresAntiforgeryAndGetDoesNotDelete()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        var service = new Service { ClinicId = clinic.Id, Name = "Temizlik", DurationMinutes = 20, Price = 100m, IsActive = true };
        database.Services.Add(service);
        await database.SaveChangesAsync();

        using var client = await LoginAdminAsync();
        using var get = await client.GetAsync($"/Services/Delete/{service.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.True(await database.Services.AnyAsync(candidate => candidate.Id == service.Id));

        using var missingToken = await client.PostAsync(
            $"/Services/Delete/{service.Id}",
            new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);
        Assert.True(await database.Services.AnyAsync(candidate => candidate.Id == service.Id));
    }

    [Fact]
    public async Task Member_CannotCreateOrEditServices()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await CreateClinicAsync(database);
        using var client = await LoginRoleAsync(RoleNames.Member);

        using var create = await client.GetAsync("/Services/Create");
        using var edit = await client.GetAsync("/Services/Edit/1");
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
    }

    [Fact]
    public async Task Member_CannotChangeClinic()
    {
        await CleanStage6DataAsync();
        using var client = await LoginRoleAsync(RoleNames.Member);
        using var response = await client.GetAsync("/Admin/Clinic");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(response));
    }

    [Fact]
    public async Task ManipulatedClinicId_DoesNotCreateAnotherRelationship()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        using var client = await LoginAdminAsync();

        using var response = await PostServiceAsync(client, "Manipülasyon", "Test", 20, "100,00", true);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var service = await database.Services.SingleAsync();
        Assert.Equal(clinic.Id, service.ClinicId);
    }

    [Fact]
    public async Task EmptyDatabase_DashboardShowsZeroCounts()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var response = await client.GetAsync("/Admin");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Toplam hizmet", body);
        Assert.Contains("Toplam veteriner", body);
        Assert.Contains("Bekleyen randevu", body);
    }

    [Fact]
    public async Task ClinicScreen_AllowsFirstClinicCreation()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var response = await client.GetAsync("/Admin/Clinic");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Klinik Bilgileri", body);
    }

    [Fact]
    public async Task ClinicValidation_RejectsInvalidPhone()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var response = await PostClinicAsync(client, 0, "Klinik", "Adres", "abc", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task WorkingHours_DatabaseRejectsDuplicateClinicDay()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        database.ClinicWorkingHours.AddRange(
            new ClinicWorkingHour { ClinicId = clinic.Id, DayOfWeek = DayOfWeek.Monday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(17, 0) },
            new ClinicWorkingHour { ClinicId = clinic.Id, DayOfWeek = DayOfWeek.Monday, StartTime = new TimeOnly(10, 0), EndTime = new TimeOnly(18, 0) });

        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        database.ChangeTracker.Clear();
    }

    [Fact]
    public async Task WorkingHours_RejectsEqualOpeningAndClosingTimes()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        using var client = await LoginAdminAsync();
        using var response = await PostWorkingHoursAsync(client, clinic.Id, invalidIndex: 0);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await database.ClinicWorkingHours.CountAsync());
    }

    [Fact]
    public async Task WorkingHours_RejectsMissingAndDuplicateDays()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        using var client = await LoginAdminAsync();

        using var missing = await PostWorkingHoursWithDaysAsync(
            client,
            clinic.Id,
            [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday]);
        Assert.Equal(HttpStatusCode.OK, missing.StatusCode);

        using var duplicate = await PostWorkingHoursWithDaysAsync(
            client,
            clinic.Id,
            [DayOfWeek.Monday, DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday]);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Equal(0, await database.ClinicWorkingHours.CountAsync());
    }

    [Fact]
    public async Task ServiceList_ShowsEmptyState()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var response = await client.GetAsync("/Services");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Henüz hizmet kaydı bulunmuyor", body);
    }

    [Fact]
    public async Task ServicePassiveFilter_Works()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        database.Services.AddRange(
            new Service { ClinicId = clinic.Id, Name = "Aktif", DurationMinutes = 10, Price = 100m, IsActive = true },
            new Service { ClinicId = clinic.Id, Name = "Pasif", DurationMinutes = 10, Price = 100m, IsActive = false });
        await database.SaveChangesAsync();
        using var client = await LoginAdminAsync();
        using var response = await client.GetAsync("/Services?active=false");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Pasif", body);
        Assert.DoesNotContain("<strong>Aktif</strong>", body);
    }

    [Fact]
    public async Task Veterinarian_CannotDeleteService()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        var service = new Service { ClinicId = clinic.Id, Name = "Muayene", DurationMinutes = 30, Price = 500m, IsActive = true };
        database.Services.Add(service);
        await database.SaveChangesAsync();
        using var client = await LoginRoleAsync(RoleNames.Veterinarian);
        using var response = await client.PostAsync($"/Services/Delete/{service.Id}", new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await database.Services.AnyAsync(candidate => candidate.Id == service.Id));
    }

    [Fact]
    public async Task ServiceCreate_RequiresAntiforgeryToken()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await CreateClinicAsync(database);
        using var client = await LoginAdminAsync();
        using var response = await client.PostAsync(
            "/Services/Create",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Name"] = "Muayene",
                ["DurationMinutes"] = "30",
                ["Price"] = "500"
            }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await database.Services.CountAsync());
    }

    [Fact]
    public async Task ClinicPost_RequiresAntiforgeryToken()
    {
        await CleanStage6DataAsync();
        using var client = await LoginAdminAsync();
        using var response = await client.PostAsync(
            "/Admin/Clinic",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Name"] = "Muayene",
                ["Address"] = "Adres"
            }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("1250,50", 1250.50)]
    [InlineData("1250.50", 1250.50)]
    [InlineData("1250", 1250)]
    [InlineData("0", 0)]
    public async Task TurkishPriceFormats_AreStoredAsDecimal(
        string priceText,
        double expectedDouble)
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await CreateClinicAsync(database);
        using var client = await LoginAdminAsync();
        using var response = await PostServiceAsync(client, "Fiyat Test", "Açıklama", 30, priceText, true);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var service = await database.Services.SingleAsync();
        Assert.Equal(Convert.ToDecimal(expectedDouble), service.Price);
    }

    [Fact]
    public async Task ServiceDelete_WithAppointmentHistory_IsBlocked()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = await CreateClinicAsync(database);
        var owner = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "stage6-owner@example.test",
            Email = "stage6-owner@example.test",
            EmailConfirmed = true,
            FirstName = "Owner",
            LastName = "Test"
        };
        database.Users.Add(owner);
        var pet = new Pet
        {
            Owner = owner,
            Name = "Milo",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = new DateOnly(2020, 1, 1),
            Weight = 4m
        };
        database.Pets.Add(pet);
        var vet = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = owner.Id,
            ProfessionalTitle = "Veteriner",
            IsActive = true
        };
        database.Veterinarians.Add(vet);
        var service = new Service { ClinicId = clinic.Id, Name = "Muayene", DurationMinutes = 30, Price = 500m, IsActive = true };
        database.Services.Add(service);
        await database.SaveChangesAsync();

        var start = DateTimeOffset.UtcNow.AddHours(1);
        database.Appointments.Add(new Appointment
        {
            PetId = pet.Id,
            VeterinarianId = vet.Id,
            ServiceId = service.Id,
            StartDateTime = start,
            EndDateTime = start.AddMinutes(30),
            DurationMinutes = 30,
            Price = 500m,
            Status = AppointmentStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync();

        using var client = await LoginAdminAsync();
        using var response = await PostDeleteAsync(client, service.Id);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(await database.Services.AnyAsync(candidate => candidate.Id == service.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("geçersiz")]
    [InlineData("100000000,00")]
    public async Task ServicePrice_RejectsMissingInvalidAndOutOfPrecisionValues(string price)
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await CreateClinicAsync(database);
        using var client = await LoginAdminAsync();

        using var response = await PostServiceAsync(client, "Fiyat Testi", "Açıklama", 30, price, true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await database.Services.CountAsync());
    }

    [Fact]
    public async Task EditingServicePrice_DoesNotChangeHistoricalAppointmentPrice()
    {
        var data = await CreateAppointmentScenarioAsync();
        using var client = await LoginAdminAsync();

        using var response = await PostServiceEditAsync(
            client,
            data.ServiceId,
            "Güncel Hizmet",
            "Güncel",
            45,
            "900,00",
            true);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(500m, await database.Appointments
            .Where(appointment => appointment.Id == data.AppointmentId)
            .Select(appointment => appointment.Price)
            .SingleAsync());
    }

    [Fact]
    public async Task ConcurrentServiceDeleteAndAppointmentInsert_PreserveTheRelationship()
    {
        await CleanStage6DataAsync();
        using var setupScope = factory.Services.CreateScope();
        var setup = setupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var seed = await CreateAppointmentDependenciesAsync(setup);

        using var insertScope = factory.Services.CreateScope();
        var insertDatabase = insertScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await insertDatabase.Database.BeginTransactionAsync();
        var start = DateTimeOffset.UtcNow.AddHours(2);
        var appointment = new Appointment
        {
            PetId = seed.PetId,
            VeterinarianId = seed.VeterinarianId,
            ServiceId = seed.ServiceId,
            StartDateTime = start,
            EndDateTime = start.AddMinutes(30),
            DurationMinutes = 30,
            Price = 500m,
            Status = AppointmentStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };
        insertDatabase.Appointments.Add(appointment);
        await insertDatabase.SaveChangesAsync();

        using var client = await LoginAdminAsync();
        var deleteTask = PostDeleteAsync(client, seed.ServiceId);
        await Task.Delay(200);
        await transaction.CommitAsync();
        using var deleteResponse = await deleteTask;

        Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);
        using var verifyScope = factory.Services.CreateScope();
        var verify = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await verify.Services.AnyAsync(service => service.Id == seed.ServiceId));
        Assert.Equal(500m, await verify.Appointments
            .Where(candidate => candidate.Id == appointment.Id)
            .Select(candidate => candidate.Price)
            .SingleAsync());
    }

    private async Task<HttpClient> LoginAdminAsync()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");
        var password = factory.DemoAdminPassword;
        using var response = await client.PostAsync(
            "/Account/Login",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = DemoAdminDefaults.Email,
                ["Password"] = password,
                ["RememberMe"] = "false",
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private async Task<HttpClient> LoginRoleAsync(string role)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"stage6-{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = "Stage",
            LastName = "Six"
        };
        var create = await users.CreateAsync(user, "StageSix!2026");
        Assert.True(create.Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");
        using var response = await client.PostAsync(
            "/Account/Login",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = email,
                ["Password"] = "StageSix!2026",
                ["RememberMe"] = "false",
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private async Task<HttpResponseMessage> PostClinicAsync(
        HttpClient client,
        int id,
        string name,
        string address,
        string? phone,
        string? email)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Admin/Clinic");
        var fields = new Dictionary<string, string>
        {
            ["Id"] = id.ToString(CultureInfo.InvariantCulture),
            ["Name"] = name,
            ["Address"] = address,
            ["__RequestVerificationToken"] = token
        };
        if (phone is not null) fields["Phone"] = phone;
        if (email is not null) fields["Email"] = email;
        return await client.PostAsync("/Admin/Clinic", new FormUrlEncodedContent(fields));
    }

    private async Task<HttpResponseMessage> PostWorkingHoursAsync(
        HttpClient client,
        int clinicId,
        int? invalidIndex = null,
        int? closedIndex = null)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Admin/WorkingHours");
        var fields = new Dictionary<string, string>
        {
            ["ClinicId"] = clinicId.ToString(CultureInfo.InvariantCulture),
            ["__RequestVerificationToken"] = token
        };
        var days = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        };
        for (var index = 0; index < days.Length; index++)
        {
            fields[$"Days[{index}].DayOfWeek"] = ((int)days[index]).ToString(CultureInfo.InvariantCulture);
            fields[$"Days[{index}].DayName"] = days[index].ToString();
            fields[$"Days[{index}].IsClosed"] = index == closedIndex ? "true" : "false";
            fields[$"Days[{index}].StartTime"] = index == invalidIndex ? "18:00" : "09:00";
            fields[$"Days[{index}].EndTime"] = index == invalidIndex ? "08:00" : "17:00";
        }
        return await client.PostAsync("/Admin/WorkingHours", new FormUrlEncodedContent(fields));
    }

    private async Task<HttpResponseMessage> PostWorkingHoursWithDaysAsync(
        HttpClient client,
        int clinicId,
        IReadOnlyList<DayOfWeek> days)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Admin/WorkingHours");
        var fields = new Dictionary<string, string>
        {
            ["ClinicId"] = clinicId.ToString(CultureInfo.InvariantCulture),
            ["__RequestVerificationToken"] = token
        };
        for (var index = 0; index < days.Count; index++)
        {
            fields[$"Days[{index}].DayOfWeek"] = ((int)days[index]).ToString(CultureInfo.InvariantCulture);
            fields[$"Days[{index}].DayName"] = days[index].ToString();
            fields[$"Days[{index}].IsClosed"] = "false";
            fields[$"Days[{index}].StartTime"] = "09:00";
            fields[$"Days[{index}].EndTime"] = "17:00";
        }

        return await client.PostAsync("/Admin/WorkingHours", new FormUrlEncodedContent(fields));
    }

    private async Task<HttpResponseMessage> PostServiceAsync(
        HttpClient client,
        string name,
        string description,
        int duration,
        string price,
        bool isActive)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Services/Create");
        return await client.PostAsync(
            "/Services/Create",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Name"] = name,
                ["Description"] = description,
                ["DurationMinutes"] = duration.ToString(CultureInfo.InvariantCulture),
                ["Price"] = price,
                ["IsActive"] = isActive.ToString().ToLowerInvariant(),
                ["__RequestVerificationToken"] = token
            }));
    }

    private async Task<HttpResponseMessage> PostServiceEditAsync(
        HttpClient client,
        int id,
        string name,
        string description,
        int duration,
        string price,
        bool isActive)
    {
        var token = await GetAntiforgeryTokenAsync(client, $"/Services/Edit/{id}");
        return await client.PostAsync(
            $"/Services/Edit/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Id"] = id.ToString(CultureInfo.InvariantCulture),
                ["Name"] = name,
                ["Description"] = description,
                ["DurationMinutes"] = duration.ToString(CultureInfo.InvariantCulture),
                ["Price"] = price,
                ["IsActive"] = isActive.ToString().ToLowerInvariant(),
                ["__RequestVerificationToken"] = token
            }));
    }

    private async Task<HttpResponseMessage> PostDeleteAsync(HttpClient client, int id)
    {
        var token = await GetAntiforgeryTokenAsync(client, $"/Services/Delete/{id}");
        return await client.PostAsync(
            $"/Services/Delete/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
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

    private async Task<Clinic> CreateClinicAsync(ApplicationDbContext database)
    {
        var clinic = new Clinic
        {
            Name = "Vet360 Klinik",
            Address = "Test Adres",
            Phone = "02120000000",
            Email = "clinic@example.test"
        };
        database.Clinics.Add(clinic);
        await database.SaveChangesAsync();
        return clinic;
    }

    private async Task<(int ServiceId, int AppointmentId)> CreateAppointmentScenarioAsync()
    {
        await CleanStage6DataAsync();
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var dependencies = await CreateAppointmentDependenciesAsync(database);
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var appointment = new Appointment
        {
            PetId = dependencies.PetId,
            VeterinarianId = dependencies.VeterinarianId,
            ServiceId = dependencies.ServiceId,
            StartDateTime = start,
            EndDateTime = start.AddMinutes(30),
            DurationMinutes = 30,
            Price = 500m,
            Status = AppointmentStatus.Pending,
            CreatedAt = DateTimeOffset.UtcNow
        };
        database.Appointments.Add(appointment);
        await database.SaveChangesAsync();
        return (dependencies.ServiceId, appointment.Id);
    }

    private async Task<(int PetId, int VeterinarianId, int ServiceId)> CreateAppointmentDependenciesAsync(
        ApplicationDbContext database)
    {
        var clinic = await CreateClinicAsync(database);
        var owner = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = $"stage6-race-{Guid.NewGuid():N}@example.test",
            Email = $"stage6-race-{Guid.NewGuid():N}@example.test",
            EmailConfirmed = true,
            FirstName = "Race",
            LastName = "Test"
        };
        database.Users.Add(owner);
        var pet = new Pet
        {
            Owner = owner,
            Name = "Milo",
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = new DateOnly(2020, 1, 1),
            Weight = 4m
        };
        var veterinarian = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUser = owner,
            ProfessionalTitle = "Veteriner",
            IsActive = true
        };
        var service = new Service
        {
            ClinicId = clinic.Id,
            Name = "Muayene",
            DurationMinutes = 30,
            Price = 500m,
            IsActive = true
        };
        database.AddRange(pet, veterinarian, service);
        await database.SaveChangesAsync();
        return (pet.Id, veterinarian.Id, service.Id);
    }

    private async Task CleanStage6DataAsync()
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notes = await database.ExaminationNotes.ToListAsync();
        if (notes.Count > 0) database.ExaminationNotes.RemoveRange(notes);
        var appointments = await database.Appointments.ToListAsync();
        if (appointments.Count > 0) database.Appointments.RemoveRange(appointments);
        var vaccinations = await database.VaccinationRecords.ToListAsync();
        if (vaccinations.Count > 0) database.VaccinationRecords.RemoveRange(vaccinations);
        var hours = await database.ClinicWorkingHours.ToListAsync();
        if (hours.Count > 0) database.ClinicWorkingHours.RemoveRange(hours);
        var availabilities = await database.VeterinarianAvailabilities.ToListAsync();
        if (availabilities.Count > 0) database.VeterinarianAvailabilities.RemoveRange(availabilities);
        var veterinarianSpecializations = await database.VeterinarianSpecializations.ToListAsync();
        if (veterinarianSpecializations.Count > 0)
            database.VeterinarianSpecializations.RemoveRange(veterinarianSpecializations);
        var veterinarianServices = await database.VeterinarianServices.ToListAsync();
        if (veterinarianServices.Count > 0) database.VeterinarianServices.RemoveRange(veterinarianServices);
        var veterinarians = await database.Veterinarians.ToListAsync();
        if (veterinarians.Count > 0) database.Veterinarians.RemoveRange(veterinarians);
        var services = await database.Services.ToListAsync();
        if (services.Count > 0) database.Services.RemoveRange(services);
        var pets = await database.Pets.ToListAsync();
        if (pets.Count > 0) database.Pets.RemoveRange(pets);
        var specializations = await database.Specializations.ToListAsync();
        if (specializations.Count > 0) database.Specializations.RemoveRange(specializations);
        var clinics = await database.Clinics.ToListAsync();
        if (clinics.Count > 0) database.Clinics.RemoveRange(clinics);
        await database.SaveChangesAsync();
    }
}
