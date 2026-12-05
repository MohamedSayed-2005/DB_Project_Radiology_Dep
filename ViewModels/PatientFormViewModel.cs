using System.ComponentModel.DataAnnotations;

namespace HospitalIS.ViewModels;

/// <summary>Date of birth must be a real date, not in the future and not before 1900.</summary>
public class ValidBirthDateAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is DateTime d)
        {
            if (d.Date > DateTime.Today)
                return new ValidationResult("Date of birth cannot be in the future.");
            if (d.Year < 1900)
                return new ValidationResult("Enter a realistic date of birth.");
        }
        return ValidationResult.Success;
    }
}

/// <summary>Used by Member B (Create) and re-used by Member C (Edit).</summary>
public class PatientFormViewModel
{
    public int PatientId { get; set; }                       // 0 on create, set on edit

    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Name must be between 3 and 150 characters.")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Date of birth is required.")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    [ValidBirthDate]
    [Display(Name = "Date of birth")]
    public DateTime? DateOfBirth { get; set; }

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [RegularExpression(@"^\+?[0-9\s\-]{7,20}$", ErrorMessage = "Enter a valid phone number (7 to 20 digits).")]
    [Display(Name = "Phone")]
    public string? Phone { get; set; }

    [Display(Name = "Patient photo")]
    public IFormFile? Photo { get; set; }

    /// <summary>Edit page only: current saved photo file name.</summary>
    public string? ExistingPhotoPath { get; set; }
}
