using Microsoft.AspNetCore.Identity;
using Vet360.Web.Models.Entities;

namespace Vet360.Web.Security;

public sealed class DemoAdminPasswordValidator(
    IHostEnvironment environment,
    IConfiguration configuration) : IPasswordValidator<ApplicationUser>
{
    private readonly PasswordValidator<ApplicationUser> defaultValidator = new();

    public Task<IdentityResult> ValidateAsync(
        UserManager<ApplicationUser> manager,
        ApplicationUser user,
        string? password)
    {
        var demoPassword = configuration["DemoAdmin:Password"];
        var demoEnabled = configuration.GetValue<bool>("DemoAdmin:Enabled");
        var isDemoAdmin = string.Equals(
            user.Email,
            DemoAdminDefaults.Email,
            StringComparison.OrdinalIgnoreCase);

        if (environment.IsDevelopment()
            && demoEnabled
            && isDemoAdmin
            && !string.IsNullOrEmpty(demoPassword)
            && string.Equals(password, demoPassword, StringComparison.Ordinal))
        {
            return Task.FromResult(IdentityResult.Success);
        }

        return defaultValidator.ValidateAsync(manager, user, password);
    }
}
