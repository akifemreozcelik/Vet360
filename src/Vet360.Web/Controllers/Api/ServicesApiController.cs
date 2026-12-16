using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Data;
using Vet360.Web.DTOs;

namespace Vet360.Web.Controllers.Api;

[ApiController, Route("api/services"), Authorize]
public sealed class ServicesApiController(ApplicationDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ServiceDto>>> Get(
        string? search, decimal? minPrice, decimal? maxPrice, int? durationMinutes,
        int page = 1, int pageSize = 20, CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || minPrice < 0 || maxPrice < 0 || minPrice > maxPrice || durationMinutes <= 0
            || search?.Length > 100)
            return ValidationProblem("Filtre veya sayfalama değerleri geçersiz.");
        var query = database.Services.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => EF.Functions.ILike(x.Name, $"%{search.Trim()}%"));
        if (minPrice.HasValue) query = query.Where(x => x.Price >= minPrice.Value);
        if (maxPrice.HasValue) query = query.Where(x => x.Price <= maxPrice.Value);
        if (durationMinutes.HasValue) query = query.Where(x => x.DurationMinutes == durationMinutes.Value);
        return Ok(await query.OrderBy(x => x.Name).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new ServiceDto(x.Id, x.Name, x.DurationMinutes, x.Price)).ToListAsync(cancellationToken));
    }
}
