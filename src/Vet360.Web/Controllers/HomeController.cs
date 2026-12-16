using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Models;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

public class HomeController(IHomePageService homePage) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        return View(await homePage.GetAsync(cancellationToken));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
