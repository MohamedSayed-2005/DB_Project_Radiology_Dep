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

/// <summary>Shared by registration and patient profile edits.</summary>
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

    // The contact information is the phone number (patients have no email column)
    [Required(ErrorMessage = "Phone number is required.")]
    [StringLength(30), RegularExpression(@"^\+?[0-9](?:[ -]?[0-9]){6,19}$", ErrorMessage = "Enter a phone number with 7 to 20 digits.")]
    [Display(Name = "Phone")]
    public string Phone { get; set; } = string.Empty;

    [Display(Name = "Patient photo")]
    public IFormFile? Photo { get; set; }

    /// <summary>Edit page only: stored file name of the current photo.</summary>
    public string? ExistingPhotoPath { get; set; }
}
