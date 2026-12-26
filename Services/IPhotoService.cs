namespace HospitalIS.Services;

/// <summary>
/// Disk-only photo helper. Owned by Member A, implemented by Member B (PhotoService.cs),
/// only CALLED by Member C. It never touches the database: controllers create/delete the
/// files table rows themselves.
/// </summary>
public interface IPhotoService
{
    /// <summary>Returns an error message if the file is not acceptable, otherwise null.</summary>
    string? Validate(IFormFile file);

    /// <summary>Validates, saves to wwwroot/uploads/patients with a generated name and returns that name.</summary>
    Task<string> SaveAsync(IFormFile file);

    /// <summary>Deletes a saved photo from disk (safe with null or a missing file).</summary>
    void Delete(string? fileName);

    /// <summary>Authenticated photo URL or the default avatar.</summary>
    string GetUrl(string? fileName);
}
