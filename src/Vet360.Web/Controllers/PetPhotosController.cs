using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin + "," + RoleNames.Member)]
public class PetPhotosController(ApplicationDbContext database, PetPhotoStorage photos) : Controller
{
    [HttpGet("/PetPhotos/{id:int}")]
    public async Task<IActionResult> Show(int id)
    {
        var pet = await database.Pets.AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new { candidate.OwnerId, candidate.PhotoFileName })
            .FirstOrDefaultAsync();
        if (pet is null
            || !User.IsInRole(RoleNames.Admin)
                && pet.OwnerId != User.FindFirstValue(ClaimTypes.NameIdentifier)
            || pet.PhotoFileName is null)
        {
            return NotFound();
        }

        var photo = photos.Open(pet.PhotoFileName);
        if (photo is null)
        {
            return NotFound();
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(photo.Content, photo.ContentType);
    }
}
