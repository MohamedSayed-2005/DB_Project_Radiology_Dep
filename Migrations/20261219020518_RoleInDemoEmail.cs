using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalIS.Migrations
{
    /// <inheritdoc />
    public partial class RoleInDemoEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE users AS u
                SET email = demo.new_email, login_version = u.login_version + 1
                FROM roles AS r, (VALUES
                    ('mariam@hospital.test', 'mariam.radiologist@hospital.test', 'Radiologist'),
                    ('omar@hospital.test', 'omar.radiologist@hospital.test', 'Radiologist'),
                    ('hana@hospital.test', 'hana.technician@hospital.test', 'Technician'),
                    ('yousef@hospital.test', 'yousef.technician@hospital.test', 'Technician'),
                    ('nour@hospital.test', 'nour.staff@hospital.test', 'Staff')
                ) AS demo(old_email, new_email, role_name)
                WHERE u.email = demo.old_email
                  AND r.role_id = u.role_id AND r.role_name = demo.role_name
                  AND NOT EXISTS (SELECT 1 FROM users WHERE lower(email) = demo.new_email);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE users AS u
                SET email = demo.new_email, login_version = u.login_version + 1
                FROM roles AS r, (VALUES
                    ('mariam.radiologist@hospital.test', 'mariam@hospital.test', 'Radiologist'),
                    ('omar.radiologist@hospital.test', 'omar@hospital.test', 'Radiologist'),
                    ('hana.technician@hospital.test', 'hana@hospital.test', 'Technician'),
                    ('yousef.technician@hospital.test', 'yousef@hospital.test', 'Technician'),
                    ('nour.staff@hospital.test', 'nour@hospital.test', 'Staff')
                ) AS demo(old_email, new_email, role_name)
                WHERE u.email = demo.old_email
                  AND r.role_id = u.role_id AND r.role_name = demo.role_name
                  AND NOT EXISTS (SELECT 1 FROM users WHERE lower(email) = demo.new_email);
                """);
        }
    }
}
