namespace HospitalIS.Models;

public enum AccountStatus { Active, Disabled, Archived }

/// <summary>A login account (table: users).</summary>
public class AppUser
{
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public int LoginVersion { get; set; }
    // An account has at most one role-specific profile. Administrators have none.
    public Doctor? Doctor { get; set; }
    public Technician? Technician { get; set; }
    public Staff? Staff { get; set; }
    public Patient? Patient { get; set; }
    public string ProfileName => Doctor?.FullName ?? Technician?.FullName ?? Staff?.FullName ?? Patient?.FullName ?? "Administrator";
    public string? ProfilePhone => Doctor?.Phone ?? Technician?.Phone ?? Staff?.Phone ?? Patient?.Phone;
    public void UpdateContact(string name, string phone)
    {
        if (Doctor != null) { Doctor.FullName = name; Doctor.Phone = phone; }
        if (Technician != null) { Technician.FullName = name; Technician.Phone = phone; }
        if (Staff != null) { Staff.FullName = name; Staff.Phone = phone; }
        if (Patient != null) { Patient.FullName = name; Patient.Phone = phone; }
    }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
