namespace HospitalIS.Models;

public class Patient
{
    public int PatientId { get; set; }                 // unique patient ID (starts at 1000)
    public string FullName { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string Email { get; set; } = string.Empty;  // stored lowercase, unique
    public string? Phone { get; set; }
    public string? PhotoPath { get; set; }             // FILE NAME only, e.g. "3f2a...c1.jpg" (file lives in wwwroot/uploads)
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
