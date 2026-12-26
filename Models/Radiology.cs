using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HospitalIS.Models;

public static class Roles
{
    public const string Admin = "Admin", Staff = "Staff", Doctor = "Radiologist",
        Technician = "Technician", Patient = "Patient";
    public const string Reception = Admin + "," + Staff;
    public const string Team = Reception + "," + Doctor;
    public static readonly string[] Employees = [Admin, Staff, Doctor, Technician];
}

public class Doctor
{
    public int DoctorId { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    [MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
    [MaxLength(255)] public string? CalendarId { get; set; }
}

public class Technician
{
    public int TechnicianId { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    [MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
}

public class Staff
{
    public int StaffId { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    [MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
}

public class Modality
{
    public int ModalityId { get; set; }
    [MaxLength(40)] public string Name { get; set; } = "";
}

public class ConfigType
{
    public int ConfigTypeId { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
}

public class ExamType
{
    public int ExamTypeId { get; set; }
    public int ModalityId { get; set; }
    public Modality Modality { get; set; } = null!;
    public int ConfigTypeId { get; set; }
    public ConfigType ConfigType { get; set; } = null!;
    [MaxLength(100)] public string Name { get; set; } = "";
    [NotMapped] public string Label => $"{Modality.Name} · {Name} · {ConfigType.Name}";
}

public enum VisitStatus { Booked, Performed, Reported, Cancelled }
public enum ReportStatus { Draft, Final }
public enum Priority { Routine, Urgent, Emergency }

public class Appointment
{
    public int AppointmentId { get; set; }
    public int PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public int DoctorId { get; set; }
    public Doctor Doctor { get; set; } = null!;
    public int TechnicianId { get; set; }
    public Technician Technician { get; set; } = null!;
    public int ExamTypeId { get; set; }
    public ExamType ExamType { get; set; } = null!;
    public int CreatedBy { get; set; }
    public AppUser Creator { get; set; } = null!;
    public Priority Priority { get; set; }
    [MaxLength(500)] public string Request { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime BookedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RescheduledAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public VisitStatus Status { get; set; }
    public Study? Study { get; set; }
    [NotMapped] public Report? Report => Study?.Report;
    // Google accepts lower-case hex as a client-supplied ID. Retry the same resource after a timeout.
    [MaxLength(255)] public string GoogleEventId { get; set; } = Guid.NewGuid().ToString("N");
    public bool CalendarPending { get; set; } = true;
    public bool CalendarPublished { get; set; }
    [ConcurrencyCheck] public int Revision { get; set; }
}

public class Study
{
    public int StudyId { get; set; }
    public int AppointmentId { get; set; }
    public Appointment Appointment { get; set; } = null!;
    public int DoctorId { get; set; }
    public Report? Report { get; set; }
    public int PerformedBy { get; set; }
    public Technician Performer { get; set; } = null!;
    public DateTime PerformedAt { get; set; }
}

public class Report
{
    public int ReportId { get; set; }
    public int StudyId { get; set; }
    public Study Study { get; set; } = null!;
    [MaxLength(255)] public string? AttachmentName { get; set; }
    [MaxLength(255)] public string? AttachmentPath { get; set; }
    [MaxLength(10)] public string? AttachmentType { get; set; }
    public int DoctorId { get; set; }
    public Doctor Doctor { get; set; } = null!;
    public ReportStatus Status { get; set; }
    [MaxLength(4000)] public string Findings { get; set; } = "";
    [MaxLength(2000)] public string Impression { get; set; } = "";
    public DateTime? ReportedAt { get; set; }
    public ICollection<FileRecord> Files { get; set; } = new List<FileRecord>();
}

public class Inquiry
{
    public int InquiryId { get; set; }
    [Required, StringLength(120, MinimumLength = 2), Display(Name = "Your name")]
    public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";
    [Required, StringLength(1500, MinimumLength = 8)]
    public string Message { get; set; } = "";
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }
}
