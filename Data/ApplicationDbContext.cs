using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Models;

namespace SecureFileEncryption.API.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options) 
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }

        public DbSet<Role> Roles => Set<Role>();

        public DbSet<Department> Departments => Set<Department>();

        public DbSet<FileRecord> Files => Set<FileRecord>();

        public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

        public DbSet<UserSession> Sessions => Set<UserSession>();

        public DbSet<SecurityAlert> SecurityAlerts => Set<SecurityAlert>();

        public DbSet<PasswordHistory> PasswordHistories => Set<PasswordHistory>();

        public DbSet<SecureFileEncryption.API.Models.FileShare> FileShares =>
            Set<SecureFileEncryption.API.Models.FileShare>();

        public DbSet<DepartmentSharingPolicy> DepartmentSharingPolicies => Set<DepartmentSharingPolicy>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, RoleName = "Administrator" },
                new Role { Id = 2, RoleName = "Employee" },
                new Role { Id = 3, RoleName = "Auditor" });

            modelBuilder.Entity<Department>().HasData(
                new Department { Id = 1, DepartmentName = "Human Resources" },
                new Department { Id = 2, DepartmentName = "Finance" },
                new Department { Id = 3, DepartmentName = "Information Technology" },
                new Department { Id = 4, DepartmentName = "Marketing" },
                new Department { Id = 5, DepartmentName = "Operations" });

            modelBuilder.Entity<User>()
                .HasOne(u => u.Role)
                .WithMany(r => r.Users)
                .HasForeignKey(u => u.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>()
                .HasOne(u => u.Department)
                .WithMany(d => d.Users)
                .HasForeignKey(u => u.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // Performance indexes for User queries
            modelBuilder.Entity<User>()
                .HasIndex(u => u.RoleId);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.DepartmentId);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.IsActive);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.CreatedAt);

            modelBuilder.Entity<Role>()
                .HasIndex(r => r.RoleName)
                .IsUnique();

            modelBuilder.Entity<Department>()
                .HasIndex(d => d.DepartmentName)
                .IsUnique();

            // Performance indexes for FileRecord queries
            modelBuilder.Entity<FileRecord>()
                .HasIndex(f => f.OwnerId);

            modelBuilder.Entity<FileRecord>()
                .HasIndex(f => f.UploadedAt);

            modelBuilder.Entity<FileRecord>()
                .HasIndex(f => f.IsEncrypted);

            modelBuilder.Entity<FileRecord>()
                .HasIndex(f => f.IsArchived);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasOne(fs => fs.File)
                .WithMany(f => f.FileShares)
                .HasForeignKey(fs => fs.FileId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasOne(fs => fs.SharedByUser)
                .WithMany(u => u.SharedFiles)
                .HasForeignKey(fs => fs.SharedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasOne(fs => fs.SharedWithUser)
                .WithMany(u => u.ReceivedFileShares)
                .HasForeignKey(fs => fs.SharedWithUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasIndex(fs => new { fs.FileId, fs.SharedWithUserId })
                .IsUnique();

            // Performance indexes for FileShare queries
            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasIndex(fs => fs.FileId);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasIndex(fs => fs.SharedWithUserId);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasIndex(fs => fs.IsRevoked);

            modelBuilder.Entity<SecureFileEncryption.API.Models.FileShare>()
                .HasIndex(fs => fs.ExpirationDate);

            // Performance indexes for ActivityLog queries
            modelBuilder.Entity<ActivityLog>()
                .HasIndex(a => a.UserId);

            modelBuilder.Entity<ActivityLog>()
                .HasIndex(a => a.Timestamp);

            modelBuilder.Entity<UserSession>()
                .HasOne(s => s.User)
                .WithMany(u => u.Sessions)
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Performance indexes for UserSession queries (session validation middleware)
            modelBuilder.Entity<UserSession>()
                .HasIndex(s => s.Id);

            modelBuilder.Entity<UserSession>()
                .HasIndex(s => s.IsActive);

            modelBuilder.Entity<UserSession>()
                .HasIndex(s => s.LastActivity);

            modelBuilder.Entity<UserSession>()
                .HasIndex(s => s.UserId);

            modelBuilder.Entity<SecurityAlert>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<PasswordHistory>()
                .HasOne(h => h.User)
                .WithMany(u => u.PasswordHistories)
                .HasForeignKey(h => h.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // Department Sharing Policy relationships
            modelBuilder.Entity<DepartmentSharingPolicy>()
                .HasOne(dsp => dsp.SourceDepartment)
                .WithMany(d => d.AllowedTargetDepartments)
                .HasForeignKey(dsp => dsp.SourceDepartmentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DepartmentSharingPolicy>()
                .HasOne(dsp => dsp.TargetDepartment)
                .WithMany(d => d.AllowedSourceDepartments)
                .HasForeignKey(dsp => dsp.TargetDepartmentId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DepartmentSharingPolicy>()
                .HasIndex(dsp => new { dsp.SourceDepartmentId, dsp.TargetDepartmentId })
                .IsUnique();
        }
    }

}
