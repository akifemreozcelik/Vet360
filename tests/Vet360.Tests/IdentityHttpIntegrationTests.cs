using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Security;
using Xunit;

namespace Vet360.Tests;

public class IdentityHttpIntegrationTests(IdentityWebApplicationFactory factory)
    : IClassFixture<IdentityWebApplicationFactory>
{
    private const string MemberPassword = "MemberTest!2026";
    private readonly IdentityWebApplicationFactory factory = factory;

    [Fact]
    public async Task Startup_CreatesTheThreeApplicationRoles()
    {
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        Assert.True(await roles.RoleExistsAsync(RoleNames.Admin));
        Assert.True(await roles.RoleExistsAsync(RoleNames.Veterinarian));
        Assert.True(await roles.RoleExistsAsync(RoleNames.Member));
        Assert.Equal(3, await roles.Roles.CountAsync());
    }

    [Fact]
    public async Task TestDatabaseGuard_RejectsApplicationDatabaseBeforeOpeningConnection()
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<IdentityHttpIntegrationTests>()
            .Build();
        var testConnectionString = configuration.GetConnectionString("TestConnection")
            ?? throw new InvalidOperationException("The test database connection secret is missing.");
        var wrongDatabaseConnection = new NpgsqlConnectionStringBuilder(testConnectionString)
        {
            Database = "vet360_db"
        };
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(wrongDatabaseConnection.ConnectionString)
            .AddInterceptors(new TestDatabaseConnectionInterceptor())
            .Options;

        await using var database = new ApplicationDbContext(options);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => database.Database.OpenConnectionAsync());

        Assert.Contains("Refusing test connection to unexpected database", exception.Message);
        Assert.Equal(System.Data.ConnectionState.Closed, database.Database.GetDbConnection().State);

        await using var directConnection = new NpgsqlConnection(wrongDatabaseConnection.ConnectionString);
        var accessDenied = await Assert.ThrowsAsync<PostgresException>(() => directConnection.OpenAsync());
        Assert.Equal("42501", accessDenied.SqlState);
        Assert.Equal(System.Data.ConnectionState.Closed, directConnection.State);
    }

    [Fact]
    public async Task Home_PresentsClinicContentWithoutProjectStageLabels()
    {
        using var client = NewClient();
        using var response = await client.GetAsync("/");
        var body = await GetRenderedTextAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Evcil dostların sağlığı için", body);
        Assert.Contains("360° takip", body);
        Assert.Contains("Hizmetlerimiz", body);
        Assert.Contains("Veterinerlerimiz", body);
        Assert.DoesNotContain("Aşama", body);
        Assert.DoesNotContain("Geliştirme Durumu", body);
    }

    [Fact]
    public async Task IdentitySeeding_IsIdempotent()
    {
        await IdentitySeeder.InitializeAsync(
            factory.Services,
            factory.Services.GetRequiredService<IHostEnvironment>(),
            factory.Services.GetRequiredService<IConfiguration>());

        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        Assert.Equal(3, await roles.Roles.CountAsync());
        Assert.Equal(1, await users.Users.CountAsync(user => user.Email == DemoAdminDefaults.Email));
    }

    [Fact]
    public async Task DevelopmentDemoAdmin_IsSeededWithTheConfiguredPasswordAndAdminRole()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(DemoAdminDefaults.Email);

        Assert.NotNull(admin);
        Assert.True(await users.CheckPasswordAsync(admin, factory.DemoAdminPassword));
        Assert.NotEqual(factory.DemoAdminPassword, admin.PasswordHash);
        Assert.Equal(new[] { RoleNames.Admin }, await users.GetRolesAsync(admin));
    }

    [Fact]
    public async Task RepeatedSeeding_DoesNotResetAnExistingAdminPassword()
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByEmailAsync(DemoAdminDefaults.Email);
        Assert.NotNull(admin);

        const string replacementPassword = "ReplacementAdmin!2026";
        var token = await users.GeneratePasswordResetTokenAsync(admin);
        var changeResult = await users.ResetPasswordAsync(admin, token, replacementPassword);
        Assert.True(changeResult.Succeeded);
        Assert.True(await users.CheckPasswordAsync(admin, replacementPassword));
        var replacementHash = admin.PasswordHash;

        try
        {
            await IdentitySeeder.InitializeAsync(
                factory.Services,
                factory.Services.GetRequiredService<IHostEnvironment>(),
                factory.Services.GetRequiredService<IConfiguration>());

            Assert.Equal(replacementHash, admin.PasswordHash);
            Assert.True(await users.CheckPasswordAsync(admin, replacementPassword));
        }
        finally
        {
            await scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Entry(admin)
                .ReloadAsync();
            var restoreToken = await users.GeneratePasswordResetTokenAsync(admin);
            var restoreResult = await users.ResetPasswordAsync(admin, restoreToken, factory.DemoAdminPassword);
            Assert.True(
                restoreResult.Succeeded,
                string.Join(", ", restoreResult.Errors.Select(error => error.Code)));
        }
    }

    [Fact]
    public async Task Registration_CreatesAndSignsInAMember()
    {
        using var client = NewClient();
        using var response = await RegisterAsync(client, NewEmail());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Member", GetLocation(response));
        using var panel = await client.GetAsync("/Member");
        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
    }

    [Fact]
    public async Task Registration_AssignsOnlyTheMemberRole()
    {
        var email = NewEmail();
        using var client = NewClient();
        using var response = await RegisterAsync(client, email);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);

        Assert.NotNull(user);
        Assert.Equal(new[] { RoleNames.Member }, await users.GetRolesAsync(user));
    }

    [Fact]
    public async Task Registration_RollsBackTheUserWhenMemberRoleAssignmentFails()
    {
        var email = NewEmail();
        using var scope = factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var memberRole = await roles.FindByNameAsync(RoleNames.Member);
        Assert.NotNull(memberRole);
        Assert.True((await roles.DeleteAsync(memberRole)).Succeeded);

        try
        {
            using var client = NewClient();
            using var response = await RegisterAsync(client, email);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.Null(await users.FindByEmailAsync(email));
        }
        finally
        {
            Assert.True((await roles.CreateAsync(new IdentityRole(RoleNames.Member))).Succeeded);
        }
    }

    [Fact]
    public async Task Registration_IgnoresAnInjectedAdminRole()
    {
        var email = NewEmail();
        using var client = NewClient();
        using var response = await RegisterAsync(client, email, ("Role", RoleNames.Admin));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);

        Assert.NotNull(user);
        Assert.Equal(new[] { RoleNames.Member }, await users.GetRolesAsync(user));
    }

    [Fact]
    public async Task Registration_IgnoresAnInjectedVeterinarianRole()
    {
        var email = NewEmail();
        using var client = NewClient();
        using var response = await RegisterAsync(client, email, ("Role", RoleNames.Veterinarian));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);

        Assert.NotNull(user);
        Assert.Equal(new[] { RoleNames.Member }, await users.GetRolesAsync(user));
    }

    [Fact]
    public async Task Registration_RejectsTheReservedAdminEmail()
    {
        using var client = NewClient();
        using var response = await RegisterAsync(client, DemoAdminDefaults.Email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await GetRenderedTextAsync(response);
        Assert.Contains("Bu e-posta adresiyle kayıt yapılamaz", body);
    }

    [Fact]
    public async Task Registration_RejectsDuplicateEmail()
    {
        var email = NewEmail();
        await CreateTestUserAsync(email, RoleNames.Member);
        using var client = NewClient();
        using var response = await RegisterAsync(client, email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("zaten kullanılıyor", await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task Registration_RejectsInvalidEmail()
    {
        using var client = NewClient();
        using var response = await RegisterAsync(client, "not-an-email");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Geçerli bir e-posta", await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task Registration_RequiresAllIdentityFields()
    {
        using var client = NewClient();
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Register");
        using var response = await client.PostAsync(
            "/Account/Register",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await GetRenderedTextAsync(response);
        Assert.Contains("Ad zorunludur", body);
        Assert.Contains("Soyad zorunludur", body);
        Assert.Contains("E-posta adresi zorunludur", body);
        Assert.Contains("Parola zorunludur", body);
        Assert.Contains("Parola tekrarı zorunludur", body);
    }

    [Fact]
    public async Task Registration_RejectsPasswordConfirmationMismatch()
    {
        using var client = NewClient();
        using var response = await RegisterAsync(
            client,
            NewEmail(),
            password: MemberPassword,
            confirmation: "Different!2026");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Parolalar eşleşmiyor", await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task Registration_RejectsWeakMemberPassword()
    {
        using var client = NewClient();
        using var response = await RegisterAsync(
            client,
            NewEmail(),
            password: "weak",
            confirmation: "weak");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await GetRenderedTextAsync(response);
        Assert.Contains("Parola", body);
        Assert.DoesNotContain("Üye Paneli", body);
    }

    [Fact]
    public async Task Login_AcceptsTheDemoAdminAndRedirectsToItsPanel()
    {
        using var client = NewClient();
        using var response = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Admin", GetLocation(response));
    }

    [Fact]
    public async Task Login_RejectsAnIncorrectPassword()
    {
        using var client = NewClient();
        using var response = await LoginAsync(client, DemoAdminDefaults.Email, "WrongPassword!2026");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("E-posta veya parola hatalı", await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task Login_RejectsAnUnknownEmail()
    {
        using var client = NewClient();
        using var response = await LoginAsync(client, NewEmail(), MemberPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("E-posta veya parola hatalı", await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task Login_LocksAnAccountAfterFiveFailedAttempts()
    {
        var email = NewEmail();
        await CreateTestUserAsync(email, RoleNames.Member);
        using var client = NewClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var response = await LoginAsync(client, email, "IncorrectPassword!2026");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.True(await users.IsLockedOutAsync(user));

        using var correctPassword = await LoginAsync(client, email, MemberPassword);
        Assert.Equal(HttpStatusCode.OK, correctPassword.StatusCode);
        Assert.True(await users.IsLockedOutAsync(user));
    }

    [Fact]
    public async Task LoginCookie_IsHttpOnlyAndUsesSameSiteLax()
    {
        using var client = NewClient();
        using var response = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);

        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith("Vet360.Identity=", StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/Admin")]
    [InlineData("/Veterinarian")]
    [InlineData("/Member")]
    public async Task ProtectedPanels_ChallengeAnonymousVisitors(string path)
    {
        using var client = NewClient();
        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", GetLocation(response));
    }

    [Fact]
    public async Task Admin_CanOpenTheAdminPanel()
    {
        using var client = NewClient();
        using var login = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);
        using var panel = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        Assert.Contains("Yönetim Paneli", await GetRenderedTextAsync(panel));
    }

    [Fact]
    public async Task Member_CannotOpenTheAdminPanel()
    {
        using var client = NewClient();
        await CreateAndLoginAsync(client, RoleNames.Member);
        using var response = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(response));
    }

    [Fact]
    public async Task Member_CannotOpenTheVeterinarianPanel()
    {
        using var client = NewClient();
        await CreateAndLoginAsync(client, RoleNames.Member);
        using var response = await client.GetAsync("/Veterinarian");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(response));
    }

    [Fact]
    public async Task Veterinarian_CanOpenItsPanel()
    {
        using var client = NewClient();
        var veterinarian = await CreateAndLoginAsync(client, RoleNames.Veterinarian);
        using var response = await client.GetAsync("/Veterinarian");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Veteriner Paneli", await GetRenderedTextAsync(response));
        Assert.Contains(veterinarian.FirstName, await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task Veterinarian_CannotOpenTheAdminPanel()
    {
        using var client = NewClient();
        await CreateAndLoginAsync(client, RoleNames.Veterinarian);
        using var response = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", GetLocation(response));
    }

    [Fact]
    public async Task Member_CanOpenItsPanel()
    {
        using var client = NewClient();
        await CreateAndLoginAsync(client, RoleNames.Member);
        using var response = await client.GetAsync("/Member");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Üye Paneli", await GetRenderedTextAsync(response));
    }

    [Fact]
    public async Task ExistingMember_RetainsRoleClaimsAndPanelAccessAfterSeeding()
    {
        var email = NewEmail();
        var member = await CreateTestUserAsync(email, RoleNames.Member);

        await IdentitySeeder.InitializeAsync(
            factory.Services,
            factory.Services.GetRequiredService<IHostEnvironment>(),
            factory.Services.GetRequiredService<IConfiguration>());

        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var existingMember = await users.FindByIdAsync(member.Id);

            Assert.NotNull(existingMember);
            Assert.Equal(new[] { RoleNames.Member }, await users.GetRolesAsync(existingMember));
        }

        using var client = NewClient();
        using var login = await LoginAsync(client, email, MemberPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.StartsWith("/Member", GetLocation(login));

        using var panel = await client.GetAsync("/Member");
        var body = await GetRenderedTextAsync(panel);

        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        Assert.Contains("Üye Paneli", body);
        Assert.Contains("Aşı Takvimi", body);
    }

    [Fact]
    public async Task Logout_EndsTheAuthenticatedSession()
    {
        using var client = NewClient();
        using var login = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);
        var token = await GetAntiforgeryTokenAsync(client, "/Admin");
        using var logout = await client.PostAsync(
            "/Account/Logout",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));
        using var protectedResponse = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, protectedResponse.StatusCode);
        Assert.StartsWith("/Account/Login", GetLocation(protectedResponse));
    }

    [Fact]
    public async Task Logout_RejectsGetAndLeavesTheSessionActive()
    {
        using var client = NewClient();
        using var login = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);
        using var logout = await client.GetAsync("/Account/Logout");
        using var protectedResponse = await client.GetAsync("/Admin");

        Assert.True(logout.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task Logout_RequiresAValidAntiforgeryToken()
    {
        using var client = NewClient();
        using var login = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);
        using var missing = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent([]));
        var token = await GetAntiforgeryTokenAsync(client, "/Admin");
        using var invalid = await client.PostAsync(
            "/Account/Logout",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = $"{token}invalid"
            }));
        using var protectedResponse = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task LoginAndRegistration_RequireAntiforgeryTokens()
    {
        using var client = NewClient();
        using var login = await client.PostAsync(
            "/Account/Login",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = DemoAdminDefaults.Email,
                ["Password"] = factory.DemoAdminPassword
            }));
        using var registration = await client.PostAsync(
            "/Account/Register",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["FirstName"] = "Test",
                ["LastName"] = "Member",
                ["Email"] = NewEmail(),
                ["Password"] = MemberPassword,
                ["ConfirmPassword"] = MemberPassword
            }));

        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, registration.StatusCode);
    }

    [Fact]
    public async Task Login_IgnoresAnExternalReturnUrl()
    {
        using var client = NewClient();
        using var response = await LoginAsync(
            client,
            DemoAdminDefaults.Email,
            factory.DemoAdminPassword,
            ("returnUrl", "https://example.invalid/"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin", GetLocation(response));
    }

    [Fact]
    public async Task RegisteredPassword_IsStoredAsAnIdentityHash()
    {
        var email = NewEmail();
        using var client = NewClient();
        using var response = await RegisterAsync(client, email);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email);

        Assert.NotNull(user);
        Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
        Assert.NotEqual(MemberPassword, user.PasswordHash);
        Assert.True(await users.CheckPasswordAsync(user, MemberPassword));
    }

    [Fact]
    public async Task DemoAdminShortPassword_IsRejectedOutsideDevelopmentAndForMembers()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DemoAdmin:Enabled"] = "true",
                ["DemoAdmin:Password"] = factory.DemoAdminPassword
            })
            .Build();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            IdentitySeeder.InitializeAsync(
                factory.Services,
                new FixedHostEnvironment(Environments.Production),
                configuration));

        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var member = NewUser(NewEmail());
        var result = await users.CreateAsync(member, factory.DemoAdminPassword);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, error => error.Code.StartsWith("Password", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExistingDemoAdmin_IsLockedWhenDisabledOutsideDevelopment()
    {
        var disabledConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DemoAdmin:Enabled"] = "false"
            })
            .Build();

        try
        {
            await IdentitySeeder.InitializeAsync(
                factory.Services,
                new FixedHostEnvironment(Environments.Production),
                disabledConfiguration);

            using var scope = factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = await users.FindByEmailAsync(DemoAdminDefaults.Email);
            Assert.NotNull(admin);
            Assert.True(await users.IsLockedOutAsync(admin));
        }
        finally
        {
            await IdentitySeeder.InitializeAsync(
                factory.Services,
                factory.Services.GetRequiredService<IHostEnvironment>(),
                factory.Services.GetRequiredService<IConfiguration>());
        }
    }

    [Fact]
    public async Task DisablingExistingDemoAdmin_InvalidatesItsActiveSession()
    {
        using var client = NewClient();
        using var login = await LoginAsync(client, DemoAdminDefaults.Email, factory.DemoAdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        using var before = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        var disabledConfiguration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DemoAdmin:Enabled"] = "false"
            })
            .Build();

        try
        {
            await IdentitySeeder.InitializeAsync(
                factory.Services,
                new FixedHostEnvironment(Environments.Production),
                disabledConfiguration);

            using var after = await client.GetAsync("/Admin");
            Assert.Equal(HttpStatusCode.Redirect, after.StatusCode);
            Assert.StartsWith("/Account/Login", GetLocation(after));
        }
        finally
        {
            await IdentitySeeder.InitializeAsync(
                factory.Services,
                factory.Services.GetRequiredService<IHostEnvironment>(),
                factory.Services.GetRequiredService<IConfiguration>());
        }
    }

    private HttpClient NewClient() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false
    });

    private async Task<HttpResponseMessage> RegisterAsync(
        HttpClient client,
        string email,
        params (string Key, string Value)[] extraFields)
    {
        return await RegisterAsync(
            client,
            email,
            MemberPassword,
            MemberPassword,
            extraFields);
    }

    private async Task<HttpResponseMessage> RegisterAsync(
        HttpClient client,
        string email,
        string password,
        string confirmation,
        params (string Key, string Value)[] extraFields)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Register");
        var fields = new Dictionary<string, string>
        {
            ["FirstName"] = "Test",
            ["LastName"] = "Member",
            ["Email"] = email,
            ["Password"] = password,
            ["ConfirmPassword"] = confirmation,
            ["__RequestVerificationToken"] = token
        };
        foreach (var field in extraFields)
        {
            fields[field.Key] = field.Value;
        }

        return await client.PostAsync("/Account/Register", new FormUrlEncodedContent(fields));
    }

    private async Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string email,
        string password,
        params (string Key, string Value)[] extraFields)
    {
        var token = await GetAntiforgeryTokenAsync(client, "/Account/Login");
        var fields = new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false",
            ["__RequestVerificationToken"] = token
        };
        foreach (var field in extraFields)
        {
            fields[field.Key] = field.Value;
        }

        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(fields));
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

    private static async Task<string> GetRenderedTextAsync(HttpResponseMessage response)
    {
        var html = await response.Content.ReadAsStringAsync();
        return WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]+>", " "));
    }

    private static string GetLocation(HttpResponseMessage response)
    {
        var location = response.Headers.Location
            ?? throw new InvalidOperationException("The response did not contain a redirect location.");
        return location.IsAbsoluteUri ? location.PathAndQuery : location.ToString();
    }

    private async Task<ApplicationUser> CreateAndLoginAsync(HttpClient client, string roleName)
    {
        var user = await CreateTestUserAsync(NewEmail(), roleName);
        using var response = await LoginAsync(client, user.Email!, MemberPassword);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return user;
    }

    private async Task<ApplicationUser> CreateTestUserAsync(string email, string roleName)
    {
        using var scope = factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = NewUser(email);
        var createResult = await users.CreateAsync(user, MemberPassword);
        Assert.True(createResult.Succeeded, string.Join(", ", createResult.Errors.Select(error => error.Code)));
        var roleResult = await users.AddToRoleAsync(user, roleName);
        Assert.True(roleResult.Succeeded, string.Join(", ", roleResult.Errors.Select(error => error.Code)));
        if (roleName == RoleNames.Veterinarian)
        {
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var clinic = await database.Clinics.OrderBy(candidate => candidate.Id).FirstOrDefaultAsync();
            if (clinic is null)
            {
                clinic = new Clinic { Name = "Identity Test Clinic", Address = "Test Address" };
                database.Clinics.Add(clinic);
                await database.SaveChangesAsync();
            }

            database.Veterinarians.Add(new Veterinarian
            {
                ClinicId = clinic.Id,
                ApplicationUserId = user.Id,
                ProfessionalTitle = "Veteriner Hekim",
                IsActive = true
            });
            await database.SaveChangesAsync();
        }

        return user;
    }

    private static ApplicationUser NewUser(string email) => new()
    {
        UserName = email,
        Email = email,
        EmailConfirmed = true,
        FirstName = "Test",
        LastName = "Member"
    };

    private static string NewEmail() => $"{IdentityWebApplicationFactory.TestEmailPrefix}{Guid.NewGuid():N}@example.test";

    private sealed class FixedHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = typeof(Program).Assembly.GetName().Name!;
        public string ContentRootPath { get; set; } = Directory.GetCurrentDirectory();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
