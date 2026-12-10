using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Veterinarian)]
public class VeterinarianController : Controller
{
    public IActionResult Index() => View();
}
