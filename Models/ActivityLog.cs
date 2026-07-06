namespace SecureFileEncryption.API.Models;

public class ActivityLog
{
    public int Id { get; set; }

    public string Action { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public int? UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    
}
