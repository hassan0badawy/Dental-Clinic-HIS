using DentalClinic.Web.Models;
using DentalClinic.Web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace DentalClinic.Web.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options) { }

        public DbSet<Doctor> Doctors => Set<Doctor>();
        public DbSet<Patient> Patients => Set<Patient>();
        public DbSet<User> Users => Set<User>();
        public DbSet<Appointment> Appointments => Set<Appointment>(); // STAND-IN P2
        public DbSet<Visit> Visits => Set<Visit>();            // P3
        public DbSet<Procedure> Procedures => Set<Procedure>(); // P3
        public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>(); // P5
        public DbSet<PatientFile> PatientFiles => Set<PatientFile>(); // P4

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            var nowSql = Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true
                ? "CURRENT_TIMESTAMP"
                : "NOW()";

            modelBuilder.Entity<User>(e =>
            {
                var roles = string.Join(",", Enum.GetNames<Role>().Select(r => $"'{r}'"));

                e.ToTable("User", t =>
                    t.HasCheckConstraint("CK_User_Role", $"\"Role\" IN ({roles})"));

                e.HasKey(u => u.UserId);
                e.Property(u => u.UserId).HasColumnName("UserID").ValueGeneratedOnAdd();

                e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
                e.Property(u => u.Email).HasMaxLength(100).IsRequired();
                e.HasIndex(u => u.Email).IsUnique();

                e.Property(u => u.Phone).HasMaxLength(20);
                e.Property(u => u.Address).HasMaxLength(255);
                e.Property(u => u.PasswordHash).HasMaxLength(255).IsRequired();

                e.Property(u => u.Role)
                .HasConversion<string>()
                .HasMaxLength(10)
                .IsRequired();

                e.Property(u => u.IsActive).HasDefaultValue(true);
                e.Property(u => u.CreatedAt).HasDefaultValueSql(nowSql);
            });


            modelBuilder.Entity<Patient>(e =>
            {
                e.ToTable("Patient");

                e.HasKey(p => p.PatientId);
                e.Property(p => p.PatientId).HasColumnName("PatientID").ValueGeneratedOnAdd();

                e.Property(p => p.FullName).HasMaxLength(100).IsRequired();
                e.Property(p => p.DateOfBirth).IsRequired();
                e.Property(p => p.Gender).HasMaxLength(10).IsRequired();
                e.Property(p => p.Phone).HasMaxLength(20).IsRequired();
                e.HasIndex(p => p.Phone).IsUnique();
                e.Property(p => p.Email).HasMaxLength(100).IsRequired();
                e.HasIndex(p => p.Email).IsUnique();
                e.Property(p => p.Address).HasMaxLength(255);
                e.Property(p => p.PhotoPath).HasMaxLength(255);
            });

            modelBuilder.Entity<Doctor>(e =>
            {
                e.ToTable("Doctor");

                e.HasKey(d => d.DoctorId);
                e.Property(d => d.DoctorId).HasColumnName("DoctorID").ValueGeneratedOnAdd();

                e.Property(d => d.UserId).HasColumnName("UserID").IsRequired();
                e.HasIndex(d => d.UserId).IsUnique();

                e.Property(d => d.Specialty).HasMaxLength(100).IsRequired();
                e.Property(d => d.Bio).HasMaxLength(1000);
                e.Property(d => d.CalendarId).HasMaxLength(255);

                e.HasOne(d => d.User)
                    .WithOne()
                    .HasForeignKey<Doctor>(d => d.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });


            // ===== P3 (Phase 2): Appointment scheduling =====
            modelBuilder.Entity<Appointment>(e =>
            {
                var statuses = string.Join(",", Enum.GetNames<AppointmentStatus>().Select(x => $"'{x}'"));
                var syncStatuses = string.Join(",", Enum.GetNames<CalendarSyncStatus>().Select(x => $"'{x}'"));
                e.ToTable("Appointment", t =>
                {
                    t.HasCheckConstraint("CK_Appointment_Status", $"\"Status\" IN ({statuses})");
                    t.HasCheckConstraint("CK_Appointment_CalendarSyncStatus", $"\"CalendarSyncStatus\" IN ({syncStatuses})");
                });
                e.HasKey(a => a.AppointmentId);
                e.Property(a => a.AppointmentId).HasColumnName("AppointmentID").ValueGeneratedOnAdd();
                e.Property(a => a.PatientId).HasColumnName("PatientID");
                e.Property(a => a.DoctorId).HasColumnName("DoctorID");
                e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(a => a.GoogleEventId).HasMaxLength(255);
                e.Property(a => a.CalendarSyncStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(a => a.CalendarSyncError).HasMaxLength(500);
                e.Property(a => a.Notes).HasMaxLength(500);
                e.Property(a => a.CreatedAt).HasDefaultValueSql(nowSql);
                e.HasOne(a => a.Patient).WithMany().HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(a => a.Doctor).WithMany().HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(a => new { a.DoctorId, a.StartTime });
                e.HasIndex(a => new { a.PatientId, a.StartTime });
            });

            // ===== P3 (Phase 2): Visit + Procedure =====
            modelBuilder.Entity<Visit>(e =>
            {
                var types = string.Join(",", Enum.GetNames<VisitType>().Select(x => $"'{x}'"));
                var statuses = string.Join(",", Enum.GetNames<VisitStatus>().Select(x => $"'{x}'"));

                e.ToTable("Visit", t =>
                {
                    t.HasCheckConstraint("CK_Visit_Type", $"\"VisitType\" IN ({types})");
                    t.HasCheckConstraint("CK_Visit_Status", $"\"Status\" IN ({statuses})");
                    t.HasCheckConstraint("CK_Visit_Source", "\"VisitSource\" IN ('Scheduled','WalkIn')");
                    t.HasCheckConstraint("CK_Visit_SourceAppointment",
                        "(\"VisitSource\" = 'Scheduled' AND \"AppointmentID\" IS NOT NULL) OR (\"VisitSource\" = 'WalkIn' AND \"AppointmentID\" IS NULL)");
                });

                e.HasKey(v => v.VisitId);
                e.Property(v => v.VisitId).HasColumnName("VisitID").ValueGeneratedOnAdd();
                e.Property(v => v.PatientId).HasColumnName("PatientID");
                e.Property(v => v.DoctorId).HasColumnName("DoctorID");
                e.Property(v => v.AppointmentId).HasColumnName("AppointmentID");

                e.Property(v => v.VisitSource).HasConversion<string>().HasMaxLength(10).IsRequired();
                e.Property(v => v.VisitType).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(v => v.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(v => v.VisitDate).IsRequired();
                e.Property(v => v.Diagnosis).HasMaxLength(500);
                e.Property(v => v.ClinicalNotes).HasMaxLength(2000);
                e.Property(v => v.FollowUpNotes).HasMaxLength(500);
                e.Property(v => v.CreatedAt).HasDefaultValueSql(nowSql);
                e.Property(v => v.PreviousVisitId).HasColumnName("PreviousVisitID");
                e.Property(v => v.Version).HasDefaultValue(1);
                e.Property(v => v.AmendmentReason).HasMaxLength(500);

                e.HasOne(v => v.Patient).WithMany().HasForeignKey(v => v.PatientId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(v => v.Doctor).WithMany().HasForeignKey(v => v.DoctorId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(v => v.Appointment).WithMany().HasForeignKey(v => v.AppointmentId).OnDelete(DeleteBehavior.NoAction);
                // One visit per appointment. Amendment versions and cancelled visits do not count.
                e.HasIndex(v => v.AppointmentId).IsUnique()
                    .HasFilter("\"AppointmentID\" IS NOT NULL AND \"PreviousVisitID\" IS NULL AND \"Status\" <> 'Cancelled'");
                e.HasOne(v => v.PreviousVisit).WithMany().HasForeignKey(v => v.PreviousVisitId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(v => v.PreviousVisitId).IsUnique();   // a visit can be amended only once (amend its latest version instead)
                e.HasIndex(v => new { v.PatientId, v.VisitDate });
            });

            modelBuilder.Entity<Procedure>(e =>
            {
                e.ToTable("Procedure");
                e.HasKey(p => p.ProcedureId);
                e.Property(p => p.ProcedureId).HasColumnName("ProcedureID").ValueGeneratedOnAdd();
                e.Property(p => p.VisitId).HasColumnName("VisitID");
                e.Property(p => p.Name).HasMaxLength(100).IsRequired();
                e.Property(p => p.Notes).HasMaxLength(500);
                e.HasOne(p => p.Visit).WithMany(v => v.Procedures).HasForeignKey(p => p.VisitId).OnDelete(DeleteBehavior.Cascade);
            });

            // ===== P4 (Phase 2): PatientFile (metadata of the scans / reports / referrals kept in storage/) =====
            modelBuilder.Entity<PatientFile>(e =>
            {
                var categories = string.Join(",", Enum.GetNames<FileCategory>().Select(x => $"'{x}'"));

                e.ToTable("PatientFile", t =>
                    t.HasCheckConstraint("CK_PatientFile_Category", $"\"Category\" IN ({categories})"));

                e.HasKey(f => f.PatientFileId);
                e.Property(f => f.PatientFileId).HasColumnName("PatientFileID").ValueGeneratedOnAdd();
                e.Property(f => f.PatientId).HasColumnName("PatientID");
                e.Property(f => f.VisitId).HasColumnName("VisitID");
                e.Property(f => f.UploadedByUserId).HasColumnName("UploadedByUserID");

                e.Property(f => f.Category).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(f => f.OriginalFileName).HasMaxLength(255).IsRequired();
                e.Property(f => f.StoredFileName).HasMaxLength(100).IsRequired();
                e.HasIndex(f => f.StoredFileName).IsUnique();
                e.Property(f => f.ContentType).HasMaxLength(100).IsRequired();
                e.Property(f => f.Description).HasMaxLength(500);
                e.Property(f => f.UploadedAt).HasDefaultValueSql(nowSql);

                // deleting a patient deletes the rows (FilesService / PatientManagementService removes the files on disk)
                e.HasOne(f => f.Patient).WithMany().HasForeignKey(f => f.PatientId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(f => f.Visit).WithMany().HasForeignKey(f => f.VisitId).OnDelete(DeleteBehavior.SetNull);
                e.HasOne(f => f.UploadedBy).WithMany().HasForeignKey(f => f.UploadedByUserId).OnDelete(DeleteBehavior.SetNull);

                e.HasIndex(f => new { f.PatientId, f.UploadedAt });
            });

            // ===== P5 (Phase 2): ContactMessage =====
            modelBuilder.Entity<ContactMessage>(e =>
            {
                e.ToTable("ContactMessage");
                e.HasKey(m => m.ContactMessageId);
                e.Property(m => m.ContactMessageId).HasColumnName("ContactMessageID").ValueGeneratedOnAdd();

                e.Property(m => m.FullName).HasMaxLength(100).IsRequired();
                e.Property(m => m.Email).HasMaxLength(100).IsRequired();
                e.Property(m => m.Phone).HasMaxLength(20);
                e.Property(m => m.Subject).HasMaxLength(150);
                e.Property(m => m.Message).HasMaxLength(2000).IsRequired();
                e.Property(m => m.IsRead).HasDefaultValue(false);
                e.Property(m => m.CreatedAt).HasDefaultValueSql(nowSql);

                e.HasIndex(m => new { m.IsRead, m.CreatedAt });
            });
        }
    }
}