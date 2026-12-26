using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HospitalIS.Migrations
{
    /// <inheritdoc />
    public partial class FinalRadiologyWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The superseded preview did not record who booked/performed an exam or its
            // configuration. Preserve those rows verbatim, without inventing clinical ownership.
            // Phase 1 has no preview visits, so no archive schema is created on a normal upgrade.
            migrationBuilder.Sql("""
                DO $archive$
                BEGIN
                    IF EXISTS (SELECT 1 FROM appointments) OR EXISTS (SELECT 1 FROM files WHERE file_type <> 'Patient Image')
                       OR EXISTS (SELECT 1 FROM doctors) THEN
                        CREATE SCHEMA IF NOT EXISTS phase2_archive;
                        CREATE TABLE phase2_archive.previous_doctors AS TABLE doctors;
                        CREATE TABLE phase2_archive.previous_appointments AS TABLE appointments;
                        CREATE TABLE phase2_archive.previous_reports AS TABLE reports;
                        CREATE TABLE phase2_archive.previous_files AS
                            SELECT * FROM files WHERE file_type <> 'Patient Image';
                        DELETE FROM files WHERE file_type <> 'Patient Image';
                        DELETE FROM reports;
                        DELETE FROM appointments;
                    END IF;
                END $archive$;
                UPDATE patients SET phone = 'Unrecorded' WHERE phone IS NULL;
                INSERT INTO roles (role_name) VALUES ('Technician') ON CONFLICT (role_name) DO NOTHING;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_files_appointments_appointment_id",
                table: "files");

            migrationBuilder.DropForeignKey(
                name: "FK_reports_appointments_appointment_id",
                table: "reports");

            migrationBuilder.DropIndex(
                name: "IX_files_appointment_id",
                table: "files");

            migrationBuilder.DropCheckConstraint(
                name: "ck_files_file_type",
                table: "files");

            migrationBuilder.DropIndex(
                name: "IX_appointments_calendar_uid",
                table: "appointments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_visit_status",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "patients");

            migrationBuilder.DropColumn(
                name: "appointment_id",
                table: "files");

            migrationBuilder.DropColumn(
                name: "bio",
                table: "doctors");

            migrationBuilder.DropColumn(
                name: "room",
                table: "doctors");

            migrationBuilder.DropColumn(
                name: "specialty",
                table: "doctors");

            migrationBuilder.DropColumn(
                name: "calendar_uid",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "completed_at",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "follow_up",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "modality",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "scan_note",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "scanned_at",
                table: "appointments");

            migrationBuilder.RenameColumn(
                name: "created_at",
                table: "inquiries",
                newName: "submitted_at");

            migrationBuilder.AlterColumn<DateTime>(
                name: "reported_at",
                table: "reports",
                type: "timestamp with time zone",
                nullable: true,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<int>(
                name: "doctor_id",
                table: "reports",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "impression",
                table: "reports",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "reports",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "phone",
                table: "patients",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "full_name",
                table: "doctors",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(120)",
                oldMaxLength: 120);

            migrationBuilder.AddColumn<string>(
                name: "calendar_id",
                table: "doctors",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "doctors",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "calendar_published",
                table: "appointments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE doctors d SET phone = CASE u.email
                    WHEN 'radiologist@hospital.test' THEN '+201000000001'
                    WHEN 'omar@hospital.test' THEN '+201000000002'
                    ELSE 'Unrecorded' END
                FROM users u WHERE u.user_id = d.user_id;
                ALTER TABLE doctors ALTER COLUMN phone DROP DEFAULT;
                ALTER TABLE patients ALTER COLUMN phone DROP DEFAULT;
                """);

            migrationBuilder.AddColumn<int>(
                name: "created_by",
                table: "appointments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "exam_type_id",
                table: "appointments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "google_event_id",
                table: "appointments",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "priority",
                table: "appointments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "technician_id",
                table: "appointments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_appointments_appointment_id_doctor_id",
                table: "appointments",
                columns: new[] { "appointment_id", "doctor_id" });

            migrationBuilder.Sql("""
                ALTER TABLE appointments
                    ALTER COLUMN created_by DROP DEFAULT, ALTER COLUMN technician_id DROP DEFAULT,
                    ALTER COLUMN exam_type_id DROP DEFAULT, ALTER COLUMN priority DROP DEFAULT,
                    ALTER COLUMN google_event_id DROP DEFAULT;
                ALTER TABLE reports
                    ALTER COLUMN doctor_id DROP DEFAULT, ALTER COLUMN impression DROP DEFAULT,
                    ALTER COLUMN status DROP DEFAULT;
                """);

            migrationBuilder.CreateTable(
                name: "config_types",
                columns: table => new
                {
                    config_type_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_config_types", x => x.config_type_id);
                });

            migrationBuilder.CreateTable(
                name: "modalities",
                columns: table => new
                {
                    modality_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_modalities", x => x.modality_id);
                });

            migrationBuilder.CreateTable(
                name: "staff",
                columns: table => new
                {
                    staff_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    full_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff", x => x.staff_id);
                    table.ForeignKey(
                        name: "FK_staff_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "technicians",
                columns: table => new
                {
                    technician_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    user_id = table.Column<int>(type: "integer", nullable: false),
                    full_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_technicians", x => x.technician_id);
                    table.ForeignKey(
                        name: "FK_technicians_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_types",
                columns: table => new
                {
                    exam_type_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    modality_id = table.Column<int>(type: "integer", nullable: false),
                    config_type_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exam_types", x => x.exam_type_id);
                    table.ForeignKey(
                        name: "FK_exam_types_config_types_config_type_id",
                        column: x => x.config_type_id,
                        principalTable: "config_types",
                        principalColumn: "config_type_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_exam_types_modalities_modality_id",
                        column: x => x.modality_id,
                        principalTable: "modalities",
                        principalColumn: "modality_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "studies",
                columns: table => new
                {
                    study_id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    appointment_id = table.Column<int>(type: "integer", nullable: false),
                    performed_by = table.Column<int>(type: "integer", nullable: false),
                    performed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_studies", x => x.study_id);
                    table.UniqueConstraint("AK_studies_appointment_id", x => x.appointment_id);
                    table.ForeignKey(
                        name: "FK_studies_appointments_appointment_id",
                        column: x => x.appointment_id,
                        principalTable: "appointments",
                        principalColumn: "appointment_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_studies_technicians_performed_by",
                        column: x => x.performed_by,
                        principalTable: "technicians",
                        principalColumn: "technician_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "config_types",
                columns: new[] { "config_type_id", "name" },
                values: new object[,]
                {
                    { 1, "Without contrast" },
                    { 2, "With contrast" },
                    { 3, "Standard" }
                });

            migrationBuilder.InsertData(
                table: "modalities",
                columns: new[] { "modality_id", "name" },
                values: new object[,]
                {
                    { 1, "MRI" },
                    { 2, "CT" },
                    { 3, "X-ray" },
                    { 4, "Ultrasound" }
                });

            migrationBuilder.InsertData(
                table: "exam_types",
                columns: new[] { "exam_type_id", "config_type_id", "modality_id", "name" },
                values: new object[,]
                {
                    { 1, 1, 1, "Brain" },
                    { 2, 2, 1, "Brain" },
                    { 3, 1, 2, "Chest" },
                    { 4, 2, 2, "Abdomen" },
                    { 5, 3, 3, "Chest" },
                    { 6, 3, 3, "Hand" },
                    { 7, 3, 4, "Abdomen" },
                    { 8, 3, 4, "Pelvis" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_reports_appointment_id_doctor_id",
                table: "reports",
                columns: new[] { "appointment_id", "doctor_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reports_doctor_id",
                table: "reports",
                column: "doctor_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_report_final",
                table: "reports",
                sql: "(status='Draft' AND reported_at IS NULL) OR (status='Final' AND reported_at IS NOT NULL AND length(trim(findings))>0 AND length(trim(impression))>0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_patient_birth_date",
                table: "patients",
                sql: "date_of_birth <= CURRENT_DATE");

            migrationBuilder.AddCheckConstraint(
                name: "ck_files_file_type",
                table: "files",
                sql: "(file_type = 'Patient Image' AND report_id IS NULL) OR (file_type = 'Report PDF' AND report_id IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_doctors_calendar_id",
                table: "doctors",
                column: "calendar_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appointments_created_by",
                table: "appointments",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_appointments_exam_type_id",
                table: "appointments",
                column: "exam_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_appointments_google_event_id",
                table: "appointments",
                column: "google_event_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_appointments_technician_id_starts_at",
                table: "appointments",
                columns: new[] { "technician_id", "starts_at" },
                unique: true,
                filter: "status <> 'Cancelled'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_priority",
                table: "appointments",
                sql: "priority IN ('Routine','Urgent','Emergency')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_visit_status",
                table: "appointments",
                sql: "status IN ('Booked','Performed','Reported','Cancelled')");

            migrationBuilder.CreateIndex(
                name: "IX_config_types_name",
                table: "config_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exam_types_config_type_id",
                table: "exam_types",
                column: "config_type_id");

            migrationBuilder.CreateIndex(
                name: "IX_exam_types_modality_id_config_type_id_name",
                table: "exam_types",
                columns: new[] { "modality_id", "config_type_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_modalities_name",
                table: "modalities",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_staff_user_id",
                table: "staff",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_studies_performed_by",
                table: "studies",
                column: "performed_by");

            migrationBuilder.CreateIndex(
                name: "IX_technicians_user_id",
                table: "technicians",
                column: "user_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_appointments_exam_types_exam_type_id",
                table: "appointments",
                column: "exam_type_id",
                principalTable: "exam_types",
                principalColumn: "exam_type_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_appointments_technicians_technician_id",
                table: "appointments",
                column: "technician_id",
                principalTable: "technicians",
                principalColumn: "technician_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_appointments_users_created_by",
                table: "appointments",
                column: "created_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reports_appointments_appointment_id_doctor_id",
                table: "reports",
                columns: new[] { "appointment_id", "doctor_id" },
                principalTable: "appointments",
                principalColumns: new[] { "appointment_id", "doctor_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reports_doctors_doctor_id",
                table: "reports",
                column: "doctor_id",
                principalTable: "doctors",
                principalColumn: "doctor_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reports_studies_appointment_id",
                table: "reports",
                column: "appointment_id",
                principalTable: "studies",
                principalColumn: "appointment_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_appointments_exam_types_exam_type_id",
                table: "appointments");

            migrationBuilder.DropForeignKey(
                name: "FK_appointments_technicians_technician_id",
                table: "appointments");

            migrationBuilder.DropForeignKey(
                name: "FK_appointments_users_created_by",
                table: "appointments");

            migrationBuilder.DropForeignKey(
                name: "FK_reports_appointments_appointment_id_doctor_id",
                table: "reports");

            migrationBuilder.DropForeignKey(
                name: "FK_reports_doctors_doctor_id",
                table: "reports");

            migrationBuilder.DropForeignKey(
                name: "FK_reports_studies_appointment_id",
                table: "reports");

            migrationBuilder.DropTable(
                name: "exam_types");

            migrationBuilder.DropTable(
                name: "staff");

            migrationBuilder.DropTable(
                name: "studies");

            migrationBuilder.DropTable(
                name: "config_types");

            migrationBuilder.DropTable(
                name: "modalities");

            migrationBuilder.DropTable(
                name: "technicians");

            migrationBuilder.DropIndex(
                name: "IX_reports_appointment_id_doctor_id",
                table: "reports");

            migrationBuilder.DropIndex(
                name: "IX_reports_doctor_id",
                table: "reports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_report_final",
                table: "reports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_patient_birth_date",
                table: "patients");

            migrationBuilder.DropCheckConstraint(
                name: "ck_files_file_type",
                table: "files");

            migrationBuilder.DropIndex(
                name: "IX_doctors_calendar_id",
                table: "doctors");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_appointments_appointment_id_doctor_id",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "IX_appointments_created_by",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "IX_appointments_exam_type_id",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "IX_appointments_google_event_id",
                table: "appointments");

            migrationBuilder.DropIndex(
                name: "IX_appointments_technician_id_starts_at",
                table: "appointments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_priority",
                table: "appointments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_visit_status",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "doctor_id",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "impression",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "status",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "calendar_id",
                table: "doctors");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "doctors");

            migrationBuilder.DropColumn(
                name: "calendar_published",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "exam_type_id",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "google_event_id",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "priority",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "technician_id",
                table: "appointments");

            migrationBuilder.RenameColumn(
                name: "submitted_at",
                table: "inquiries",
                newName: "created_at");

            migrationBuilder.AlterColumn<DateTime>(
                name: "reported_at",
                table: "reports",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "phone",
                table: "patients",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "patients",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<int>(
                name: "appointment_id",
                table: "files",
                type: "integer",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "full_name",
                table: "doctors",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150);

            migrationBuilder.AddColumn<string>(
                name: "bio",
                table: "doctors",
                type: "character varying(600)",
                maxLength: 600,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "room",
                table: "doctors",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "specialty",
                table: "doctors",
                type: "character varying(120)",
                maxLength: 120,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "calendar_uid",
                table: "appointments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "completed_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "follow_up",
                table: "appointments",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "modality",
                table: "appointments",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "scan_note",
                table: "appointments",
                type: "character varying(1500)",
                maxLength: 1500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "scanned_at",
                table: "appointments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_files_appointment_id",
                table: "files",
                column: "appointment_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_files_file_type",
                table: "files",
                sql: "file_type IN ('Report PDF', 'Report Text', 'Word', 'Patient Image', 'Referral', 'Scan')");

            migrationBuilder.CreateIndex(
                name: "IX_appointments_calendar_uid",
                table: "appointments",
                column: "calendar_uid",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_visit_status",
                table: "appointments",
                sql: "status IN ('Scheduled','Scanned','Reported','Completed','Cancelled')");

            migrationBuilder.AddForeignKey(
                name: "FK_files_appointments_appointment_id",
                table: "files",
                column: "appointment_id",
                principalTable: "appointments",
                principalColumn: "appointment_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reports_appointments_appointment_id",
                table: "reports",
                column: "appointment_id",
                principalTable: "appointments",
                principalColumn: "appointment_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
