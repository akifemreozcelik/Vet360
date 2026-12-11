using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Vet360.Web.Models.ViewModels;

public class VeterinarianServicesViewModel
{
    [BindNever]
    public string VeterinarianName { get; set; } = string.Empty;

    public int[]? ServiceIds { get; set; }

    [BindNever]
    public IReadOnlyList<VeterinarianServiceOptionViewModel> Options { get; set; } = [];
}

public class VeterinarianServiceOptionViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public bool IsAssigned { get; set; }
}
