namespace CampusLost.Services;

/// <summary>
/// Handles safe validation, storage, and cleanup of uploaded item images.
/// </summary>
public class ImageStorageService
{
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB limit
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp"
    };

    private readonly IWebHostEnvironment _environment;

    public ImageStorageService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    /// <summary>
    /// Validates and saves an uploaded image to wwwroot/images/uploads using a GUID filename.
    /// Returns the relative web path (e.g. /images/uploads/abc123.jpg).
    /// </summary>
    public async Task<(bool Success, string? ImagePath, string? ErrorMessage)> SaveImageAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return (true, null, null);
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return (false, null, "Image file size must not exceed 5 MB.");
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            return (false, null, "Only .jpg, .jpeg, .png, and .webp image files are allowed.");
        }

        if (!AllowedContentTypes.Contains(file.ContentType))
        {
            return (false, null, "Invalid image content type.");
        }

        // Verify file magic bytes so renamed non-image files cannot bypass extension checks
        if (!await HasValidImageSignatureAsync(file))
        {
            return (false, null, "The uploaded file does not appear to be a valid JPEG, PNG, or WebP image.");
        }

        var webRoot = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var uploadFolder = Path.Combine(webRoot, "images", "uploads");
        Directory.CreateDirectory(uploadFolder);

        // Generate a completely safe server-side filename instead of trusting client input
        var safeFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadFolder, safeFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);

        return (true, $"/images/uploads/{safeFileName}", null);
    }

    public void DeleteUploadedImage(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) ||
            !imagePath.StartsWith("/images/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var webRoot = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
        var relativePath = imagePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(webRoot, relativePath);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    private static async Task<bool> HasValidImageSignatureAsync(IFormFile file)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header.AsMemory(0, header.Length));

        if (bytesRead < 4)
        {
            return false;
        }

        // JPEG: FF D8 FF
        bool isJpeg = header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        bool isPng = bytesRead >= 8 &&
                     header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                     header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;

        // WebP: "RIFF" .... "WEBP"
        bool isWebp = bytesRead >= 12 &&
                      header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F' &&
                      header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';

        return isJpeg || isPng || isWebp;
    }
}
