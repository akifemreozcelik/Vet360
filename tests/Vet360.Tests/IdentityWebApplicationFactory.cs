using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vet360.Web.Authorization;
using Vet360.Web.Models.Entities;
using Vet360.Web.Security;
using Vet360.Web.Data;
using Xunit;

namespace Vet360.Tests;

public sealed class IdentityWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestEmailPrefix = "stage5-test-";
    private readonly string testConnectionString;

    public IdentityWebApplicationFactory()
    {
        testConnectionString = TestDatabaseSettings.GetValidatedConnectionString();
    }

    public string DemoAdminPassword =>
        Services.GetRequiredService<IConfiguration>()["DemoAdmin:Password"]
        ?? throw new InvalidOperationException("Development demo administrator configuration is missing.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = testConnectionString
            });
        });
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ApplicationDbContext>();
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseNpgsql(testConnectionString)
                    .AddInterceptors(new TestDatabaseConnectionInterceptor()));
        });
    }

    public async Task InitializeAsync()
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        using var response = await client.GetAsync("/Account/Login");
        response.EnsureSuccessStatusCode();

        using var scope = Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await EnsureTestDatabaseAsync(database);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        try
        {
            using var scope = Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await EnsureTestDatabaseAsync(database);
            var appointmentNotes = await database.ExaminationNotes.ToListAsync();
            if (appointmentNotes.Count > 0)
            {
                database.ExaminationNotes.RemoveRange(appointmentNotes);
            }
            var appointments = await database.Appointments.ToListAsync();
            if (appointments.Count > 0)
            {
                database.Appointments.RemoveRange(appointments);
            }
            var workingHours = await database.ClinicWorkingHours.ToListAsync();
            if (workingHours.Count > 0)
            {
                database.ClinicWorkingHours.RemoveRange(workingHours);
            }
            var services = await database.Services.ToListAsync();
            if (services.Count > 0)
            {
                database.Services.RemoveRange(services);
            }
            var veterinarians = await database.Veterinarians.ToListAsync();
            if (veterinarians.Count > 0)
            {
                database.Veterinarians.RemoveRange(veterinarians);
            }
            var pets = await database.Pets.ToListAsync();
            if (pets.Count > 0)
            {
                database.Pets.RemoveRange(pets);
            }
            var clinics = await database.Clinics.ToListAsync();
            if (clinics.Count > 0)
            {
                database.Clinics.RemoveRange(clinics);
            }
            await database.SaveChangesAsync();

            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var users = await userManager.Users
                .Where(user => user.Email == DemoAdminDefaults.Email
                    || user.Email != null && user.Email.StartsWith(TestEmailPrefix))
                .ToListAsync();

            foreach (var user in users)
            {
                var result = await userManager.DeleteAsync(user);
                EnsureSucceeded(result, "test user cleanup");
            }

            foreach (var roleName in new[] { RoleNames.Admin, RoleNames.Veterinarian, RoleNames.Member })
            {
                var role = await roleManager.FindByNameAsync(roleName);
                if (role is not null)
                {
                    var result = await roleManager.DeleteAsync(role);
                    EnsureSucceeded(result, "test role cleanup");
                }
            }
        }
        finally
        {
            await base.DisposeAsync();
        }
    }

    private static async Task EnsureTestDatabaseAsync(ApplicationDbContext database)
    {
        await database.Database.OpenConnectionAsync();
        var actualDatabase = await database.Database
            .SqlQueryRaw<string>("SELECT current_database() AS \"Value\"")
            .SingleAsync();
        if (!string.Equals(actualDatabase, TestDatabaseSettings.ExpectedDatabase, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Refusing test setup or cleanup against unexpected database '{actualDatabase}'.");
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var codes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException($"Identity {operation} failed with error codes: {codes}");
        }
    }
}
