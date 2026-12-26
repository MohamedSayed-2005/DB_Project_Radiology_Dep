using HospitalIS.Models;
using HospitalIS.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Data;

/// <summary>Creates roles, test accounts and ~30 fake patients (only when the tables are empty).</summary>
public static class Seed
{
    public const string TestPassword = "Passw0rd!";

    public static async Task RunAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher<AppUser>>();

        await using var tx = await db.Database.BeginTransactionAsync();
        var roles = await db.Roles.ToDictionaryAsync(r => r.RoleName);
        foreach (var role in Roles.Employees.Append(Roles.Patient))
        {
            if (roles.ContainsKey(role)) continue;
            roles[role] = new Role { RoleName = role };
            db.Roles.Add(roles[role]);
        }
        await db.SaveChangesAsync();
        // Later restarts must respect edits and deletions made by the administrator.
        var users = await db.Users.Where(u => u.Role.RoleName != Roles.Patient).WithProfiles().ToListAsync();
        var upgradingPhase1 = users.Any(u => u.Role.RoleName == Roles.Staff && u.Staff == null);
        void Demo(string prefix, string role)
        {
            var email = prefix + "@hospital.test";
            if (users.Any(u => u.Email == email)) return;
            var user = new AppUser { Email = email, Role = roles[role] };
            user.PasswordHash = hasher.HashPassword(user, TestPassword);
            db.Users.Add(user);
            users.Add(user);
        }
        var empty = users.Count == 0;
        if (empty)
        {
            Demo("admin", Roles.Admin);
            Demo("nour.staff", Roles.Staff);
            Demo("mariam.radiologist", Roles.Doctor);
        }
        if (upgradingPhase1 || empty)
        {
            Demo("omar.radiologist", Roles.Doctor);
            Demo("hana.technician", Roles.Technician);
            Demo("yousef.technician", Roles.Technician);
        }
        await db.SaveChangesAsync();

        foreach (var u in users)
        {
            var (name, phone) = u.Email switch
            {
                "mariam.radiologist@hospital.test" => ("Dr. Mariam Farouk", "+201000000001"),
                "omar.radiologist@hospital.test" => ("Dr. Omar Amin", "+201000000002"),
                "hana.technician@hospital.test" => ("Hana Hassan", "+201000000003"),
                "yousef.technician@hospital.test" => ("Yousef Ali", "+201000000004"),
                "nour.staff@hospital.test" => ("Nour Adel", "+201000000005"),
                _ => ($"Employee #{u.UserId}", "Unrecorded")
            };
            if (u.Role.RoleName == Roles.Doctor && u.Doctor == null)
                db.Doctors.Add(new Doctor { User = u, FullName = name, Phone = phone });
            if (u.Role.RoleName == Roles.Technician && u.Technician == null)
                db.Technicians.Add(new Technician { User = u, FullName = name, Phone = phone });
            if (u.Role.RoleName == Roles.Staff && u.Staff == null)
                db.Staff.Add(new Staff { User = u, FullName = name, Phone = phone });
        }
        await db.SaveChangesAsync();

        // Fake patients (no photo rows, so the default avatar is shown)
        if (!await db.Patients.AnyAsync())
        {
            string[] first = { "Mariam", "Omar", "Youssef", "Nour", "Salma", "Ahmed", "Hana", "Karim", "Laila", "Tarek" };
            string[] last = { "Nabil", "Hassan", "Adel" };

            for (int i = 0; i < 30; i++)
            {
                db.Patients.Add(new Patient
                {
                    FullName = $"{first[i % first.Length]} {last[i / first.Length]}",
                    DateOfBirth = new DateOnly(1960 + (i * 7) % 45, 1 + (i % 12), 1 + (i % 28)),
                    Phone = $"+20100{1000000 + i * 7919:D7}"
                });
            }
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
    }
}
