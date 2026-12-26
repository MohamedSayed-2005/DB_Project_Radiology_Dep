using System.ComponentModel.DataAnnotations.Schema;

namespace HospitalIS.Models;

/// <summary>
/// Table: patients. There is no email and no photo column: the photo is a row in
/// files with FileType = "Patient Image" (see <see cref="PhotoFileName"/>).
/// </summary>
public class Patient
{
    public int PatientId { get; set; }                  // unique patient ID, starts at 1000
    public string FullName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string Phone { get; set; } = string.Empty;
    public int? UserId { get; set; }                    // only if the patient has a login (Phase 2)
    public AppUser? User { get; set; }

    public ICollection<FileRecord> Files { get; set; } = new List<FileRecord>();

    /// <summary>
    /// Stored file name of the patient's photo (or null). Not a database column.
    /// Load the Files collection first: .Include(p => p.Files)
    /// </summary>
    [NotMapped]
    public string? PhotoFileName =>
        Files.Where(f => f.FileType == FileTypes.PatientImage)
             .OrderByDescending(f => f.UploadedAt)
             .Select(f => f.FilePath)
             .FirstOrDefault();
}
