namespace HospitalIS.Services;

/// <summary>
/// Contract owned by Member A, implemented by Member B (PhotoService.cs), only CALLED by Member C.
/// </summary>
public interface IPhotoService
{
    /// <summary>Returns an error message if the file is not acceptable, otherwise null.</summary>
    string? Validate(IFormFile file);

    /// <summary>Validates, saves to wwwroot/uploads with a generated name and returns that file name.</summary>
    Task<string> SaveAsync(IFormFile file);

    /// <summary>Deletes a saved photo (safe to call with null or a missing file).</summary>
    void Delete(string? fileName);

    /// <summary>Public URL for an <c>img src</c>: "/uploads/xxx.jpg" or the default avatar.</summary>
    string GetUrl(string? fileName);
}
