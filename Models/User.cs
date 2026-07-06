using System.ComponentModel.DataAnnotations;

namespace SecureFileEncryption.API.Models
{
    public class User
    {
        
        public int Id { get; set; }

        [Required]
        public string FullName { get; set; } = string.Empty;

        [Required]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string PasswordHash { get; set; } = string.Empty;

        public int RoleId { get; set; }

        public int DepartmentId { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int FailedLoginAttempts { get; set; }

        public DateTime? LockoutEnd { get; set; }

        public string? OtpCode { get; set; }

        public DateTime? OtpExpiresAt { get; set; }

        public DateTime? OtpGeneratedAt { get; set; }

        public DateTime PasswordChangedAt { get; set; } = DateTime.UtcNow;

        public bool MustChangePassword { get; set; }

        public Role Role { get; set; } = null!;

        public Department Department { get; set; } = null!;

        public ICollection<FileShare> SharedFiles { get; set; } = new List<FileShare>();

        public ICollection<FileShare> ReceivedFileShares { get; set; } = new List<FileShare>();

        public ICollection<UserSession> Sessions { get; set; } = new List<UserSession>();

        public ICollection<PasswordHistory> PasswordHistories { get; set; } = new List<PasswordHistory>();
    }
}
