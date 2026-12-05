namespace HospitalIS.Models;

public class Role
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;   // Admin, Receptionist, Technician, Radiologist

    public ICollection<AppUser> Users { get; set; } = new List<AppUser>();
}
