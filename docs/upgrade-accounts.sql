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

