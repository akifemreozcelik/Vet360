using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using SkiaSharp;

namespace Vet360.Web.Services;

public sealed class PetPhotoStorage
{
    public const long MaximumUploadBytes = 5 * 1024 * 1024;
    private const long MaximumPixels = 16_000_000;
    private const int MaximumFileNameLength = 100;
    private static readonly string[] AllowedFileExtensions = [".jpg", ".png", ".webp"];
    private readonly string storagePath;

    public PetPhotoStorage(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var configuredPath = configuration["Vet360:PetPhotoStoragePath"];
        var rootPath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "PetPhotos")
            : Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(environment.ContentRootPath, configuredPath);

        storagePath = Path.GetFullPath(rootPath);
        var webRoot = Path.GetFullPath(environment.WebRootPath
            ?? Path.Combine(environment.ContentRootPath, "wwwroot"));
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (storagePath.StartsWith(
            Path.TrimEndingDirectorySeparator(webRoot) + Path.DirectorySeparatorChar,
            comparison)
            || string.Equals(storagePath, webRoot, comparison))
        {
            throw new InvalidOperationException("Pet photos must be stored outside the web root.");
        }
    }

    public async Task<string> SaveAsync(IFormFile upload, CancellationToken cancellationToken = default)
    {
        if (upload.Length <= 0 || upload.Length > MaximumUploadBytes)
        {
            throw new InvalidPetPhotoException("Fotoğraf boş olamaz ve 5 MB sınırını aşamaz.");
        }

        var content = await ReadBoundedAsync(upload, cancellationToken);
        await using var imageStream = new MemoryStream(content, writable: false);

        using var codec = SKCodec.Create(imageStream);
        if (codec is null)
        {
            throw new InvalidPetPhotoException("Geçerli bir JPEG, PNG veya WebP fotoğrafı seçin.");
        }

        var extension = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Jpeg => ".jpg",
            SKEncodedImageFormat.Png => ".png",
            SKEncodedImageFormat.Webp => ".webp",
            _ => null
        };
        if (extension is null)
        {
            throw new InvalidPetPhotoException("Yalnızca JPEG, PNG veya WebP fotoğrafları yüklenebilir.");
        }

        var imageInfo = codec.Info;
        if (imageInfo.Width <= 0
            || imageInfo.Height <= 0
            || (long)imageInfo.Width * imageInfo.Height > MaximumPixels)
        {
            throw new InvalidPetPhotoException("Fotoğraf boyutları desteklenen sınırların dışında.");
        }

        using var decodedImage = SKBitmap.Decode(codec);
        if (decodedImage is null
            || decodedImage.Width != imageInfo.Width
            || decodedImage.Height != imageInfo.Height)
        {
            throw new InvalidPetPhotoException("Fotoğraf içeriği geçersiz veya bozuk.");
        }

        Directory.CreateDirectory(storagePath);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var temporaryPath = Path.Combine(storagePath, $"{Guid.NewGuid():N}.tmp");
        var finalPath = ResolvePath(fileName);
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, content, cancellationToken);
            File.Move(temporaryPath, finalPath);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }

        return fileName;
    }

    public FilePhoto? Open(string fileName)
    {
        var path = ResolvePath(fileName);
        if (!File.Exists(path))
        {
            return null;
        }

        var contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => throw new InvalidOperationException("Stored pet photo has an unsupported file extension.")
        };

        return new FilePhoto(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), contentType);
    }

    public void Delete(string? fileName)
    {
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            File.Delete(ResolvePath(fileName));
        }
    }

    private string ResolvePath(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        if (fileName.Length > MaximumFileNameLength
            || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || fileName.Contains('/') || fileName.Contains('\\')
            || Path.GetFileName(fileName) != fileName
            || !AllowedFileExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
            || fileName.Length != 32 + extension.Length
            || fileName[..32].Any(character => !Uri.IsHexDigit(character)))
        {
            throw new InvalidOperationException("Stored pet photo name is invalid.");
        }

        return Path.Combine(storagePath, fileName);
    }

    private static async Task<byte[]> ReadBoundedAsync(
        IFormFile upload,
        CancellationToken cancellationToken)
    {
        await using var stream = upload.OpenReadStream();
        using var buffer = new MemoryStream((int)Math.Min(upload.Length, MaximumUploadBytes));
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            total += read;
            if (total > MaximumUploadBytes)
            {
                throw new InvalidPetPhotoException("Fotoğraf 5 MB sınırını aşamaz.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}

public sealed record FilePhoto(Stream Content, string ContentType);

public sealed class InvalidPetPhotoException(string message, Exception? innerException = null)
    : Exception(message, innerException);
