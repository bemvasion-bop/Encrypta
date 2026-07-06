namespace SecureFileEncryption.API.Models;

public class SecurityAlert
{
    public int Id { get; set; }

    public string AlertType { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string Severity { get; set; } = "Medium";

    public int? UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public string IpAddress { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public bool IsResolved { get; set; }

    public User? User { get; set; }
}
