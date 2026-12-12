using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Vet360.Web.Services;
using Xunit;

namespace Vet360.Tests;

public sealed class PetPhotoStorageTests
{
    [Fact]
    public void StoragePathCannotUseCaseVariantToResolveInsideWebRoot()
    {
        var contentRoot = Path.Combine(Path.GetTempPath(), $"vet360-{Guid.NewGuid():N}");
        var environment = new TestWebHostEnvironment
        {
            ContentRootPath = contentRoot,
            WebRootPath = Path.Combine(contentRoot, "wwwroot")
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Vet360:PetPhotoStoragePath"] = Path.Combine(contentRoot, "WWWROOT", "PetPhotos")
            })
            .Build();

        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
        {
            Assert.Throws<InvalidOperationException>(() => new PetPhotoStorage(environment, configuration));
        }
        else
        {
            Assert.NotNull(new PetPhotoStorage(environment, configuration));
        }
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "Vet360.Tests";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
