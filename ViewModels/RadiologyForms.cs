using System.ComponentModel.DataAnnotations;
using HospitalIS.Models;
using HospitalIS.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HospitalIS.ViewModels;

public class RegisterViewModel : PatientFormViewModel
{
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), Display(Name = "Confirm password"), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class PatientLoginForm
{
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), Display(Name = "Confirm password"), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";
}

public class BookingForm
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a patient."), Display(Name = "Patient")]
    public int PatientId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Choose a radiologist."), Display(Name = "Radiologist")]
    public int DoctorId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Choose a technician."), Display(Name = "Technician")]
    public int TechnicianId { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Choose a modality."), Display(Name = "Modality")]
    public int ModalityId { get; set; }
    [Required, StringLength(100), Display(Name = "Body part")]
    public string BodyPart { get; set; } = "";
    [Range(1, int.MaxValue, ErrorMessage = "Choose a configuration."), Display(Name = "Configuration")]
    public int ConfigTypeId { get; set; }
    [Required, EnumDataType(typeof(Priority))]
    public Priority? Priority { get; set; }
    [BindNever, ValidateNever] public List<Technician> Technicians { get; set; } = [];
    [BindNever, ValidateNever] public List<ExamType> Exams { get; set; } = [];
    [Required, StringLength(500, MinimumLength = 3), Display(Name = "Scan request")]
    public string Request { get; set; } = "";
    [Required, Display(Name = "Date and time in Cairo")]
    public DateTime? LocalStart { get; set; }
    [BindNever, ValidateNever] public List<Doctor> Doctors { get; set; } = [];
    [BindNever] public string? PatientName { get; set; }
}

public record ProfileViewModel(Patient Patient, List<Appointment> Visits);
public record ScheduleViewModel(List<Appointment> Visits, string? Status, string? Search);
public record Workload(string Name, int Assigned, int Pending, int Done);
public record MonthCount(string Month, int Count);
public record DashboardViewModel(int Patients, int Doctors, int Technicians, int Staff, int Pending, int Unread,
    Dictionary<VisitStatus, int> Counts, int Drafts, int Finals, List<MonthCount> Monthly,
    List<Workload> DoctorWork, List<Workload> TechnicianWork);
public record CalendarViewModel(Doctor Doctor, List<Appointment> Visits, bool Configured);
public record AccountProfile(AppUser User, string Name, string? Phone, string? CalendarId, List<Appointment> Work);
public record EmployeeDirectory(List<AppUser> Users, List<Doctor> Doctors, string? SelectedRole, string SelectedStatus);
public class AccountDetails
{
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";
    [StringLength(150, MinimumLength = 3), Display(Name = "Full name")] public string? FullName { get; set; }
    [StringLength(30), RegularExpression(@"^\+?[0-9](?:[ -]?[0-9]){6,19}$", ErrorMessage = "Enter a valid phone number.")]
    public string? Phone { get; set; }
}
public class MyProfileForm : AccountDetails
{
    [DataType(DataType.Password), Display(Name = "Current password")]
    public string? CurrentPassword { get; set; }
}

public class EditAccountForm : AccountDetails
{
    [BindNever] public int UserId { get; set; }
    [BindNever] public string Role { get; set; } = "";
    [StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "New password")]
    public string? Password { get; set; }
    [Display(Name = "Sign-in access")] public AccountStatus Status { get; set; }
}
public class EmployeeForm : AccountDetails
{
    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "Initial password")]
    public string Password { get; set; } = "";
    [Required] public string Role { get; set; } = "";
    [StringLength(255), Display(Name = "Google Calendar ID")] public string? CalendarId { get; set; }
}
public class PasswordForm
{
    [Required, DataType(DataType.Password), Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";
    [Required, Compare(nameof(NewPassword)), DataType(DataType.Password), Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}
