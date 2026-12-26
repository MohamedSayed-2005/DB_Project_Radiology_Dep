START TRANSACTION;
ALTER TABLE reports DROP CONSTRAINT "FK_reports_appointments_appointment_id_doctor_id";

ALTER TABLE reports DROP CONSTRAINT "FK_reports_studies_appointment_id";

ALTER TABLE studies DROP CONSTRAINT "FK_studies_appointments_appointment_id";

ALTER TABLE studies DROP CONSTRAINT "AK_studies_appointment_id";

ALTER TABLE reports DROP CONSTRAINT ck_report_final;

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

ALTER TABLE reports ADD attachment_name character varying(255);

ALTER TABLE reports ADD attachment_path character varying(255);

ALTER TABLE reports ADD attachment_type character varying(10);

WITH latest AS (
    SELECT DISTINCT ON (report_id) report_id, file_name, file_path
    FROM files WHERE file_type = 'Report PDF'
    ORDER BY report_id, uploaded_at DESC, file_id DESC
)
UPDATE reports r SET attachment_name = f.file_name,
    attachment_path = f.file_path, attachment_type = 'PDF'
  FROM latest f WHERE f.report_id = r.report_id;

ALTER TABLE studies ADD CONSTRAINT "AK_studies_study_id_doctor_id" UNIQUE (study_id, doctor_id);

CREATE UNIQUE INDEX "IX_studies_appointment_id" ON studies (appointment_id);

CREATE UNIQUE INDEX "IX_studies_appointment_id_doctor_id" ON studies (appointment_id, doctor_id);

ALTER TABLE reports ADD CONSTRAINT ck_report_final CHECK ((status='Draft' AND reported_at IS NULL) OR (status='Final' AND length(trim(findings))>0 AND length(trim(impression))>0));

ALTER TABLE reports ADD CONSTRAINT ck_reports_attachment_pair CHECK ((attachment_path IS NULL) = (attachment_type IS NULL));

ALTER TABLE reports ADD CONSTRAINT ck_reports_attachment_type CHECK (attachment_type IN ('PDF', 'Word'));

ALTER TABLE reports ADD CONSTRAINT ck_reports_final_has_date CHECK (status <> 'Final' OR reported_at IS NOT NULL);

ALTER TABLE reports ADD CONSTRAINT "FK_reports_studies_study_id_doctor_id" FOREIGN KEY (study_id, doctor_id) REFERENCES studies (study_id, doctor_id) ON DELETE RESTRICT;

ALTER TABLE studies ADD CONSTRAINT "FK_studies_appointments_appointment_id_doctor_id" FOREIGN KEY (appointment_id, doctor_id) REFERENCES appointments (appointment_id, doctor_id) ON DELETE RESTRICT;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261218183933_StudyReports', '10.0.0');

COMMIT;

START TRANSACTION;
ALTER TABLE users ADD is_disabled boolean NOT NULL DEFAULT FALSE;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261218233308_AccountAccess', '10.0.0');

COMMIT;

START TRANSACTION;
ALTER TABLE users ADD login_version integer NOT NULL DEFAULT 0;

ALTER TABLE users ADD status character varying(10) NOT NULL DEFAULT 'Active';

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

ALTER TABLE users DROP COLUMN is_disabled;

INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (9, 2, 2, 'Chest');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (10, 1, 2, 'Abdomen');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (11, 1, 2, 'Brain');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (12, 2, 2, 'Brain');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (13, 1, 1, 'Abdomen');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (14, 2, 1, 'Abdomen');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (15, 1, 1, 'Pelvis');
INSERT INTO exam_types (exam_type_id, config_type_id, modality_id, name)
VALUES (16, 2, 1, 'Pelvis');

ALTER TABLE users ADD CONSTRAINT ck_user_status CHECK (status IN ('Active','Disabled','Archived'));

SELECT setval(
    pg_get_serial_sequence('exam_types', 'exam_type_id'),
    GREATEST(
        (SELECT MAX(exam_type_id) FROM exam_types) + 1,
        nextval(pg_get_serial_sequence('exam_types', 'exam_type_id'))),
    false);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261219013703_ArchiveAndExamCatalog', '10.0.0');

COMMIT;

START TRANSACTION;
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

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261219020518_RoleInDemoEmail', '10.0.0');

COMMIT;

