using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.Enums;
using Vet360.Web.Services;
using Xunit;

namespace Vet360.Tests;

public sealed class AppointmentSystemTests(IdentityWebApplicationFactory factory) : IClassFixture<IdentityWebApplicationFactory>
{
    private const string Password = "Vet360Test!2026";

    [Fact]
    public async Task Create_UsesOwnedPetAndServerPriceDuration()
    {
        var s = await SeedAsync(); using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
        var result = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 0));
        Assert.True(result.Succeeded); var stored = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Appointments.SingleAsync(x => x.Id == result.AppointmentId);
        Assert.Equal(AppointmentStatus.Pending, stored.Status); Assert.Equal(30, stored.DurationMinutes); Assert.Equal(750m, stored.Price);
    }

    [Fact]
    public async Task Create_RejectsAnotherOwnersPet()
    {
        var s = await SeedAsync(); var other = await CreateUserAsync(RoleNames.Member); using var scope = factory.Services.CreateScope();
        Assert.False((await scope.ServiceProvider.GetRequiredService<IAppointmentService>().CreateAsync(other.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 0))).Succeeded);
    }

    [Theory]
    [InlineData("service")]
    [InlineData("veterinarian")]
    [InlineData("mapping")]
    [InlineData("missing-service")]
    [InlineData("missing-veterinarian")]
    public async Task Create_RejectsInactiveOrUnassignedResources(string invalid)
    {
        var s = await SeedAsync(); using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (invalid == "service") (await db.Services.FindAsync(s.Service.Id))!.IsActive = false;
        else if (invalid == "veterinarian") (await db.Veterinarians.FindAsync(s.Veterinarian.Id))!.IsActive = false;
        else if (invalid == "mapping") db.VeterinarianServices.Remove(await db.VeterinarianServices.SingleAsync(x => x.VeterinarianId == s.Veterinarian.Id && x.ServiceId == s.Service.Id));
        await db.SaveChangesAsync();
        var serviceId = invalid == "missing-service" ? int.MaxValue : s.Service.Id;
        var veterinarianId = invalid == "missing-veterinarian" ? int.MaxValue : s.Veterinarian.Id;
        var result = await scope.ServiceProvider.GetRequiredService<IAppointmentService>().CreateAsync(s.Owner.Id, s.Pet.Id, serviceId, veterinarianId, s.Date, new(10, 0)); Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Slots_RespectClinicVeterinarianHoursAndPast()
    {
        var s = await SeedAsync(); using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
        var slots = await service.GetAvailableSlotsAsync(s.Service.Id, s.Veterinarian.Id, s.Date);
        Assert.Contains(slots, x => x.Value == "09:00"); Assert.Contains(slots, x => x.Value == "16:30"); Assert.DoesNotContain(slots, x => x.Value == "16:45");
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); (await db.ClinicWorkingHours.SingleAsync(x => x.ClinicId == s.Clinic.Id && x.DayOfWeek == s.Date.DayOfWeek)).IsClosed = true; await db.SaveChangesAsync();
        Assert.Empty(await service.GetAvailableSlotsAsync(s.Service.Id, s.Veterinarian.Id, s.Date));
        Assert.Empty(await service.GetAvailableSlotsAsync(s.Service.Id, s.Veterinarian.Id, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2))));
    }

    [Fact]
    public async Task Conflicts_BlockVeterinarianAndPetButAllowAdjacent()
    {
        var s = await SeedAsync(); using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
        Assert.True((await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 0))).Succeeded);
        var otherPet = await AddPetAsync(s.Owner.Id, "İkinci"); Assert.False((await service.CreateAsync(s.Owner.Id, otherPet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 15))).Succeeded);
        var other = await SeedAsync(s.Date); Assert.False((await service.CreateAsync(s.Owner.Id, s.Pet.Id, other.Service.Id, other.Veterinarian.Id, s.Date, new(10, 15))).Succeeded);
        Assert.True((await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 30))).Succeeded);
    }

    [Fact]
    public async Task RejectedAndCancelledReleaseSlot()
    {
        var s = await SeedAsync(); using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>(); var member = new AppointmentActor(s.Owner.Id, RoleNames.Member); var admin = new AppointmentActor("admin", RoleNames.Admin);
        var first = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(11, 0)); Assert.True((await service.ChangeStatusAsync(admin, first.AppointmentId!.Value, AppointmentStatus.Rejected)).Succeeded);
        var second = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(11, 0)); Assert.True(second.Succeeded); Assert.True((await service.ChangeStatusAsync(member, second.AppointmentId!.Value, AppointmentStatus.Cancelled)).Succeeded);
        Assert.Contains(await service.GetAvailableSlotsAsync(s.Service.Id, s.Veterinarian.Id, s.Date), x => x.Value == "11:00");
    }

    [Fact]
    public async Task ConcurrentBooking_AllowsOnlyOne()
    {
        var s = await SeedAsync();
        async Task<AppointmentCommandResult> Book() { using var scope = factory.Services.CreateScope(); return await scope.ServiceProvider.GetRequiredService<IAppointmentService>().CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(12, 0)); }
        var results = await Task.WhenAll(Book(), Book()); Assert.Single(results, x => x.Succeeded);
    }

    [Fact]
    public async Task StatusTransitions_EnforceRoleAndState()
    {
        var s = await SeedAsync(); using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>(); var created = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(13, 0));
        Assert.False((await service.ChangeStatusAsync(new(s.Owner.Id, RoleNames.Member), created.AppointmentId!.Value, AppointmentStatus.Approved)).Succeeded);
        Assert.True((await service.ChangeStatusAsync(new(s.Veterinarian.ApplicationUserId, RoleNames.Veterinarian), created.AppointmentId.Value, AppointmentStatus.Approved)).Succeeded);
        Assert.False((await service.ChangeStatusAsync(new("admin", RoleNames.Admin), created.AppointmentId.Value, AppointmentStatus.Rejected)).Succeeded);
    }

    [Fact]
    public async Task Update_AllowsOnlyOwnerOfPendingAppointmentAndRefreshesSnapshot()
    {
        var s = await SeedAsync(); var otherOwner = await CreateUserAsync(RoleNames.Member);
        using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
        var created = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 0));
        Assert.False((await service.UpdateAsync(new(otherOwner.Id, RoleNames.Member), created.AppointmentId!.Value,
            s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 30))).Succeeded);
        Assert.True((await service.UpdateAsync(new(s.Owner.Id, RoleNames.Member), created.AppointmentId.Value,
            s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(10, 30))).Succeeded);
        var updated = await service.GetAsync(new(s.Owner.Id, RoleNames.Member), created.AppointmentId.Value);
        var local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(updated!.StartUtc, "Europe/Istanbul");
        Assert.Equal(new TimeOnly(10, 30), TimeOnly.FromDateTime(local.DateTime));
        Assert.Equal(AppointmentStatus.Pending, updated.Status);
    }

    [Fact]
    public async Task Delete_EnforcesOwnershipAndPreservesApprovedRecords()
    {
        var s = await SeedAsync(); var otherOwner = await CreateUserAsync(RoleNames.Member);
        using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
        var first = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(11, 0));
        Assert.False((await service.DeleteAsync(new(otherOwner.Id, RoleNames.Member), first.AppointmentId!.Value)).Succeeded);
        Assert.True((await service.DeleteAsync(new(s.Owner.Id, RoleNames.Member), first.AppointmentId.Value)).Succeeded);
        Assert.Null(await service.GetAsync(new(s.Owner.Id, RoleNames.Member), first.AppointmentId.Value));
        var second = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(11, 30));
        Assert.True((await service.ChangeStatusAsync(new(s.Veterinarian.ApplicationUserId, RoleNames.Veterinarian), second.AppointmentId!.Value, AppointmentStatus.Approved)).Succeeded);
        Assert.False((await service.DeleteAsync(new("admin", RoleNames.Admin), second.AppointmentId.Value)).Succeeded);
        Assert.NotNull(await service.GetAsync(new("admin", RoleNames.Admin), second.AppointmentId.Value));
    }

    [Fact]
    public async Task Details_EnforceMemberAndVeterinarianOwnership()
    {
        var s = await SeedAsync(); var otherOwner = await CreateUserAsync(RoleNames.Member); var otherVet = await CreateUserAsync(RoleNames.Veterinarian); using var scope = factory.Services.CreateScope(); var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>(); var created = await service.CreateAsync(s.Owner.Id, s.Pet.Id, s.Service.Id, s.Veterinarian.Id, s.Date, new(14, 0));
        Assert.Null(await service.GetAsync(new(otherOwner.Id, RoleNames.Member), created.AppointmentId!.Value)); Assert.Null(await service.GetAsync(new(otherVet.Id, RoleNames.Veterinarian), created.AppointmentId.Value)); Assert.NotNull(await service.GetAsync(new(s.Owner.Id, RoleNames.Member), created.AppointmentId.Value));
    }

    [Fact]
    public async Task Complete_IsAtomicAuthorizedAndUnique()
    {
        var s = await SeedAsync(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1))); using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); var start = DateTimeOffset.UtcNow.AddHours(-1);
        var appointment = new Appointment { PetId=s.Pet.Id,ServiceId=s.Service.Id,VeterinarianId=s.Veterinarian.Id,StartDateTime=start,EndDateTime=start.AddMinutes(30),DurationMinutes=30,Price=750,Status=AppointmentStatus.Approved,CreatedAt=start.AddDays(-1)}; db.Appointments.Add(appointment); await db.SaveChangesAsync(); var service=scope.ServiceProvider.GetRequiredService<IAppointmentService>();
        Assert.False((await service.CompleteAsync(new(s.Owner.Id,RoleNames.Member),appointment.Id,"Not")).Succeeded); Assert.True((await service.CompleteAsync(new(s.Veterinarian.ApplicationUserId,RoleNames.Veterinarian),appointment.Id,"Muayene tamamlandı")).Succeeded); Assert.False((await service.CompleteAsync(new(s.Veterinarian.ApplicationUserId,RoleNames.Veterinarian),appointment.Id,"Tekrar")).Succeeded);
        Assert.Equal(AppointmentStatus.Completed,(await db.Appointments.FindAsync(appointment.Id))!.Status); Assert.Equal(1,await db.ExaminationNotes.CountAsync(x=>x.AppointmentId==appointment.Id));
    }

    [Fact]
    public async Task Complete_RejectsPendingAndFutureAppointments()
    {
        var s=await SeedAsync(); using var scope=factory.Services.CreateScope(); var service=scope.ServiceProvider.GetRequiredService<IAppointmentService>(); var created=await service.CreateAsync(s.Owner.Id,s.Pet.Id,s.Service.Id,s.Veterinarian.Id,s.Date,new(15,0)); var actor=new AppointmentActor(s.Veterinarian.ApplicationUserId,RoleNames.Veterinarian);
        Assert.False((await service.CompleteAsync(actor,created.AppointmentId!.Value,"Erken")).Succeeded); Assert.True((await service.ChangeStatusAsync(actor,created.AppointmentId.Value,AppointmentStatus.Approved)).Succeeded); Assert.False((await service.CompleteAsync(actor,created.AppointmentId.Value,"Erken")).Succeeded);
    }

    [Fact]
    public async Task AdminFilters_ReturnOnlyMatches()
    {
        var s=await SeedAsync(); using var scope=factory.Services.CreateScope(); var service=scope.ServiceProvider.GetRequiredService<IAppointmentService>(); await service.CreateAsync(s.Owner.Id,s.Pet.Id,s.Service.Id,s.Veterinarian.Id,s.Date,new(16,0));
        var items=await service.ListAsync(new("admin",RoleNames.Admin),new(s.Date,s.Veterinarian.Id,s.Service.Id,AppointmentStatus.Pending)); Assert.Single(items); Assert.Equal(s.Service.Id,(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Appointments.SingleAsync(x=>x.Id==items[0].Id)).ServiceId);
    }

    [Fact]
    public async Task PassiveVeterinarian_CannotListOrManageAppointments()
    {
        var s=await SeedAsync(); using var scope=factory.Services.CreateScope(); var service=scope.ServiceProvider.GetRequiredService<IAppointmentService>(); var created=await service.CreateAsync(s.Owner.Id,s.Pet.Id,s.Service.Id,s.Veterinarian.Id,s.Date,new(9,30)); var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); (await db.Veterinarians.FindAsync(s.Veterinarian.Id))!.IsActive=false; await db.SaveChangesAsync(); var actor=new AppointmentActor(s.Veterinarian.ApplicationUserId,RoleNames.Veterinarian);
        Assert.Empty(await service.ListAsync(actor)); Assert.False((await service.ChangeStatusAsync(actor,created.AppointmentId!.Value,AppointmentStatus.Approved)).Succeeded);
    }

    [Fact]
    public async Task AppointmentPosts_RequireAuthenticationAndAntiforgery()
    {
        using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false});
        Assert.Equal(HttpStatusCode.Redirect,(await client.PostAsync("/MemberAppointments/Create",new FormUrlEncodedContent([]))).StatusCode);
        using var admin=await LoginAdminAsync(); Assert.Equal(HttpStatusCode.BadRequest,(await admin.PostAsync("/AdminAppointments/Approve/1",new FormUrlEncodedContent([]))).StatusCode);
    }

    [Fact]
    public async Task VeterinarianCalendar_ShowsOnlyOwnAppointmentsAndWorkingHours()
    {
        var own = await SeedAsync();
        var other = await SeedAsync(own.Date);
        string veterinarianEmail;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            veterinarianEmail = await db.Users.Where(x => x.Id == own.Veterinarian.ApplicationUserId).Select(x => x.Email!).SingleAsync();
            (await db.Pets.FindAsync(own.Pet.Id))!.Name = "Takvim Hastası";
            (await db.Pets.FindAsync(other.Pet.Id))!.Name = "Başka Veteriner Hastası";
            await db.SaveChangesAsync();
            var service = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
            Assert.True((await service.CreateAsync(own.Owner.Id, own.Pet.Id, own.Service.Id, own.Veterinarian.Id, own.Date, new(10, 0))).Succeeded);
            Assert.True((await service.CreateAsync(other.Owner.Id, other.Pet.Id, other.Service.Id, other.Veterinarian.Id, other.Date, new(11, 0))).Succeeded);
            Assert.Contains(await service.ListAsync(new(own.Veterinarian.ApplicationUserId, RoleNames.Veterinarian)), x => x.PetName == "Takvim Hastası");
        }
        using var client = await LoginAsync(veterinarianEmail, Password);
        var listResponse = await client.GetAsync("/VeterinarianAppointments");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var listHtml = WebUtility.HtmlDecode(await listResponse.Content.ReadAsStringAsync());
        Assert.Contains("Takvim Hastası", listHtml);
        var response = await client.GetAsync($"/VeterinarianAppointments/Calendar?week={own.Date:yyyy-MM-dd}");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Takvim Hastası", html);
        Assert.Contains("09:00–17:00", html);
        Assert.DoesNotContain("Başka Veteriner Hastası", html);
    }

    [Fact]
    public async Task VeterinarianCalendar_RequiresVeterinarianAuthentication()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/VeterinarianAppointments/Calendar")).StatusCode);
    }

    private async Task<Scenario> SeedAsync(DateOnly? date=null)
    {
        using var scope=factory.Services.CreateScope(); var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); var owner=await CreateUserAsync(RoleNames.Member); var vetUser=await CreateUserAsync(RoleNames.Veterinarian);
        var clinic=new Clinic{Name=$"Clinic {Guid.NewGuid():N}",Address="Test"}; db.Clinics.Add(clinic); await db.SaveChangesAsync(); var target=date??DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        db.ClinicWorkingHours.Add(new(){ClinicId=clinic.Id,DayOfWeek=target.DayOfWeek,StartTime=new(8,0),EndTime=new(18,0),IsClosed=false}); var vet=new Veterinarian{ClinicId=clinic.Id,ApplicationUserId=vetUser.Id,ProfessionalTitle="Veteriner",IsActive=true}; var service=new Service{ClinicId=clinic.Id,Name=$"Service {Guid.NewGuid():N}",DurationMinutes=30,Price=750,IsActive=true}; var pet=new Pet{OwnerId=owner.Id,Name="Pet",Species="Kedi",Breed="Tekir",BirthDate=new(2020,1,1),Weight=4}; db.AddRange(vet,service,pet); await db.SaveChangesAsync();
        db.AddRange(new VeterinarianService{VeterinarianId=vet.Id,ServiceId=service.Id},new VeterinarianAvailability{VeterinarianId=vet.Id,DayOfWeek=target.DayOfWeek,StartTime=new(9,0),EndTime=new(17,0)}); await db.SaveChangesAsync(); vet.ApplicationUserId=vetUser.Id; return new(owner,pet,vet,service,clinic,target);
    }
    private async Task<ApplicationUser> CreateUserAsync(string role){using var scope=factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();var email=$"stage9-{Guid.NewGuid():N}@test.local";var user=new ApplicationUser{UserName=email,Email=email,EmailConfirmed=true,FirstName="Test",LastName="User"};Assert.True((await users.CreateAsync(user,Password)).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);return user;}
    private async Task<Pet> AddPetAsync(string ownerId,string name){using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var pet=new Pet{OwnerId=ownerId,Name=name,Species="Kedi",Breed="Tekir",BirthDate=new(2020,1,1),Weight=4};db.Pets.Add(pet);await db.SaveChangesAsync();return pet;}
    private async Task<HttpClient> LoginAdminAsync(){var client=factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false});var get=await client.GetAsync("/Account/Login");var html=await get.Content.ReadAsStringAsync();var token=System.Text.RegularExpressions.Regex.Match(html,"name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Email",Vet360.Web.Security.DemoAdminDefaults.Email},{"Password",factory.DemoAdminPassword},{"__RequestVerificationToken",token}}));return client;}
    private async Task<HttpClient> LoginAsync(string email,string password){var client=factory.CreateClient(new WebApplicationFactoryClientOptions{AllowAutoRedirect=false});var get=await client.GetAsync("/Account/Login");var html=await get.Content.ReadAsStringAsync();var token=System.Text.RegularExpressions.Regex.Match(html,"name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;var response=await client.PostAsync("/Account/Login",new FormUrlEncodedContent(new Dictionary<string,string>{{"Email",email},{"Password",password},{"__RequestVerificationToken",token}}));Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);return client;}
    private sealed record Scenario(ApplicationUser Owner,Pet Pet,Veterinarian Veterinarian,Service Service,Clinic Clinic,DateOnly Date);
}
