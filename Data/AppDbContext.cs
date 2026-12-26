using HospitalIS.Models;
using Microsoft.EntityFrameworkCore;

namespace HospitalIS.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Role> Roles => Set<Role>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<FileRecord> Files => Set<FileRecord>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<Technician> Technicians => Set<Technician>();
    public DbSet<Modality> Modalities => Set<Modality>();
    public DbSet<ConfigType> ConfigTypes => Set<ConfigType>();
    public DbSet<ExamType> ExamTypes => Set<ExamType>();
    public DbSet<Study> Studies => Set<Study>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<Inquiry> Inquiries => Set<Inquiry>();

    // Shared by reception, patient sign-up and profile edits.
    public Task<bool> PatientExists(string name, DateOnly birthDate, string phone, int exceptId = 0)
    {
        var lowerName = name.ToLower();
        return Patients.AnyAsync(p => p.PatientId != exceptId && p.FullName.ToLower() == lowerName
            && p.DateOfBirth == birthDate && p.Phone == phone);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Role>(e =>
        {
            e.ToTable("roles");
            e.HasKey(x => x.RoleId);
            e.Property(x => x.RoleId).HasColumnName("role_id");
            e.Property(x => x.RoleName).HasColumnName("role_name").HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.RoleName).IsUnique();
        });

        b.Entity<AppUser>(e =>
        {
            e.ToTable("users", t => t.HasCheckConstraint("ck_user_status", "status IN ('Active','Disabled','Archived')"));
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(150).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
            e.Property(x => x.RoleId).HasColumnName("role_id");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(10)
                .HasDefaultValue(AccountStatus.Active).IsConcurrencyToken();
            e.Property(x => x.LoginVersion).HasColumnName("login_version").HasDefaultValue(0).IsConcurrencyToken();
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.HasIndex(x => x.Email).IsUnique();
            e.HasOne(x => x.Role).WithMany(r => r.Users).HasForeignKey(x => x.RoleId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Patient>(e =>
        {
            e.ToTable("patients", t => t.HasCheckConstraint("ck_patient_birth_date", "date_of_birth <= CURRENT_DATE"));
            e.HasKey(x => x.PatientId);
            e.Property(x => x.PatientId).HasColumnName("patient_id").HasIdentityOptions(startValue: 1000);
            e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.DateOfBirth).HasColumnName("date_of_birth");
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30).IsRequired();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Ignore(x => x.PhotoFileName);
            e.HasOne(x => x.User).WithOne(u => u.Patient).HasForeignKey<Patient>(x => x.UserId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<FileRecord>(e =>
        {
            e.ToTable("files", t => t.HasCheckConstraint(
                "ck_files_file_type",
                "(file_type = 'Patient Image' AND report_id IS NULL) OR (file_type = 'Report PDF' AND report_id IS NOT NULL)"));
            e.HasKey(x => x.FileId);
            e.Property(x => x.FileId).HasColumnName("file_id");
            e.Property(x => x.ReportId).HasColumnName("report_id");
            e.HasOne(x => x.Report).WithMany(r => r.Files).HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.PatientId).HasColumnName("patient_id");
            e.Property(x => x.UploadedBy).HasColumnName("uploaded_by");
            e.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
            e.Property(x => x.FilePath).HasColumnName("file_path").HasMaxLength(255).IsRequired();
            e.Property(x => x.FileType).HasColumnName("file_type").HasMaxLength(20).IsRequired();
            e.Property(x => x.UploadedAt).HasColumnName("uploaded_at").HasDefaultValueSql("now()");

            // Deleting a patient deletes their files rows (the file on disk must be deleted by the code)
            e.HasOne(x => x.Patient).WithMany(p => p.Files).HasForeignKey(x => x.PatientId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Uploader).WithMany().HasForeignKey(x => x.UploadedBy)
             .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Doctor>(e =>
        {
            e.ToTable("doctors");
            e.HasIndex(d => d.CalendarId).IsUnique();
            e.HasOne(d => d.User).WithOne(u => u.Doctor).HasForeignKey<Doctor>(d => d.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Staff>(e =>
        {
            e.ToTable("staff");
            e.HasOne(s => s.User).WithOne(u => u.Staff).HasForeignKey<Staff>(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Technician>(e =>
        {
            e.ToTable("technicians");
            e.HasOne(t => t.User).WithOne(u => u.Technician).HasForeignKey<Technician>(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Modality>().ToTable("modalities").HasIndex(m => m.Name).IsUnique();
        b.Entity<ConfigType>().ToTable("config_types").HasIndex(c => c.Name).IsUnique();
        b.Entity<ExamType>(e =>
        {
            e.ToTable("exam_types");
            e.HasIndex(x => new { x.ModalityId, x.ConfigTypeId, x.Name }).IsUnique();
            e.HasOne(x => x.Modality).WithMany().HasForeignKey(x => x.ModalityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ConfigType).WithMany().HasForeignKey(x => x.ConfigTypeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Modality>().HasData(new Modality { ModalityId = 1, Name = "MRI" },
            new Modality { ModalityId = 2, Name = "CT" }, new Modality { ModalityId = 3, Name = "X-ray" },
            new Modality { ModalityId = 4, Name = "Ultrasound" });
        b.Entity<ConfigType>().HasData(new ConfigType { ConfigTypeId = 1, Name = "Without contrast" },
            new ConfigType { ConfigTypeId = 2, Name = "With contrast" },
            new ConfigType { ConfigTypeId = 3, Name = "Standard" });
        b.Entity<ExamType>().HasData(
            new ExamType { ExamTypeId = 1, ModalityId = 1, ConfigTypeId = 1, Name = "Brain" },
            new ExamType { ExamTypeId = 2, ModalityId = 1, ConfigTypeId = 2, Name = "Brain" },
            new ExamType { ExamTypeId = 3, ModalityId = 2, ConfigTypeId = 1, Name = "Chest" },
            new ExamType { ExamTypeId = 4, ModalityId = 2, ConfigTypeId = 2, Name = "Abdomen" },
            new ExamType { ExamTypeId = 5, ModalityId = 3, ConfigTypeId = 3, Name = "Chest" },
            new ExamType { ExamTypeId = 6, ModalityId = 3, ConfigTypeId = 3, Name = "Hand" },
            new ExamType { ExamTypeId = 7, ModalityId = 4, ConfigTypeId = 3, Name = "Abdomen" },
            new ExamType { ExamTypeId = 8, ModalityId = 4, ConfigTypeId = 3, Name = "Pelvis" },
            new ExamType { ExamTypeId = 9, ModalityId = 2, ConfigTypeId = 2, Name = "Chest" },
            new ExamType { ExamTypeId = 10, ModalityId = 2, ConfigTypeId = 1, Name = "Abdomen" },
            new ExamType { ExamTypeId = 11, ModalityId = 2, ConfigTypeId = 1, Name = "Brain" },
            new ExamType { ExamTypeId = 12, ModalityId = 2, ConfigTypeId = 2, Name = "Brain" },
            new ExamType { ExamTypeId = 13, ModalityId = 1, ConfigTypeId = 1, Name = "Abdomen" },
            new ExamType { ExamTypeId = 14, ModalityId = 1, ConfigTypeId = 2, Name = "Abdomen" },
            new ExamType { ExamTypeId = 15, ModalityId = 1, ConfigTypeId = 1, Name = "Pelvis" },
            new ExamType { ExamTypeId = 16, ModalityId = 1, ConfigTypeId = 2, Name = "Pelvis" });
        b.Entity<Appointment>(e =>
        {
            e.ToTable("appointments", t =>
            {
                t.HasCheckConstraint("ck_visit_status", "status IN ('Booked','Performed','Reported','Cancelled')");
                t.HasCheckConstraint("ck_priority", "priority IN ('Routine','Urgent','Emergency')");
            });
            e.Property(a => a.Priority).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(a => a.Doctor).WithMany().HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Patient).WithMany().HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Creator).WithMany().HasForeignKey(a => a.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Technician).WithMany().HasForeignKey(a => a.TechnicianId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.ExamType).WithMany().HasForeignKey(a => a.ExamTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(a => a.GoogleEventId).IsUnique();
            e.HasIndex(a => new { a.TechnicianId, a.StartsAt }).IsUnique().HasFilter("status <> 'Cancelled'");
            // Cancelled visits release the start time for all three participants.
            e.HasIndex(a => new { a.DoctorId, a.StartsAt }).IsUnique().HasFilter("status <> 'Cancelled'");
            e.HasIndex(a => new { a.PatientId, a.StartsAt }).IsUnique().HasFilter("status <> 'Cancelled'");
        });
        b.Entity<Study>(e =>
        {
            e.ToTable("studies");
            e.HasOne(s => s.Performer).WithMany().HasForeignKey(s => s.PerformedBy).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(s => s.AppointmentId).IsUnique();
            e.HasOne(s => s.Appointment).WithOne(a => a.Study)
                .HasForeignKey<Study>(s => new { s.AppointmentId, s.DoctorId })
                .HasPrincipalKey<Appointment>(a => new { a.AppointmentId, a.DoctorId }).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Report>(e =>
        {
            e.ToTable("reports", t =>
            {
                t.HasCheckConstraint("ck_report_final",
                    "(status='Draft' AND reported_at IS NULL) OR (status='Final' AND length(trim(findings))>0 AND length(trim(impression))>0)");
                t.HasCheckConstraint("ck_reports_final_has_date", "status <> 'Final' OR reported_at IS NOT NULL");
                t.HasCheckConstraint("ck_reports_attachment_type", "attachment_type IN ('PDF', 'Word')");
                t.HasCheckConstraint("ck_reports_attachment_pair", "(attachment_path IS NULL) = (attachment_type IS NULL)");
            });
            e.Property(r => r.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(r => r.StudyId).IsUnique();
            e.HasOne(r => r.Doctor).WithMany().HasForeignKey(r => r.DoctorId).OnDelete(DeleteBehavior.Restrict);
            // The two composite keys keep the assigned doctor consistent from booking to report.
            e.HasOne(r => r.Study).WithOne(s => s.Report)
                .HasForeignKey<Report>(r => new { r.StudyId, r.DoctorId })
                .HasPrincipalKey<Study>(s => new { s.StudyId, s.DoctorId }).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<Inquiry>().ToTable("inquiries");
        foreach (var type in new[] { typeof(Doctor), typeof(Technician), typeof(Staff), typeof(Modality),
            typeof(ConfigType), typeof(ExamType), typeof(Appointment), typeof(Study), typeof(Report), typeof(Inquiry) })
            foreach (var property in b.Entity(type).Metadata.GetProperties())
                property.SetColumnName(System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }
}
