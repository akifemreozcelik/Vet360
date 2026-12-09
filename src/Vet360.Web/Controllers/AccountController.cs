using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Security;

namespace Vet360.Web.Controllers;

public class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationDbContext database,
    ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register() => View();

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (string.Equals(model.Email, DemoAdminDefaults.Email, StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresiyle kayıt yapılamaz.");
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim()
        };

        var createResult = await userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(createResult);
            return View(model);
        }

        IdentityResult roleResult;
        try
        {
            roleResult = await userManager.AddToRoleAsync(user, RoleNames.Member);
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Member role assignment failed for user {UserId}.", user.Id);
            ModelState.AddModelError(string.Empty, "Kayıt sırasında rol atanamadı. Lütfen daha sonra tekrar deneyin.");
            return View(model);
        }

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Kayıt sırasında rol atanamadı. Lütfen daha sonra tekrar deneyin.");
            return View(model);
        }

        await transaction.CommitAsync();
        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Member");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login() => View();

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.FindByEmailAsync(model.Email);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "E-posta veya parola hatalı.");
            return View(model);
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "E-posta veya parola hatalı.");
            return View(model);
        }

        if (await userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            return RedirectToAction("Index", "Admin");
        }

        if (await userManager.IsInRoleAsync(user, RoleNames.Veterinarian))
        {
            return RedirectToAction("Index", "Veterinarian");
        }

        return RedirectToAction("Index", "Member");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied() => View();

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            var message = error.Code switch
            {
                "DuplicateEmail" or "DuplicateUserName" => "Bu e-posta adresi zaten kullanılıyor.",
                "PasswordTooShort" => "Parola en az 10 karakter olmalıdır.",
                "PasswordRequiresDigit" => "Parola en az bir rakam içermelidir.",
                "PasswordRequiresLower" => "Parola en az bir küçük harf içermelidir.",
                "PasswordRequiresUpper" => "Parola en az bir büyük harf içermelidir.",
                "PasswordRequiresNonAlphanumeric" => "Parola en az bir özel karakter içermelidir.",
                "InvalidEmail" => "Geçerli bir e-posta adresi girin.",
                _ => "Kayıt tamamlanamadı. Bilgileri kontrol edip tekrar deneyin."
            };
            ModelState.AddModelError(string.Empty, message);
        }
    }
}

[Authorize(Roles = RoleNames.Admin)]
public class AdminController : Controller
{
    public IActionResult Index() => View();
}

[Authorize(Roles = RoleNames.Veterinarian)]
public class VeterinarianController : Controller
{
    public IActionResult Index() => View();
}

[Authorize(Roles = RoleNames.Member)]
public class MemberController : Controller
{
    public IActionResult Index() => View();
}
