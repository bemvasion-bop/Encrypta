namespace SecureFileEncryption.API.Models;

public class UserSession
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public DateTime LoginTime { get; set; } = DateTime.UtcNow;

    public DateTime? LogoutTime { get; set; }

    public string IpAddress { get; set; } = string.Empty;

    public string Browser { get; set; } = string.Empty;

    public string Device { get; set; } = string.Empty;

    public DateTime LastActivity { get; set; } = DateTime.UtcNow;

    public bool IsActive { get; set; } = true;

    public User User { get; set; } = null!;
}
