using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;

namespace Vet360.Web.Security;

public static class IdentitySeeder
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IHostEnvironment environment,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var demoAdminEnabled = configuration.GetValue<bool>("DemoAdmin:Enabled");
        if (demoAdminEnabled && !environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "DemoAdmin can only be enabled in the Development environment.");
        }

        var demoAdminPassword = configuration["DemoAdmin:Password"];
        if (demoAdminEnabled && string.IsNullOrWhiteSpace(demoAdminPassword))
        {
            throw new InvalidOperationException(
                "DemoAdmin:Password must be supplied through secure configuration.");
        }

        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        foreach (var roleName in new[] { RoleNames.Admin, RoleNames.Veterinarian, RoleNames.Member })
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            EnsureSucceeded(result, "role creation");
        }

        var admin = await userManager.FindByEmailAsync(DemoAdminDefaults.Email);
        if (!demoAdminEnabled)
        {
            if (admin is not null)
            {
                var securityStateChanged = false;
                if (!admin.LockoutEnabled)
                {
                    EnsureSucceeded(
                        await userManager.SetLockoutEnabledAsync(admin, true),
                        "demo administrator lockout enablement");
                    securityStateChanged = true;
                }

                if (admin.LockoutEnd != DateTimeOffset.MaxValue)
                {
                    EnsureSucceeded(
                        await userManager.SetLockoutEndDateAsync(admin, DateTimeOffset.MaxValue),
                        "demo administrator deactivation");
                    securityStateChanged = true;
                }

                if (securityStateChanged)
                {
                    EnsureSucceeded(
                        await userManager.UpdateSecurityStampAsync(admin),
                        "demo administrator session invalidation");
                }
            }
        }
        else
        {
            if (admin is null)
            {
                admin = new ApplicationUser
                {
                    UserName = DemoAdminDefaults.Email,
                    Email = DemoAdminDefaults.Email,
                    EmailConfirmed = true,
                    FirstName = "Vet360",
                    LastName = "Admin"
                };

                var createResult = await userManager.CreateAsync(admin, demoAdminPassword!);
                EnsureSucceeded(createResult, "demo administrator creation");
            }

            if (!await userManager.IsInRoleAsync(admin, RoleNames.Admin))
            {
                var roleResult = await userManager.AddToRoleAsync(admin, RoleNames.Admin);
                EnsureSucceeded(roleResult, "demo administrator role assignment");
            }

            if (!admin.LockoutEnabled)
            {
                EnsureSucceeded(
                    await userManager.SetLockoutEnabledAsync(admin, true),
                    "demo administrator lockout enablement");
            }

            if (admin.LockoutEnd.HasValue)
            {
                EnsureSucceeded(
                    await userManager.SetLockoutEndDateAsync(admin, null),
                    "demo administrator activation");
                EnsureSucceeded(
                    await userManager.UpdateSecurityStampAsync(admin),
                    "demo administrator session invalidation");
            }
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errorCodes = string.Join(", ", result.Errors.Select(error => error.Code));
            throw new InvalidOperationException(
                $"Identity {operation} failed with error codes: {errorCodes}");
        }
    }
}
