namespace HospitalIS.Models;

public static class FileTypes
{
    public const string ReportPdf = "Report PDF";
    public const string PatientImage = "Patient Image";
}

public class FileRecord
{
    public int FileId { get; set; }
    public int? ReportId { get; set; }
    public Report? Report { get; set; }
    public int PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public int UploadedBy { get; set; }
    public AppUser Uploader { get; set; } = null!;
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FileType { get; set; } = FileTypes.PatientImage;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
