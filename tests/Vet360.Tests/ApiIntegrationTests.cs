using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.DTOs;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.Enums;
using Xunit;

namespace Vet360.Tests;

public sealed class ApiIntegrationTests(IdentityWebApplicationFactory factory) : IClassFixture<IdentityWebApplicationFactory>
{
    private const string Password = "Vet360Api!2026";

    [Fact]
    public async Task AnonymousApi_Returns401WithoutHtmlRedirect()
    {
        using var client = NewClient(); using var response = await client.GetAsync("/api/appointments");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task ServicesApi_UsesFiltersPagingAndDtoProjection()
    {
        var s = await SeedAsync(); using var client = await LoginAsync(s.Owner.Email!, Password);
        using var response = await client.GetAsync($"/api/services?search={Uri.EscapeDataString(s.Service.Name)}&minPrice=700&maxPrice=800&durationMinutes=30&page=1&pageSize=1");
        response.EnsureSuccessStatusCode(); var json = await response.Content.ReadAsStringAsync(); var items = JsonSerializer.Deserialize<List<ServiceDto>>(json, JsonOptions())!;
        Assert.Single(items); Assert.Equal(s.Service.Id, items[0].Id); Assert.DoesNotContain("applicationUser", json, StringComparison.OrdinalIgnoreCase); Assert.DoesNotContain("passwordHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task VeterinariansApi_FiltersByNameServiceAndSpecialization()
    {
        var s = await SeedAsync(); using var client = await LoginAsync(s.Owner.Email!, Password);
        using var response = await client.GetAsync($"/api/veterinarians?search=ApiVet&serviceId={s.Service.Id}&specializationId={s.Specialization.Id}");
        response.EnsureSuccessStatusCode(); var items = await response.Content.ReadFromJsonAsync<List<VeterinarianDto>>(JsonOptions());
        Assert.Single(items!); Assert.Equal(s.Veterinarian.Id, items![0].Id);
    }

    [Theory]
    [InlineData("/api/services?pageSize=101")]
    [InlineData("/api/veterinarians?serviceId=-1")]
    [InlineData("/api/appointments?startDate=2030-02-02&endDate=2030-01-01")]
    public async Task InvalidFilters_Return400(string url)
    {
        var user = await CreateUserAsync(RoleNames.Member); using var client = await LoginAsync(user.Email!, Password);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task SearchFilters_RejectExcessiveLength()
    {
        var user = await CreateUserAsync(RoleNames.Member); using var client = await LoginAsync(user.Email!, Password);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/services?search={new string('a', 101)}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/veterinarians?search={new string('a', 101)}")).StatusCode);
    }

    [Fact]
    public async Task AvailabilityApi_UsesSharedSlotRules()
    {
        var s = await SeedAsync(); using var client = await LoginAsync(s.Owner.Email!, Password);
        var slots = await client.GetFromJsonAsync<List<AvailableSlotDto>>($"/api/appointments/availability?veterinarianId={s.Veterinarian.Id}&serviceId={s.Service.Id}&date={s.Date:yyyy-MM-dd}", JsonOptions());
        Assert.Contains(slots!, x => x.StartTime == "10:00"); Assert.DoesNotContain(slots!, x => x.StartTime == "16:45");
    }

    [Fact]
    public async Task CreateAppointment_Returns201LocationAndServerSnapshot()
    {
        var s = await SeedAsync(); using var client = await LoginAsync(s.Owner.Email!, Password); var token = await AntiforgeryAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/appointments") { Content = JsonContent.Create(new { PetId = s.Pet.Id, ServiceId = s.Service.Id, VeterinarianId = s.Veterinarian.Id, StartDateTime = Start(s.Date, 10, 0), Price = 1, DurationMinutes = 1, Status = AppointmentStatus.Completed }) };
        request.Headers.Add("RequestVerificationToken", token); using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode); Assert.NotNull(response.Headers.Location); var dto = await response.Content.ReadFromJsonAsync<AppointmentDetailDto>(JsonOptions());
        Assert.Equal(750m, dto!.Price); Assert.Equal(30, dto.DurationMinutes); Assert.Equal(AppointmentStatus.Pending, dto.Status);
    }

    [Fact]
    public async Task CreateAppointment_RequiresCsrfAndReturns409ForConflict()
    {
        var s = await SeedAsync(); using var client = await LoginAsync(s.Owner.Email!, Password); var body = new CreateAppointmentRequest { PetId=s.Pet.Id,ServiceId=s.Service.Id,VeterinarianId=s.Veterinarian.Id,StartDateTime=Start(s.Date,11,0) };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/appointments", body)).StatusCode);
        var token = await AntiforgeryAsync(client); using var first = new HttpRequestMessage(HttpMethod.Post,"/api/appointments"){Content=JsonContent.Create(body)}; first.Headers.Add("RequestVerificationToken",token); Assert.Equal(HttpStatusCode.Created,(await client.SendAsync(first)).StatusCode);
        using var second = new HttpRequestMessage(HttpMethod.Post,"/api/appointments"){Content=JsonContent.Create(body)}; second.Headers.Add("RequestVerificationToken",token); Assert.Equal(HttpStatusCode.Conflict,(await client.SendAsync(second)).StatusCode);
    }

    [Fact]
    public async Task AppointmentApi_EnforcesRoleAndOwnership()
    {
        var s = await SeedAsync(); var other = await CreateUserAsync(RoleNames.Member); using var ownerClient=await LoginAsync(s.Owner.Email!,Password); var token=await AntiforgeryAsync(ownerClient);
        using var create=new HttpRequestMessage(HttpMethod.Post,"/api/appointments"){Content=JsonContent.Create(new CreateAppointmentRequest{PetId=s.Pet.Id,ServiceId=s.Service.Id,VeterinarianId=s.Veterinarian.Id,StartDateTime=Start(s.Date,12,0)})};create.Headers.Add("RequestVerificationToken",token);var created=await ownerClient.SendAsync(create);var dto=await created.Content.ReadFromJsonAsync<AppointmentDetailDto>(JsonOptions());
        using var otherClient=await LoginAsync(other.Email!,Password);Assert.Equal(HttpStatusCode.NotFound,(await otherClient.GetAsync($"/api/appointments/{dto!.Id}")).StatusCode);
        using var admin=await LoginAsync(Vet360.Web.Security.DemoAdminDefaults.Email,factory.DemoAdminPassword);Assert.Equal(HttpStatusCode.Forbidden,(await admin.PostAsJsonAsync("/api/appointments",new{})).StatusCode);
    }

    [Fact]
    public async Task VeterinarianApi_OnlyReturnsOwnAppointmentsAndPassiveAccountIsForbidden()
    {
        var s=await SeedAsync();using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var start=Start(s.Date,13,0).ToUniversalTime();db.Appointments.Add(new(){PetId=s.Pet.Id,ServiceId=s.Service.Id,VeterinarianId=s.Veterinarian.Id,StartDateTime=start,EndDateTime=start.AddMinutes(30),DurationMinutes=30,Price=750,Status=AppointmentStatus.Pending,CreatedAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();
        using var vet=await LoginAsync(s.Veterinarian.ApplicationUser.Email!,Password);var items=await vet.GetFromJsonAsync<List<AppointmentDto>>("/api/appointments",JsonOptions());Assert.Single(items!);
        (await db.Veterinarians.FindAsync(s.Veterinarian.Id))!.IsActive=false;await db.SaveChangesAsync();Assert.Equal(HttpStatusCode.Forbidden,(await vet.GetAsync("/api/appointments")).StatusCode);
    }

    private async Task<Scenario> SeedAsync()
    {
        using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var owner=await CreateUserAsync(RoleNames.Member);var vetUser=await CreateUserAsync(RoleNames.Veterinarian);var date=DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4));
        var clinic=new Clinic{Name=$"API Clinic {Guid.NewGuid():N}",Address="Test"};db.Clinics.Add(clinic);await db.SaveChangesAsync();
        var service=new Service{ClinicId=clinic.Id,Name=$"API Service {Guid.NewGuid():N}",DurationMinutes=30,Price=750,IsActive=true};var vet=new Veterinarian{ClinicId=clinic.Id,ApplicationUserId=vetUser.Id,ProfessionalTitle="Veteriner",IsActive=true};var pet=new Pet{OwnerId=owner.Id,Name="ApiPet",Species="Kedi",Breed="Tekir",BirthDate=new(2020,1,1),Weight=4};var spec=new Specialization{Name=$"API Spec {Guid.NewGuid():N}"};db.AddRange(service,vet,pet,spec);await db.SaveChangesAsync();
        db.AddRange(new ClinicWorkingHour{ClinicId=clinic.Id,DayOfWeek=date.DayOfWeek,StartTime=new(9,0),EndTime=new(18,0)},new VeterinarianAvailability{VeterinarianId=vet.Id,DayOfWeek=date.DayOfWeek,StartTime=new(9,0),EndTime=new(17,0)},new VeterinarianService{VeterinarianId=vet.Id,ServiceId=service.Id},new VeterinarianSpecialization{VeterinarianId=vet.Id,SpecializationId=spec.Id});await db.SaveChangesAsync();vet.ApplicationUser=vetUser;return new(owner,pet,vet,service,spec,date);
    }
    private async Task<ApplicationUser> CreateUserAsync(string role){using var scope=factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var email=$"api-{Guid.NewGuid():N}@test.local";var user=new ApplicationUser{UserName=email,Email=email,EmailConfirmed=true,FirstName="ApiVet",LastName="User"};Assert.True((await users.CreateAsync(user,Password)).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);return user;}
    private async Task<HttpClient> LoginAsync(string email,string password){var client=NewClient();var html=await (await client.GetAsync("/Account/Login")).Content.ReadAsStringAsync();var token=Token(html);using var response=await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Email",email},{"Password",password},{"__RequestVerificationToken",token}}));Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);return client;}
    private static async Task<string> AntiforgeryAsync(HttpClient client)=>Token(await (await client.GetAsync("/MemberAppointments/Create")).Content.ReadAsStringAsync());
    private static string Token(string html)=>Regex.Match(html,"name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    private HttpClient NewClient()=>factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false});
    private static DateTimeOffset Start(DateOnly date,int hour,int minute)=>new(date.ToDateTime(new(hour,minute)),TimeSpan.FromHours(3));
    private static JsonSerializerOptions JsonOptions()=>new(JsonSerializerDefaults.Web);
    private sealed record Scenario(ApplicationUser Owner,Pet Pet,Veterinarian Veterinarian,Service Service,Specialization Specialization,DateOnly Date);
}
