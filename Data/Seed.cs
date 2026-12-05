using HospitalIS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Data;

/// <summary>Creates roles, test staff accounts and ~30 fake patients (only if the tables are empty).</summary>
public static class Seed
{
    public const string TestPassword = "Passw0rd!";

    public static async Task RunAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var hasher = sp.GetRequiredService<IPasswordHasher<AppUser>>();

        // 1) Roles
        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Role { RoleName = "Admin" },
                new Role { RoleName = "Receptionist" },
                new Role { RoleName = "Technician" },
                new Role { RoleName = "Radiologist" });
            await db.SaveChangesAsync();
        }

        // 2) Test accounts (password hashed, never stored as plain text)
        if (!await db.Users.AnyAsync())
        {
            var roles = await db.Roles.ToDictionaryAsync(r => r.RoleName, r => r.RoleId);

            void AddUser(string email, string role)
            {
                var u = new AppUser { Email = email, RoleId = roles[role] };
                u.PasswordHash = hasher.HashPassword(u, TestPassword);
                db.Users.Add(u);
            }

            AddUser("admin@hospital.test", "Admin");
            AddUser("reception@hospital.test", "Receptionist");
            AddUser("tech@hospital.test", "Technician");
            AddUser("radiologist@hospital.test", "Radiologist");
            await db.SaveChangesAsync();
        }

        // 3) Fake patients for the list page (no photos -> default avatar is shown)
        if (!await db.Patients.AnyAsync())
        {
            string[] first = { "Mariam", "Omar", "Youssef", "Nour", "Salma", "Ahmed", "Hana", "Karim", "Laila", "Tarek" };
            string[] last = { "Nabil", "Hassan", "Adel" };

            for (int i = 0; i < 30; i++)
            {
                var f = first[i % first.Length];
                var l = last[i / first.Length];
                db.Patients.Add(new Patient
                {
                    FullName = $"{f} {l}",
                    DateOfBirth = new DateOnly(1960 + (i * 7) % 45, 1 + (i % 12), 1 + (i % 28)),
                    Email = $"{f.ToLowerInvariant()}.{l.ToLowerInvariant()}@example.test",
                    Phone = $"+20100{1000000 + i * 7919:D7}"
                });
            }
            await db.SaveChangesAsync();
        }
    }
}
