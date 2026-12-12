using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Security;
using Vet360.Web.Services;
using Xunit;

namespace Vet360.Tests;

public sealed class PetManagementTests(IdentityWebApplicationFactory factory)
    : IClassFixture<IdentityWebApplicationFactory>
{
    private const string MemberPassword = "PetMember!2026";
    private const string VeterinarianPassword = "PetVet!2026";
    private readonly IdentityWebApplicationFactory factory = factory;

    [Fact]
    public async Task Member_CanCreateReadUpdateAndDeleteItsPetWithPrivatePhoto()
    {
        var owner = await CreateUserAsync(RoleNames.Member, MemberPassword);
        var otherOwner = await CreateUserAsync(RoleNames.Member, MemberPassword);
        var otherPet = await CreatePetAsync(otherOwner.Id, "Yabancı");
        using var client = await LoginAsync(owner.Email!, MemberPassword);

        using var createResponse = await PostPetAsync(
            client,
            "/Pets/Create",
            PetFields("Misket", "4,5"),
            CreatePng());
        Assert.Equal(HttpStatusCode.Redirect, createResponse.StatusCode);

        var petId = GetIdFromLocation(createResponse);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var created = await database.Pets.SingleAsync(pet => pet.Id == petId);
        Assert.Equal(owner.Id, created.OwnerId);
        Assert.Equal(4.5m, created.Weight);
        Assert.NotNull(created.PhotoFileName);
        Assert.True(File.Exists(Path.Combine(factory.TestPetPhotoPath, created.PhotoFileName)));

        using var listResponse = await client.GetAsync("/Pets");
        var listHtml = await listResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        Assert.Contains("Misket", listHtml);
        Assert.DoesNotContain("Yabancı", listHtml);

        using var ownPhoto = await client.GetAsync($"/PetPhotos/{petId}");
        Assert.Equal(HttpStatusCode.OK, ownPhoto.StatusCode);
        Assert.Equal("image/png", ownPhoto.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", ownPhoto.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("private", ownPhoto.Headers.CacheControl?.ToString());
        Assert.Contains("no-store", ownPhoto.Headers.CacheControl?.ToString());

        using var otherClient = await LoginAsync(otherOwner.Email!, MemberPassword);
        using var privatePhoto = await otherClient.GetAsync($"/PetPhotos/{petId}");
        using var privateDetails = await otherClient.GetAsync($"/Pets/Details/{petId}");
        Assert.Equal(HttpStatusCode.NotFound, privatePhoto.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, privateDetails.StatusCode);

        using var updateResponse = await PostFormAsync(
            client,
            $"/Pets/Edit/{petId}",
            PetFields("Misket Güncel", "4,75"));
        Assert.Equal(HttpStatusCode.Redirect, updateResponse.StatusCode);
        await database.Entry(created).ReloadAsync();
        Assert.Equal("Misket Güncel", created.Name);
        Assert.Equal(4.75m, created.Weight);
        Assert.NotNull(created.PhotoFileName);

        using var deleteResponse = await PostFormAsync(
            client,
            $"/Pets/Delete/{petId}",
            new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);
        Assert.False(await database.Pets.AnyAsync(pet => pet.Id == petId));
        Assert.False(File.Exists(Path.Combine(factory.TestPetPhotoPath, created.PhotoFileName!)));
        Assert.True(await database.Pets.AnyAsync(pet => pet.Id == otherPet.Id));
    }

    [Fact]
    public async Task MemberPetPosts_RequireAntiforgeryAndRejectInvalidValuesAndPhotos()
    {
        var owner = await CreateUserAsync(RoleNames.Member, MemberPassword);
        using var client = await LoginAsync(owner.Email!, MemberPassword);

        using var missingToken = await client.PostAsync(
            "/Pets/Create",
            new FormUrlEncodedContent(PetFields("Geçersiz", "0")));
        Assert.Equal(HttpStatusCode.BadRequest, missingToken.StatusCode);

        var invalidFields = PetFields("Geçersiz", "0");
        invalidFields["Breed"] = "";
        using var invalidResponse = await PostFormAsync(client, "/Pets/Create", invalidFields);
        Assert.Equal(HttpStatusCode.OK, invalidResponse.StatusCode);
        var invalidHtml = await invalidResponse.Content.ReadAsStringAsync();
        var invalidText = WebUtility.HtmlDecode(Regex.Replace(invalidHtml, "<[^>]+>", " "));
        Assert.Contains("Ağırlık 0'dan büyük", invalidText);
        Assert.Contains("Irk alanı zorunludur", invalidText);

        var filesBeforeInvalidUpload = Directory.Exists(factory.TestPetPhotoPath)
            ? Directory.GetFiles(factory.TestPetPhotoPath).Order(StringComparer.Ordinal).ToArray()
            : [];
        using var invalidPhotoResponse = await PostPetAsync(
            client,
            "/Pets/Create",
            PetFields("Geçersiz Fotoğraf", "4"),
            [0x00, 0x01, 0x02, 0x03]);
        Assert.Equal(HttpStatusCode.OK, invalidPhotoResponse.StatusCode);
        var invalidPhotoHtml = await invalidPhotoResponse.Content.ReadAsStringAsync();
        var invalidPhotoText = WebUtility.HtmlDecode(Regex.Replace(invalidPhotoHtml, "<[^>]+>", " "));
        Assert.Contains("Fotoğraf", invalidPhotoText);
        var filesAfterInvalidUpload = Directory.Exists(factory.TestPetPhotoPath)
            ? Directory.GetFiles(factory.TestPetPhotoPath).Order(StringComparer.Ordinal).ToArray()
            : [];
        Assert.Equal(filesBeforeInvalidUpload, filesAfterInvalidUpload);

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await database.Pets.AnyAsync(pet => pet.OwnerId == owner.Id));
    }

    [Fact]
    public async Task Admin_CanCreatePetAndVaccinationAndHealthHistoryPreventsPetDeletion()
    {
        var owner = await CreateUserAsync(RoleNames.Member, MemberPassword);
        var veterinarian = await CreateVeterinarianAsync();
        using var admin = await LoginAsync(
            DemoAdminDefaults.Email,
            factory.DemoAdminPassword);

        using var createPage = await admin.GetAsync("/AdminPets/Create");
        Assert.Equal(HttpStatusCode.OK, createPage.StatusCode);
        using var petResponse = await PostFormAsync(
            admin,
            "/AdminPets/Create",
            PetFields("Boncuk", "6", ("OwnerId", owner.Id)));
        Assert.Equal(HttpStatusCode.Redirect, petResponse.StatusCode);
        var petId = GetIdFromLocation(petResponse);

        using var vaccinationResponse = await PostFormAsync(
            admin,
            "/AdminVaccinationRecords/Create",
            new Dictionary<string, string>
            {
                ["PetId"] = petId.ToString(),
                ["VeterinarianId"] = veterinarian.Id.ToString(),
                ["VaccineName"] = "Karma",
                ["VaccinationDate"] = IstanbulDate.Today.ToString("yyyy-MM-dd"),
                ["NextDoseDate"] = IstanbulDate.Today.AddDays(10).ToString("yyyy-MM-dd"),
                ["Notes"] = "Kontrol"
            });
        Assert.Equal(HttpStatusCode.Redirect, vaccinationResponse.StatusCode);

        using var member = await LoginAsync(owner.Email!, MemberPassword);
        using var dashboard = await member.GetAsync("/Member");
        var dashboardHtml = await dashboard.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        Assert.Contains("Boncuk", dashboardHtml);
        Assert.Contains("Yaklaşan", dashboardHtml);

        using var vaccinationList = await member.GetAsync("/Member/Vaccinations");
        Assert.Contains("Karma", await vaccinationList.Content.ReadAsStringAsync());

        using var deniedAdminPage = await member.GetAsync("/AdminPets");
        Assert.Equal(HttpStatusCode.Redirect, deniedAdminPage.StatusCode);
        var deniedLocation = deniedAdminPage.Headers.Location?.ToString()
            ?? throw new InvalidOperationException("The access-denied response did not contain a redirect.");
        var deniedPath = Uri.TryCreate(deniedLocation, UriKind.Absolute, out var deniedUri)
            ? deniedUri.PathAndQuery
            : deniedLocation;
        Assert.StartsWith("/Account/AccessDenied", deniedPath);

        using var deleteResponse = await PostFormAsync(
            admin,
            $"/AdminPets/Delete/{petId}",
            new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);
        Assert.Contains($"/AdminPets/Delete/{petId}", deleteResponse.Headers.Location?.ToString());

        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await database.Pets.AnyAsync(pet => pet.Id == petId && pet.OwnerId == owner.Id));
        Assert.True(await database.VaccinationRecords.AnyAsync(record => record.PetId == petId));
    }

    private async Task<ApplicationUser> CreateUserAsync(string role, string password)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"{IdentityWebApplicationFactory.TestEmailPrefix}{Guid.NewGuid():N}@example.test";
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = "Test",
            LastName = "Üye"
        };
        var createResult = await users.CreateAsync(user, password);
        Assert.True(createResult.Succeeded, string.Join(", ", createResult.Errors.Select(error => error.Code)));
        var roleResult = await users.AddToRoleAsync(user, role);
        Assert.True(roleResult.Succeeded, string.Join(", ", roleResult.Errors.Select(error => error.Code)));
        return user;
    }

    private async Task<Veterinarian> CreateVeterinarianAsync()
    {
        var user = await CreateUserAsync(RoleNames.Veterinarian, VeterinarianPassword);
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = new Clinic { Name = $"Test Klinik {Guid.NewGuid():N}", Address = "Test adres" };
        database.Clinics.Add(clinic);
        await database.SaveChangesAsync();

        var veterinarian = new Veterinarian
        {
            ClinicId = clinic.Id,
            ApplicationUserId = user.Id,
            ProfessionalTitle = "Veteriner hekim",
            IsActive = true
        };
        database.Veterinarians.Add(veterinarian);
        await database.SaveChangesAsync();
        return veterinarian;
    }

    private async Task<Pet> CreatePetAsync(string ownerId, string name)
    {
        using var scope = factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var pet = new Pet
        {
            OwnerId = ownerId,
            Name = name,
            Species = "Kedi",
            Breed = "Tekir",
            BirthDate = new DateOnly(2020, 1, 1),
            Weight = 4m
        };
        database.Pets.Add(pet);
        await database.SaveChangesAsync();
        return pet;
    }

    private async Task<HttpClient> LoginAsync(string email, string password)
    {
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
                ["Password"] = password,
                ["RememberMe"] = "false",
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client,
        string path,
        Dictionary<string, string> fields)
    {
        fields["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, path);
        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    private async Task<HttpResponseMessage> PostPetAsync(
        HttpClient client,
        string path,
        Dictionary<string, string> fields,
        byte[] photo)
    {
        fields["__RequestVerificationToken"] = await GetAntiforgeryTokenAsync(client, path);
        using var content = new MultipartFormDataContent();
        foreach (var field in fields)
        {
            content.Add(new StringContent(field.Value), field.Key);
        }

        content.Add(new ByteArrayContent(photo), "Photo", "pet.png");
        return await client.PostAsync(path, content);
    }

    private static Dictionary<string, string> PetFields(
        string name,
        string weight,
        params (string Key, string Value)[] extraFields)
    {
        var fields = new Dictionary<string, string>
        {
            ["Name"] = name,
            ["Species"] = "Kedi",
            ["Breed"] = "Tekir",
            ["BirthDate"] = "2020-01-01",
            ["Weight"] = weight
        };
        foreach (var (key, value) in extraFields)
        {
            fields[key] = value;
        }

        return fields;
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
        Assert.True(match.Success, $"Antiforgery token was not rendered for {path}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static byte[] CreatePng()
        => Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    private static int GetIdFromLocation(HttpResponseMessage response)
    {
        var location = response.Headers.Location?.ToString()
            ?? throw new InvalidOperationException("The response did not contain a redirect location.");
        var match = Regex.Match(location, @"/(\d+)(?:\?.*)?$");
        Assert.True(match.Success, $"Could not read the entity ID from redirect '{location}'.");
        return int.Parse(match.Groups[1].Value);
    }
}
