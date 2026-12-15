using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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

public sealed class McpIntegrationTests(IdentityWebApplicationFactory factory) : IClassFixture<IdentityWebApplicationFactory>
{
    private const string Password = "Vet360Mcp!2026";

    [Fact]
    public async Task AnonymousAndInvalidBearer_AreRejectedByProtocolEndpoint()
    {
        using var anonymous = NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(anonymous, "initialize", InitializeParams())).StatusCode);
        anonymous.DefaultRequestHeaders.Authorization = new("Bearer", "invalid-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(anonymous, "initialize", InitializeParams())).StatusCode);
    }

    [Fact]
    public async Task InitializeAndToolsList_UseRealMcpJsonRpcProtocol()
    {
        var member = await CreateUserAsync(RoleNames.Member); using var client = await McpClientAsync(member);
        using var initialize = await SendAsync(client, "initialize", InitializeParams());
        initialize.EnsureSuccessStatusCode(); var initialized = await ReadJsonAsync(initialize);
        Assert.Equal("2.0", initialized.RootElement.GetProperty("jsonrpc").GetString());
        Assert.Equal("2025-11-25", initialized.RootElement.GetProperty("result").GetProperty("protocolVersion").GetString());

        using var list = await SendAsync(client, "tools/list", new { }); list.EnsureSuccessStatusCode();
        var json = await ReadJsonAsync(list); var tools = json.RootElement.GetProperty("result").GetProperty("tools");
        Assert.Equal(3, tools.GetArrayLength());
        Assert.Equal(["asi_takvimi", "randevu_olustur", "uygun_saatler"],
            tools.EnumerateArray().Select(x => x.GetProperty("name").GetString()!).Order().ToArray());
    }

    [Fact]
    public async Task TokenBecomesInvalidAfterSecurityStampChanges()
    {
        var member = await CreateUserAsync(RoleNames.Member); using var client = await McpClientAsync(member);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, "tools/list", new { })).StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var current = await users.FindByIdAsync(member.Id);
            Assert.NotNull(current);
            Assert.True((await users.UpdateSecurityStampAsync(current!)).Succeeded);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, "tools/list", new { })).StatusCode);
    }

    [Fact]
    public async Task NonMemberToken_CannotUseMemberTools()
    {
        var admin = await CreateUserAsync(RoleNames.Admin); using var client = await McpClientAsync(admin);
        var result = await CallToolAsync(client, "asi_takvimi", new { petId = (int?)null });
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task AsiTakvimi_EnforcesPetOwnership()
    {
        var owner = await CreateUserAsync(RoleNames.Member); var other = await CreateUserAsync(RoleNames.Member);
        int petId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var pet = new Pet { OwnerId = other.Id, Name = "Başkasının Kedisi", Species = "Kedi", Breed = "Tekir", BirthDate = new(2020, 1, 1), Weight = 4 };
            db.Pets.Add(pet); await db.SaveChangesAsync(); petId = pet.Id;
        }
        using var client = await McpClientAsync(owner); var result = await CallToolAsync(client, "asi_takvimi", new { petId });
        Assert.False(result.GetProperty("success").GetBoolean());
    }

    [Fact]
    public async Task UygunSaatlerAndRandevuOlustur_UseSharedServiceAndOwnerScope()
    {
        var scenario = await SeedAppointmentAsync(); using var client = await McpClientAsync(scenario.Owner);
        var slots = await CallToolAsync(client, "uygun_saatler", new { veterinarianId = scenario.Veterinarian.Id, serviceId = scenario.Service.Id, date = scenario.Date.ToString("yyyy-MM-dd"), petId = scenario.Pet.Id });
        Assert.True(slots.GetProperty("success").GetBoolean());
        Assert.Contains(slots.GetProperty("slots").EnumerateArray(), x => x.GetString() == "10:00");

        var start = new DateTimeOffset(scenario.Date.ToDateTime(new(10, 0)), TimeSpan.FromHours(3));
        var created = await CallToolAsync(client, "randevu_olustur", new { petId = scenario.Pet.Id, serviceId = scenario.Service.Id, veterinarianId = scenario.Veterinarian.Id, startTime = start });
        Assert.True(created.GetProperty("success").GetBoolean());
        Assert.Equal(nameof(AppointmentStatus.Pending), created.GetProperty("appointment").GetProperty("status").GetString());
    }

    [Fact]
    public async Task OriginMismatch_IsRejectedBeforeMcpProcessing()
    {
        var member = await CreateUserAsync(RoleNames.Member); using var client = await McpClientAsync(member);
        using var request = Request("tools/list", new { }); request.Headers.Add("Origin", "https://evil.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    private static object InitializeParams() => new { protocolVersion = "2025-11-25", capabilities = new { }, clientInfo = new { name = "Vet360.Tests", version = "1.0" } };
    private HttpClient NewClient() => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    private async Task<HttpClient> McpClientAsync(ApplicationUser user)
    {
        var client = NewClient(); using var scope = factory.Services.CreateScope();
        var token = scope.ServiceProvider.GetRequiredService<McpTokenService>().Create(user.Id, user.SecurityStamp ?? string.Empty);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token); return client;
    }
    private static HttpRequestMessage Request(string method, object parameters)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = parameters }) };
        request.Headers.Accept.Add(new("application/json")); request.Headers.Accept.Add(new("text/event-stream"));
        request.Headers.Add("MCP-Protocol-Version", "2025-11-25"); return request;
    }
    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, object parameters) => client.SendAsync(Request(method, parameters));
    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
            text = string.Join('\n', text.Split('\n').Where(x => x.StartsWith("data: ")).Select(x => x[6..]));
        return JsonDocument.Parse(text);
    }
    private static async Task<JsonElement> CallToolAsync(HttpClient client, string name, object arguments)
    {
        using var response = await SendAsync(client, "tools/call", new { name, arguments }); response.EnsureSuccessStatusCode();
        using var json = await ReadJsonAsync(response); var text = json.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        using var payload = JsonDocument.Parse(text); return payload.RootElement.Clone();
    }
    private async Task<ApplicationUser> CreateUserAsync(string role)
    {
        using var scope = factory.Services.CreateScope(); var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var email = $"mcp-{Guid.NewGuid():N}@test.local"; var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FirstName = "Mcp", LastName = "Test" };
        Assert.True((await users.CreateAsync(user, Password)).Succeeded); Assert.True((await users.AddToRoleAsync(user, role)).Succeeded); return user;
    }
    private async Task<Scenario> SeedAppointmentAsync()
    {
        var owner = await CreateUserAsync(RoleNames.Member); var vetUser = await CreateUserAsync(RoleNames.Veterinarian); var date = NextWeekday();
        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var clinic = new Clinic { Name = $"MCP Klinik {Guid.NewGuid():N}", Address = "Test", Phone = "555" };
        db.Clinics.Add(clinic); await db.SaveChangesAsync();
        var vet = new Veterinarian { ClinicId = clinic.Id, ApplicationUserId = vetUser.Id, ProfessionalTitle = "Veteriner", IsActive = true };
        var service = new Service { ClinicId = clinic.Id, Name = $"MCP Hizmet {Guid.NewGuid():N}", DurationMinutes = 30, Price = 750, IsActive = true };
        var pet = new Pet { OwnerId = owner.Id, Name = "MCP Pet", Species = "Kedi", Breed = "Tekir", BirthDate = new(2020, 1, 1), Weight = 4 };
        db.AddRange(vet, service, pet); await db.SaveChangesAsync();
        db.AddRange(new VeterinarianService { VeterinarianId = vet.Id, ServiceId = service.Id },
            new VeterinarianAvailability { VeterinarianId = vet.Id, DayOfWeek = date.DayOfWeek, StartTime = new(9, 0), EndTime = new(17, 0) },
            new ClinicWorkingHour { ClinicId = clinic.Id, DayOfWeek = date.DayOfWeek, StartTime = new(8, 0), EndTime = new(18, 0), IsClosed = false });
        await db.SaveChangesAsync(); return new(owner, pet, vet, service, date);
    }
    private static DateOnly NextWeekday() { var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)); while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) date = date.AddDays(1); return date; }
    private sealed record Scenario(ApplicationUser Owner, Pet Pet, Veterinarian Veterinarian, Service Service, DateOnly Date);
}
