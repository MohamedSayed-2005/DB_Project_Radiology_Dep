namespace HospitalIS.Services;

public class PhotoService : IPhotoService
{
    private const long MaxBytes = 2 * 1024 * 1024;   // 2 MB
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private const string DefaultAvatar = "/images/default-avatar.svg";
    private const string UrlFolder = "/Files/Photo?name=";

    private readonly string _folder;

    public PhotoService(IWebHostEnvironment env)
    {
        _folder = Path.Combine(env.WebRootPath, "uploads", "patients");
        Directory.CreateDirectory(_folder);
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
        if (read < 12 || !HasImageSignature(header, ext))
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

        await using var target = new FileStream(Path.Combine(_folder, fileName), FileMode.Create);
        await file.CopyToAsync(target);
        return fileName;
    }

    public void Delete(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return;

        // GetFileName blocks path tricks like "../../x"
        var fullPath = Path.Combine(_folder, Path.GetFileName(fileName));
        if (File.Exists(fullPath))
            File.Delete(fullPath);
    }

    public string GetUrl(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return DefaultAvatar;
        return UrlFolder + Uri.EscapeDataString(Path.GetFileName(fileName));
    }

    private static bool HasImageSignature(byte[] h, string extension)
    {
        bool jpg  = h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF;
        bool png  = h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47;
        bool webp = h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46 &&   // "RIFF"
                    h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50;  // "WEBP"
        return extension switch
        {
            ".jpg" or ".jpeg" => jpg,
            ".png" => png && h[4] == 13 && h[5] == 10 && h[6] == 26 && h[7] == 10,
            ".webp" => webp,
            _ => false
        };
    }
}
