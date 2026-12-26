using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HospitalIS.Migrations
{
    /// <inheritdoc />
    public partial class ArchiveAndExamCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "login_version",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "users",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Active");

            // Preserve access decisions before retiring the old boolean flag.
            migrationBuilder.Sql("""
                UPDATE users SET status = 'Disabled' WHERE is_disabled;
                UPDATE users AS u SET email = names.new_email
                FROM (VALUES
                    ('staff@hospital.test','nour@hospital.test'),
                    ('technician@hospital.test','hana@hospital.test'),
                    ('tech2@hospital.test','yousef@hospital.test'),
                    ('radiologist@hospital.test','mariam@hospital.test')
                ) AS names(old_email,new_email)
                WHERE u.email = names.old_email
                  AND NOT EXISTS (SELECT 1 FROM users other WHERE lower(other.email) = names.new_email);
                """);
            migrationBuilder.DropColumn(name: "is_disabled", table: "users");

            migrationBuilder.InsertData(
                table: "exam_types",
                columns: new[] { "exam_type_id", "config_type_id", "modality_id", "name" },
                values: new object[,]
                {
                    { 9, 2, 2, "Chest" },
                    { 10, 1, 2, "Abdomen" },
                    { 11, 1, 2, "Brain" },
                    { 12, 2, 2, "Brain" },
                    { 13, 1, 1, "Abdomen" },
                    { 14, 2, 1, "Abdomen" },
                    { 15, 1, 1, "Pelvis" },
                    { 16, 2, 1, "Pelvis" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_status",
                table: "users",
                sql: "status IN ('Active','Disabled','Archived')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_user_status",
                table: "users");

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 11);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 15);

            migrationBuilder.DeleteData(
                table: "exam_types",
                keyColumn: "exam_type_id",
                keyValue: 16);

            migrationBuilder.DropColumn(
                name: "login_version",
                table: "users");

            migrationBuilder.AddColumn<bool>(
                name: "is_disabled",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);
            migrationBuilder.Sql("UPDATE users SET is_disabled = (status <> 'Active');");
            migrationBuilder.DropColumn(name: "status", table: "users");
        }
    }
}
