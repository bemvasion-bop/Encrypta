namespace SecureFileEncryption.API.Models;

public class FileShare
{
    public int Id { get; set; }

    public int FileId { get; set; }

    public int SharedByUserId { get; set; }

    public int SharedWithUserId { get; set; }

    public FileSharePermission Permission { get; set; }

    public DateTime SharedDate { get; set; } = DateTime.UtcNow;

    public DateTime? ExpirationDate { get; set; }

    public bool IsRevoked { get; set; } = false;

    public int DownloadCount { get; set; }

    public int? MaxDownloads { get; set; }

    public bool Watermark { get; set; }

    public FileRecord File { get; set; } = null!;

    public User SharedByUser { get; set; } = null!;

    public User SharedWithUser { get; set; } = null!;
}

public enum FileSharePermission
{
    Viewer = 1,
    Downloader = 2,
    Editor = 3
}
