using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Member)]
public class MemberController : Controller
{
    public IActionResult Index() => View();
}
