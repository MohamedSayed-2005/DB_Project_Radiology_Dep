using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HospitalIS.Migrations
{
    /// <inheritdoc />
    public partial class StudyReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_reports_appointments_appointment_id_doctor_id",
                table: "reports");

            migrationBuilder.DropForeignKey(
                name: "FK_reports_studies_appointment_id",
                table: "reports");

            migrationBuilder.DropForeignKey(
                name: "FK_studies_appointments_appointment_id",
                table: "studies");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_studies_appointment_id",
                table: "studies");

            migrationBuilder.DropCheckConstraint(
                name: "ck_report_final",
                table: "reports");

            // Appointment and study identity sequences are independent. Resolve each key
            // before dropping the old one, even if their numeric ranges overlap.
            migrationBuilder.Sql("""
                ALTER TABLE studies ADD COLUMN doctor_id integer;
                UPDATE studies s SET doctor_id = a.doctor_id
                  FROM appointments a WHERE s.appointment_id = a.appointment_id;
                ALTER TABLE studies ALTER COLUMN doctor_id SET NOT NULL;

                ALTER TABLE reports ADD COLUMN study_id integer;
                UPDATE reports r SET study_id = s.study_id
                  FROM studies s WHERE r.appointment_id = s.appointment_id;
                ALTER TABLE reports ALTER COLUMN study_id SET NOT NULL;
                ALTER TABLE reports DROP COLUMN appointment_id;
                CREATE UNIQUE INDEX "IX_reports_study_id" ON reports (study_id);
                CREATE UNIQUE INDEX "IX_reports_study_id_doctor_id" ON reports (study_id, doctor_id);
                """);

            migrationBuilder.AddColumn<string>(
                name: "attachment_name",
                table: "reports",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attachment_path",
                table: "reports",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "attachment_type",
                table: "reports",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            // Keep the upload history. The most recent PDF is the current attachment.
            migrationBuilder.Sql("""
                WITH latest AS (
                    SELECT DISTINCT ON (report_id) report_id, file_name, file_path
                    FROM files WHERE file_type = 'Report PDF'
                    ORDER BY report_id, uploaded_at DESC, file_id DESC
                )
                UPDATE reports r SET attachment_name = f.file_name,
                    attachment_path = f.file_path, attachment_type = 'PDF'
                  FROM latest f WHERE f.report_id = r.report_id;
                """);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_studies_study_id_doctor_id",
                table: "studies",
                columns: new[] { "study_id", "doctor_id" });

            migrationBuilder.CreateIndex(
                name: "IX_studies_appointment_id",
                table: "studies",
                column: "appointment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_studies_appointment_id_doctor_id",
                table: "studies",
                columns: new[] { "appointment_id", "doctor_id" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_report_final",
                table: "reports",
                sql: "(status='Draft' AND reported_at IS NULL) OR (status='Final' AND length(trim(findings))>0 AND length(trim(impression))>0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reports_attachment_pair",
                table: "reports",
                sql: "(attachment_path IS NULL) = (attachment_type IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reports_attachment_type",
                table: "reports",
                sql: "attachment_type IN ('PDF', 'Word')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reports_final_has_date",
                table: "reports",
                sql: "status <> 'Final' OR reported_at IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_reports_studies_study_id_doctor_id",
                table: "reports",
                columns: new[] { "study_id", "doctor_id" },
                principalTable: "studies",
                principalColumns: new[] { "study_id", "doctor_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_studies_appointments_appointment_id_doctor_id",
                table: "studies",
                columns: new[] { "appointment_id", "doctor_id" },
                principalTable: "appointments",
                principalColumns: new[] { "appointment_id", "doctor_id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_reports_studies_study_id_doctor_id",
                table: "reports");

            migrationBuilder.DropForeignKey(
                name: "FK_studies_appointments_appointment_id_doctor_id",
                table: "studies");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_studies_study_id_doctor_id",
                table: "studies");

            migrationBuilder.DropIndex(
                name: "IX_studies_appointment_id",
                table: "studies");

            migrationBuilder.DropIndex(
                name: "IX_studies_appointment_id_doctor_id",
                table: "studies");

            migrationBuilder.DropCheckConstraint(
                name: "ck_report_final",
                table: "reports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reports_attachment_pair",
                table: "reports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reports_attachment_type",
                table: "reports");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reports_final_has_date",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "doctor_id",
                table: "studies");

            migrationBuilder.DropColumn(
                name: "attachment_name",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "attachment_path",
                table: "reports");

            migrationBuilder.DropColumn(
                name: "attachment_type",
                table: "reports");

            migrationBuilder.Sql("""
                ALTER TABLE reports ADD COLUMN appointment_id integer;
                UPDATE reports r SET appointment_id = s.appointment_id
                  FROM studies s WHERE r.study_id = s.study_id;
                ALTER TABLE reports ALTER COLUMN appointment_id SET NOT NULL;
                ALTER TABLE reports DROP COLUMN study_id;
                CREATE UNIQUE INDEX "IX_reports_appointment_id" ON reports (appointment_id);
                CREATE UNIQUE INDEX "IX_reports_appointment_id_doctor_id" ON reports (appointment_id, doctor_id);
                """);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_studies_appointment_id",
                table: "studies",
                column: "appointment_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_report_final",
                table: "reports",
                sql: "(status='Draft' AND reported_at IS NULL) OR (status='Final' AND reported_at IS NOT NULL AND length(trim(findings))>0 AND length(trim(impression))>0)");

            migrationBuilder.AddForeignKey(
                name: "FK_reports_appointments_appointment_id_doctor_id",
                table: "reports",
                columns: new[] { "appointment_id", "doctor_id" },
                principalTable: "appointments",
                principalColumns: new[] { "appointment_id", "doctor_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_reports_studies_appointment_id",
                table: "reports",
                column: "appointment_id",
                principalTable: "studies",
                principalColumn: "appointment_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_studies_appointments_appointment_id",
                table: "studies",
                column: "appointment_id",
                principalTable: "appointments",
                principalColumn: "appointment_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
