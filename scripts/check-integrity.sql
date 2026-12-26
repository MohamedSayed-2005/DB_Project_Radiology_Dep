-- Run on a test database after smoke.py. No changes are committed.
BEGIN;
DO $checks$
DECLARE
    visit appointments%ROWTYPE;
    other_doctor integer;
    current_study studies%ROWTYPE;
BEGIN
    SELECT * INTO STRICT visit FROM appointments WHERE status='Reported' ORDER BY appointment_id DESC LIMIT 1;
    SELECT * INTO STRICT current_study FROM studies WHERE appointment_id=visit.appointment_id;
    SELECT doctor_id INTO STRICT other_doctor FROM doctors WHERE doctor_id<>visit.doctor_id LIMIT 1;
    IF current_study.performed_by<>visit.technician_id THEN RAISE EXCEPTION 'Wrong technician on study'; END IF;
    IF EXISTS (SELECT FROM information_schema.columns WHERE table_schema='public' AND column_name='created_at'
                AND table_name<>'users') THEN RAISE EXCEPTION 'Duplicate created_at'; END IF;
    IF EXISTS (SELECT FROM information_schema.columns WHERE table_schema='public' AND column_name='photo_path')
       THEN RAISE EXCEPTION 'Unexpected profile photo path'; END IF;
    IF (SELECT count(*) FROM pg_tables WHERE schemaname='public' AND tablename NOT IN ('__EFMigrationsHistory','inquiries'))<>13
       THEN RAISE EXCEPTION 'Wrong table count'; END IF;
    IF EXISTS (SELECT FROM information_schema.columns WHERE table_name='reports' AND column_name='appointment_id')
        OR NOT EXISTS (SELECT FROM reports WHERE study_id=current_study.study_id)
        THEN RAISE EXCEPTION 'Invalid report study link'; END IF;
    IF NOT EXISTS (SELECT FROM reports r JOIN files f ON r.report_id=f.report_id
        WHERE r.attachment_name=f.file_name AND r.attachment_path=f.file_path AND r.attachment_type='PDF')
        THEN RAISE EXCEPTION 'Missing report PDF metadata'; END IF;
    BEGIN
        UPDATE reports SET attachment_path=NULL,attachment_type='PDF' WHERE study_id=current_study.study_id;
        RAISE EXCEPTION 'Unpaired attachment accepted';
    EXCEPTION WHEN check_violation THEN NULL; END;
    BEGIN
        UPDATE reports SET attachment_path='test',attachment_type='Other' WHERE study_id=current_study.study_id;
        RAISE EXCEPTION 'Invalid attachment type accepted';
    EXCEPTION WHEN check_violation THEN NULL; END;
    BEGIN
        UPDATE reports SET reported_at=NULL WHERE study_id=current_study.study_id;
        RAISE EXCEPTION 'Undated final report accepted';
    EXCEPTION WHEN check_violation THEN NULL; END;
    BEGIN
        UPDATE reports SET doctor_id=other_doctor WHERE study_id=current_study.study_id;
        RAISE EXCEPTION 'Mismatched doctor accepted';
    EXCEPTION WHEN foreign_key_violation THEN NULL; END;
    BEGIN
        UPDATE reports SET impression='' WHERE study_id=current_study.study_id;
        RAISE EXCEPTION 'Blank final impression accepted';
    EXCEPTION WHEN check_violation THEN NULL; END;
    BEGIN
        INSERT INTO studies(study_id,appointment_id,doctor_id,performed_by,performed_at)
            VALUES(-1,visit.appointment_id,visit.doctor_id,visit.technician_id,now());
        RAISE EXCEPTION 'Duplicate study accepted';
    EXCEPTION WHEN unique_violation THEN NULL; END;
    BEGIN
        UPDATE studies SET performed_by=-100 WHERE study_id=current_study.study_id;
        RAISE EXCEPTION 'Unknown technician accepted';
    EXCEPTION WHEN foreign_key_violation THEN NULL; END;
    BEGIN
        INSERT INTO files(file_id,patient_id,uploaded_by,file_name,file_path,file_type)
            VALUES(-1,visit.patient_id,visit.created_by,'bad','bad','Referral');
        RAISE EXCEPTION 'Unsupported attachment accepted';
    EXCEPTION WHEN check_violation THEN NULL; END;
    BEGIN
        UPDATE patients SET date_of_birth=CURRENT_DATE+1 WHERE patient_id=visit.patient_id;
        RAISE EXCEPTION 'Future date of birth accepted';
    EXCEPTION WHEN check_violation THEN NULL; END;
    RAISE NOTICE 'PASS table structure, dates, report assignment, technician, study uniqueness and attachment restrictions';
END $checks$;
ROLLBACK;
