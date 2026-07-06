namespace SecureFileEncryption.API.Models;

public class FileRecord
{
    public int Id {get; set;}


    public string OriginalFileName {get; set;} = string.Empty;

    public string StoredFileName {get; set;} = string.Empty;

    public string FilePath {get; set;} = string.Empty;

    public long FileSize {get; set;}

    public DateTime UploadedAt {get; set;} = DateTime.UtcNow;

    public bool IsEncrypted {get; set;} = false;

    public int OwnerId { get; set; }

    public bool IsArchived { get; set; } = false;

    public string Sha256Hash { get; set; } = string.Empty;

    public int IntegrityFailureCount { get; set; }

    public ICollection<FileShare> FileShares { get; set; } = new List<FileShare>();
}
