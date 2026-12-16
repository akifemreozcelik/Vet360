using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Data;
using Vet360.Web.DTOs;

namespace Vet360.Web.Controllers.Api;

[ApiController, Route("api/veterinarians"), Authorize]
public sealed class VeterinariansApiController(ApplicationDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VeterinarianDto>>> Get(
        string? search, int? specializationId, int? serviceId,
        int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || specializationId <= 0 || serviceId <= 0 || search?.Length > 100)
            return ValidationProblem("Filtre veya sayfalama değerleri geçersiz.");
        var query = database.Veterinarians.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(search)) { var term = search.Trim(); query = query.Where(x => EF.Functions.ILike(x.ApplicationUser.FirstName + " " + x.ApplicationUser.LastName, $"%{term}%")); }
        if (specializationId.HasValue) query = query.Where(x => x.VeterinarianSpecializations.Any(m => m.SpecializationId == specializationId));
        if (serviceId.HasValue) query = query.Where(x => x.VeterinarianServices.Any(m => m.ServiceId == serviceId && m.Service.IsActive));
        return Ok(await query.OrderBy(x => x.ApplicationUser.FirstName).ThenBy(x => x.ApplicationUser.LastName)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new VeterinarianDto(x.Id, x.ApplicationUser.FirstName + " " + x.ApplicationUser.LastName, x.ProfessionalTitle,
                x.VeterinarianSpecializations.Select(m => m.Specialization.Name).OrderBy(n => n).ToList(),
                x.VeterinarianServices.Where(m => m.Service.IsActive).Select(m => m.Service.Name).OrderBy(n => n).ToList()))
            .ToListAsync(cancellationToken));
    }
}
