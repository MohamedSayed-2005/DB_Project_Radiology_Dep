namespace HospitalIS.Services;

public class PhotoService : IPhotoService
{
    private const long MaxBytes = 2 * 1024 * 1024;   // 2 MB
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private const string DefaultAvatar = "/images/default-avatar.svg";

    private readonly string _uploadFolder;

    public PhotoService(IWebHostEnvironment env)
    {
        _uploadFolder = Path.Combine(env.WebRootPath, "uploads");
        Directory.CreateDirectory(_uploadFolder);
    }

    public string? Validate(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return "Please choose an image file.";

        if (file.Length > MaxBytes)
            return "The photo must be 2 MB or smaller.";

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext))
            return "Only JPG, PNG or WEBP images are allowed.";

        // Check the real file signature, not only the extension
        using var stream = file.OpenReadStream();
        var header = new byte[12];
        var read = stream.Read(header, 0, header.Length);
        if (read < 12 || !HasImageSignature(header))
            return "The selected file is not a valid image.";

        return null;
    }

    public async Task<string> SaveAsync(IFormFile file)
    {
        var error = Validate(file);
        if (error != null)
            throw new InvalidOperationException(error);

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(_uploadFolder, fileName);

        await using var target = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(target);
        return fileName;
    }

    public void Delete(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return;

        // GetFileName prevents path tricks like "../../x"
        var fullPath = Path.Combine(_uploadFolder, Path.GetFileName(fileName));
        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }

    public string GetUrl(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return DefaultAvatar;
        return $"/uploads/{Path.GetFileName(fileName)}";
    }

    private static bool HasImageSignature(byte[] h)
    {
        bool jpg  = h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF;
        bool png  = h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47;
        bool webp = h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&   // "RIFF"
                    h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50;  // "WEBP"
        return jpg || png || webp;
    }
}
