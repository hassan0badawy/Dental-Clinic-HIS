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

        public DbSet<Patient> Patients => Set<Patient>();
        public DbSet<User> Users => Set<User>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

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
                e.Property(u => u.CreatedAt).HasDefaultValueSql("NOW()");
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
                   e.Property(p => p.Email).HasMaxLength(100);
                   e.HasIndex(p => p.Email).IsUnique();
                   e.Property(p => p.Address).HasMaxLength(255);
                   e.Property(p => p.PhotoPath).HasMaxLength(255);



            });
        }
    }
}