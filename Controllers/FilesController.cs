using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Models;
using SecureFileEncryption.API.Services;
using Microsoft.EntityFrameworkCore;
using FileShareModel = SecureFileEncryption.API.Models.FileShare;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FilesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly EncryptionService _encryptionService;
    private readonly FileIntegrityService _fileIntegrityService;

    public FilesController(
        ApplicationDbContext context,
        EncryptionService encryptionService,
        FileIntegrityService fileIntegrityService)
    {
        _context = context;
        _encryptionService = encryptionService;
        _fileIntegrityService = fileIntegrityService;
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
            return null;

        return userId;
    }

    private bool IsAuditor()
    {
        return User.IsInRole("Auditor");
    }

    private IQueryable<FileRecord> GetVisibleFiles()
    {
        var query = _context.Files.AsQueryable();

        var currentUserId = GetCurrentUserId();

        return currentUserId == null
            ? query.Where(f => false)
            : query.Where(f => f.OwnerId == currentUserId.Value);
    }

    private ActivityLog CreateActivityLog(string action, string fileName)
    {
        return new ActivityLog
        {
            Action = action,
            FileName = fileName,
            UserId = GetCurrentUserId(),
            UserName = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty
        };
    }

    private SecurityAlert CreateSecurityAlert(string type, string message, string severity)
    {
        return new SecurityAlert
        {
            AlertType = type,
            Message = message,
            Severity = severity,
            UserId = GetCurrentUserId(),
            UserName = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty
        };
    }

    private async Task<FileShareModel?> GetActiveShareAsync(int fileId, int userId)
    {
        var share = await _context.FileShares
            .FirstOrDefaultAsync(fs =>
                fs.FileId == fileId &&
                fs.SharedWithUserId == userId &&
                !fs.IsRevoked &&
                (fs.ExpirationDate == null || fs.ExpirationDate.Value.Date >= DateTime.UtcNow.Date));

        if (share != null)
        {
            return share;
        }

        var expiredShare = await _context.FileShares.FirstOrDefaultAsync(fs =>
            fs.FileId == fileId &&
            fs.SharedWithUserId == userId &&
            !fs.IsRevoked &&
            fs.ExpirationDate != null &&
            fs.ExpirationDate.Value.Date < DateTime.UtcNow.Date);

        if (expiredShare != null)
        {
            expiredShare.IsRevoked = true;
            _context.ActivityLogs.Add(CreateActivityLog("Expired Share", fileId.ToString()));
            _context.SecurityAlerts.Add(CreateSecurityAlert(
                "Expired Share",
                "A shared file access expired and was revoked.",
                "Medium"));
            await _context.SaveChangesAsync();
        }

        return null;
    }

    private bool CanDownloadShare(FileShareModel share)
    {
        return (share.Permission == FileSharePermission.Downloader ||
            share.Permission == FileSharePermission.Editor) &&
            (share.MaxDownloads == null || share.DownloadCount < share.MaxDownloads);
    }

    private bool CanEditShare(FileShareModel share)
    {
        return share.Permission == FileSharePermission.Editor;
    }

    private bool CanViewShare(FileShareModel share)
    {
        return share.Permission == FileSharePermission.Viewer ||
            share.Permission == FileSharePermission.Downloader ||
            share.Permission == FileSharePermission.Editor;
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("upload")]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        try
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file uploaded.");

            string uploadsFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "Uploads");

            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            string uniqueFileName =
                Guid.NewGuid() + "_" + file.FileName;

            string filePath = Path.Combine(
                uploadsFolder,
                uniqueFileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var sha256Hash = await _fileIntegrityService.ComputeSha256Async(filePath);

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null)
                return Unauthorized();

            int ownerId = int.Parse(userIdClaim.Value);

            var fileRecord = new FileRecord
            {
                OriginalFileName = file.FileName,
                StoredFileName = uniqueFileName,
                FilePath = filePath,
                FileSize = file.Length,
                IsEncrypted = false,
                OwnerId = ownerId,
                Sha256Hash = sha256Hash
            };

            _context.Files.Add(fileRecord);

            _context.ActivityLogs.Add(CreateActivityLog("Upload", file.FileName));

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "File uploaded successfully.",
                File = new
                {
                    fileRecord.Id,
                    FileName = fileRecord.OriginalFileName,
                    fileRecord.FileSize,
                    fileRecord.UploadedAt,
                    fileRecord.IsEncrypted
                }
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.ToString());
        }
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("encrypt/{id}")]
    public async Task<IActionResult> EncryptFile(int id)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null)
                return Unauthorized();

            int currentUserId = int.Parse(userIdClaim.Value);

            var fileRecord = await _context.Files
                .FirstOrDefaultAsync(f => f.Id == id);

            if (fileRecord == null)
                return NotFound("File not found.");

            var isOwner = fileRecord.OwnerId == currentUserId;
            var activeShare = await GetActiveShareAsync(id, currentUserId);

            if (!isOwner && (activeShare == null || !CanEditShare(activeShare)))
            {
                return Forbid();
            }

            if (fileRecord.IsArchived)
                return BadRequest("Archived files cannot be encrypted.");

            if (fileRecord.IsEncrypted)
                return BadRequest("File is already encrypted.");

            if (!System.IO.File.Exists(fileRecord.FilePath))
                return BadRequest("Physical file not found.");

            string encryptedPath = fileRecord.FilePath + ".enc";

            _encryptionService.EncryptFile(
                fileRecord.FilePath,
                encryptedPath);

            fileRecord.FilePath = encryptedPath;
            fileRecord.StoredFileName += ".enc";
            fileRecord.IsEncrypted = true;
            fileRecord.Sha256Hash = await _fileIntegrityService.ComputeSha256Async(encryptedPath);

            _context.ActivityLogs.Add(CreateActivityLog("Encrypt", fileRecord.OriginalFileName));

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "File encrypted successfully."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.ToString());
        }
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("decrypt/{id}")]
    public async Task<IActionResult> DecryptFile(int id)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null)
                return Unauthorized();

            int currentUserId = int.Parse(userIdClaim.Value);

            var fileRecord = await _context.Files
                .FirstOrDefaultAsync(f => f.Id == id);

            if (fileRecord == null)
                return NotFound("File not found.");

            var isOwner = fileRecord.OwnerId == currentUserId;
            var activeShare = await GetActiveShareAsync(id, currentUserId);

            if (!isOwner && (activeShare == null || !CanEditShare(activeShare)))
            {
                return Forbid();
            }

            if (fileRecord.IsArchived)
                return BadRequest("Archived files cannot be decrypted.");

            if (!fileRecord.IsEncrypted)
                return BadRequest("File is not encrypted.");

            if (!System.IO.File.Exists(fileRecord.FilePath))
                return BadRequest("Encrypted file not found.");

            string decryptedPath =
                fileRecord.FilePath.Replace(".enc", "");

            _encryptionService.DecryptFile(
                fileRecord.FilePath,
                decryptedPath);

            fileRecord.FilePath = decryptedPath;
            fileRecord.StoredFileName =
                fileRecord.StoredFileName.Replace(".enc", "");

            fileRecord.IsEncrypted = false;
            fileRecord.Sha256Hash = await _fileIntegrityService.ComputeSha256Async(decryptedPath);

            _context.ActivityLogs.Add(CreateActivityLog("Decrypt", fileRecord.OriginalFileName));

            await _context.SaveChangesAsync();

            return Ok(new
            {
                Message = "File decrypted successfully."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.ToString());
        }
    }

    [Authorize(Roles = "Employee")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> ArchiveFile(int id)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null)
                return Unauthorized();

            int ownerId = int.Parse(userIdClaim.Value);

            var fileRecord = await _context.Files
                .FirstOrDefaultAsync(f =>
                    f.Id == id &&
                    f.OwnerId == ownerId &&
                    !f.IsArchived);

            if (fileRecord == null)
                return NotFound("File not found.");

            fileRecord.IsArchived = true;

            _context.ActivityLogs.Add(CreateActivityLog("Archive", fileRecord.OriginalFileName));

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "File archived successfully."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.ToString());
        }
    }

    [Authorize(Roles = "Employee")]
    [HttpGet]
    public IActionResult GetFiles(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "",
        string statusFilter = "All",
        string sortBy = "Newest")
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
            return Unauthorized();

        int ownerId = int.Parse(userIdClaim.Value);

        var query = GetVisibleFiles()
            .Where(f => !f.IsArchived);

        // Search
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(f =>
                f.OriginalFileName.Contains(searchTerm));
        }

        if (statusFilter == "Encrypted")
        {
            query = query.Where(f => f.IsEncrypted);
        }
        else if (statusFilter == "NotEncrypted")
        {
            query = query.Where(f => !f.IsEncrypted);
        }

        // Sorting
        query = sortBy switch
        {
            "Oldest" => query.OrderBy(f => f.UploadedAt),
            "NameAZ" => query.OrderBy(f => f.OriginalFileName),
            "NameZA" => query.OrderByDescending(f => f.OriginalFileName),
            _ => query.OrderByDescending(f => f.UploadedAt)
        };

        var totalFiles = query.Count();

        var files = query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(f => new
            {
                f.Id,
                FileName = f.OriginalFileName,
                f.FileSize,
                f.UploadedAt,
                f.IsEncrypted
            })
            .ToList();

        return Ok(new
        {
            totalFiles,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(totalFiles / (double)pageSize),
            files
        });
    }

    [Authorize(Roles = "Employee")]
    [HttpGet("recycle-bin")]
    public IActionResult GetRecycleBinFiles(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "",
        string sortBy = "Newest")
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
            return Unauthorized();

        int ownerId = int.Parse(userIdClaim.Value);

        var query = GetVisibleFiles()
            .Where(f => f.IsArchived);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(f =>
                f.OriginalFileName.Contains(searchTerm));
        }

        query = sortBy switch
        {
            "Oldest" => query.OrderBy(f => f.UploadedAt),
            "NameAZ" => query.OrderBy(f => f.OriginalFileName),
            "NameZA" => query.OrderByDescending(f => f.OriginalFileName),
            _ => query.OrderByDescending(f => f.UploadedAt)
        };

        var totalFiles = query.Count();

        var files = query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(f => new
            {
                f.Id,
                FileName = f.OriginalFileName,
                f.FileSize,
                f.UploadedAt,
                f.IsEncrypted,
                f.OwnerId
            })
            .ToList();

        return Ok(new
        {
            totalFiles,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(totalFiles / (double)pageSize),
            files
        });
    }

    [Authorize(Roles = "Administrator,Auditor")]
    [HttpGet("admin-overview")]
    public async Task<IActionResult> GetAdminFileOverview(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "",
        string statusFilter = "All",
        string sharingFilter = "All",
        string sortBy = "Newest")
    {
        // Build query with owner information via JOIN
        var query = from file in _context.Files.AsNoTracking()
                    join owner in _context.Users.AsNoTracking() on file.OwnerId equals owner.Id
                    join dept in _context.Departments.AsNoTracking() on owner.DepartmentId equals dept.Id
                    join role in _context.Roles.AsNoTracking() on owner.RoleId equals role.Id
                    select new
                    {
                        file.Id,
                        FileName = file.OriginalFileName,
                        file.FileSize,
                        file.UploadedAt,
                        file.IsEncrypted,
                        file.IsArchived,
                        file.IntegrityFailureCount,
                        Owner = owner.FullName,
                        OwnerEmail = owner.Email,
                        OwnerDepartment = dept.DepartmentName,
                        OwnerRole = role.RoleName,
                        file.OwnerId
                    };

        // Apply search filter
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(row =>
                row.FileName.Contains(searchTerm) ||
                row.Owner.Contains(searchTerm) ||
                row.OwnerEmail.Contains(searchTerm) ||
                row.OwnerDepartment.Contains(searchTerm));
        }

        // Apply status filter
        query = statusFilter switch
        {
            "Encrypted" => query.Where(row => row.IsEncrypted),
            "NotEncrypted" => query.Where(row => !row.IsEncrypted),
            "Archived" => query.Where(row => row.IsArchived),
            "Active" => query.Where(row => !row.IsArchived),
            _ => query
        };

        // For sharing filter, we need to count shares
        if (sharingFilter == "Shared")
        {
            var sharedFileIds = await _context.FileShares
                .Where(fs => !fs.IsRevoked)
                .Select(fs => fs.FileId)
                .Distinct()
                .ToListAsync();
            query = query.Where(row => sharedFileIds.Contains(row.Id));
        }
        else if (sharingFilter == "NotShared")
        {
            var sharedFileIds = await _context.FileShares
                .Where(fs => !fs.IsRevoked)
                .Select(fs => fs.FileId)
                .Distinct()
                .ToListAsync();
            query = query.Where(row => !sharedFileIds.Contains(row.Id));
        }

        var totalFiles = await query.CountAsync();

        // Apply sorting
        query = sortBy switch
        {
            "Oldest" => query.OrderBy(row => row.UploadedAt),
            "NameAZ" => query.OrderBy(row => row.FileName),
            "NameZA" => query.OrderByDescending(row => row.FileName),
            "OwnerAZ" => query.OrderBy(row => row.Owner).ThenBy(row => row.FileName),
            _ => query.OrderByDescending(row => row.UploadedAt)
        };

        var files = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        // Get share counts for the current page files
        var fileIds = files.Select(f => f.Id).ToList();
        var shareCounts = await _context.FileShares
            .AsNoTracking()
            .Where(fs => fileIds.Contains(fs.FileId) && !fs.IsRevoked)
            .GroupBy(fs => fs.FileId)
            .Select(g => new { FileId = g.Key, Count = g.Count() })
            .ToListAsync();

        var shareCountDict = shareCounts.ToDictionary(sc => sc.FileId, sc => sc.Count);

        // Fetch shares for the files on the current page
        var shares = await _context.FileShares
            .AsNoTracking()
            .Where(share => fileIds.Contains(share.FileId))
            .Join(
                _context.Users.AsNoTracking(),
                share => share.SharedByUserId,
                user => user.Id,
                (share, user) => new { Share = share, SharedByUser = user })
            .Join(
                _context.Departments.AsNoTracking(),
                su => su.SharedByUser.DepartmentId,
                dept => dept.Id,
                (su, dept) => new { su.Share, su.SharedByUser, SharedByDepartment = dept })
            .Join(
                _context.Users.AsNoTracking(),
                sud => sud.Share.SharedWithUserId,
                user => user.Id,
                (sud, user) => new { sud.Share, sud.SharedByUser, sud.SharedByDepartment, SharedWithUser = user })
            .Join(
                _context.Departments.AsNoTracking(),
                suw => suw.SharedWithUser.DepartmentId,
                dept => dept.Id,
                (suw, dept) => new
                {
                    suw.Share.FileId,
                    suw.Share.Id,
                    Sender = suw.SharedByUser.FullName,
                    SenderEmail = suw.SharedByUser.Email,
                    SenderDepartment = suw.SharedByDepartment.DepartmentName,
                    Recipient = suw.SharedWithUser.FullName,
                    RecipientEmail = suw.SharedWithUser.Email,
                    RecipientDepartment = dept.DepartmentName,
                    Permission = suw.Share.Permission.ToString(),
                    suw.Share.SharedDate,
                    suw.Share.ExpirationDate,
                    suw.Share.IsRevoked,
                    IsExpired = suw.Share.ExpirationDate != null &&
                        suw.Share.ExpirationDate.Value.Date < DateTime.UtcNow.Date,
                    suw.Share.DownloadCount,
                    suw.Share.MaxDownloads
                })
            .OrderByDescending(share => share.SharedDate)
            .ToListAsync();

        return Ok(new
        {
            totalFiles,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(totalFiles / (double)pageSize),
            files = files.Select(file => new
            {
                file.Id,
                file.FileName,
                file.FileSize,
                file.UploadedAt,
                file.IsEncrypted,
                file.IsArchived,
                file.IntegrityFailureCount,
                file.Owner,
                file.OwnerEmail,
                file.OwnerDepartment,
                file.OwnerRole,
                ShareCount = shareCountDict.ContainsKey(file.Id) ? shareCountDict[file.Id] : 0,
                Shares = shares.Where(share => share.FileId == file.Id).ToList()
            })
        });
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("restore/{id}")]
    public async Task<IActionResult> RestoreFile(int id)
    {
        try
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            int ownerId = currentUserId.Value;

            var fileRecord = await _context.Files
                .FirstOrDefaultAsync(f =>
                    f.Id == id &&
                    f.OwnerId == ownerId &&
                    f.IsArchived);

            if (fileRecord == null)
                return NotFound("File not found.");

            fileRecord.IsArchived = false;

            _context.ActivityLogs.Add(CreateActivityLog("Restore", fileRecord.OriginalFileName));

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "File restored successfully."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.ToString());
        }
    }

    [Authorize(Roles = "Employee")]
    [HttpDelete("permanent-delete/{id}")]
    public async Task<IActionResult> PermanentDeleteFile(int id)
    {
        try
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null)
                return Unauthorized();

            int ownerId = int.Parse(userIdClaim.Value);

            var fileRecord = await _context.Files
                .FirstOrDefaultAsync(f =>
                    f.Id == id &&
                    f.OwnerId == ownerId &&
                    f.IsArchived);

            if (fileRecord == null)
                return NotFound("File not found.");

            if (System.IO.File.Exists(fileRecord.FilePath))
            {
                System.IO.File.Delete(fileRecord.FilePath);
            }

            _context.ActivityLogs.Add(CreateActivityLog("Permanent Delete", fileRecord.OriginalFileName));

            _context.Files.Remove(fileRecord);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "File permanently deleted successfully."
            });
        }
        catch (Exception ex)
        {
            return BadRequest(ex.ToString());
        }
    }

    [Authorize(Roles = "Employee")]
    [HttpGet("download/{id}")]
    public async Task<IActionResult> DownloadFile(int id)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
        {
            return Unauthorized();
        }

        int currentUserId = int.Parse(userIdClaim.Value);

        var fileRecord = _context.Files.FirstOrDefault(f => f.Id == id);

        if (fileRecord == null)
        {
            return NotFound("File not found.");
        }

        var isOwner = fileRecord.OwnerId == currentUserId;
        var isSharedDownload = false;

        if (IsAuditor() || !isOwner)
        {
            var activeShare = await GetActiveShareAsync(id, currentUserId);

            if (activeShare == null || !CanDownloadShare(activeShare))
            {
                _context.ActivityLogs.Add(CreateActivityLog("Unauthorized Download Attempt", fileRecord.OriginalFileName));
                _context.SecurityAlerts.Add(CreateSecurityAlert(
                    "Unauthorized Download Attempt",
                    $"Unauthorized download attempt for {fileRecord.OriginalFileName}.",
                    "High"));
                await _context.SaveChangesAsync();
                return Forbid();
            }

            isSharedDownload = true;
            activeShare.DownloadCount++;
        }

        if (fileRecord.IsArchived && !isOwner)
        {
            return Forbid();
        }

        if (!System.IO.File.Exists(fileRecord.FilePath))
        {
            return NotFound("Physical file not found. ");
        }

        var currentHash = await _fileIntegrityService.ComputeSha256Async(fileRecord.FilePath);

        if (!string.IsNullOrWhiteSpace(fileRecord.Sha256Hash) &&
            !currentHash.Equals(fileRecord.Sha256Hash, StringComparison.OrdinalIgnoreCase))
        {
            fileRecord.IntegrityFailureCount++;
            _context.ActivityLogs.Add(CreateActivityLog("Integrity Check Failed", fileRecord.OriginalFileName));
            _context.SecurityAlerts.Add(CreateSecurityAlert(
                "Integrity Violation",
                $"File integrity compromised: {fileRecord.OriginalFileName}.",
                "Critical"));
            await _context.SaveChangesAsync();
            return BadRequest("File integrity compromised.");
        }

        var fileBytes = System.IO.File.ReadAllBytes(fileRecord.FilePath);


        _context.ActivityLogs.Add(CreateActivityLog(
            isSharedDownload ? "Shared File Downloaded" : "Download",
            fileRecord.OriginalFileName));

        await _context.SaveChangesAsync();


        return File(fileBytes, "application/octet-stream", fileRecord.OriginalFileName);
    }

    [Authorize(Roles = "Employee")]
    [HttpGet("view/{id}")]
    public async Task<IActionResult> ViewFile(int id)
    {
        var currentUserId = GetCurrentUserId();

        if (currentUserId == null)
        {
            return Unauthorized();
        }

        var fileRecord = await _context.Files.FirstOrDefaultAsync(f => f.Id == id);

        if (fileRecord == null)
        {
            return NotFound("File not found.");
        }

        var currentUser = await _context.Users.FindAsync(currentUserId.Value);
        var owner = await _context.Users.FindAsync(fileRecord.OwnerId);

        if (currentUser == null || owner == null)
        {
            return Unauthorized();
        }

        var isOwner = fileRecord.OwnerId == currentUserId.Value;
        var activeShare = await GetActiveShareAsync(id, currentUserId.Value);
        var canView = (!IsAuditor() && isOwner) ||
            (activeShare != null && CanViewShare(activeShare));

        if (!canView)
        {
            _context.ActivityLogs.Add(CreateActivityLog("Unauthorized View Attempt", fileRecord.OriginalFileName));
            _context.SecurityAlerts.Add(CreateSecurityAlert(
                "Unauthorized View Attempt",
                $"Unauthorized view attempt for {fileRecord.OriginalFileName}.",
                "High"));
            await _context.SaveChangesAsync();
            return Forbid();
        }

        if (fileRecord.IsArchived && !isOwner)
        {
            return Forbid();
        }

        if (fileRecord.IsEncrypted)
        {
            return BadRequest("Preview is not available for encrypted files. Please decrypt the file first.");
        }

        var contentType = GetPreviewContentType(fileRecord.OriginalFileName);

        if (contentType == null)
        {
            return BadRequest("Preview is not available for this file type. Please download the file.");
        }

        if (!System.IO.File.Exists(fileRecord.FilePath))
        {
            return NotFound("Physical file not found.");
        }

        var currentHash = await _fileIntegrityService.ComputeSha256Async(fileRecord.FilePath);

        if (!string.IsNullOrWhiteSpace(fileRecord.Sha256Hash) &&
            !currentHash.Equals(fileRecord.Sha256Hash, StringComparison.OrdinalIgnoreCase))
        {
            fileRecord.IntegrityFailureCount++;
            _context.ActivityLogs.Add(CreateActivityLog("Integrity Check Failed", fileRecord.OriginalFileName));
            _context.SecurityAlerts.Add(CreateSecurityAlert(
                "Integrity Violation",
                $"File integrity compromised: {fileRecord.OriginalFileName}.",
                "Critical"));
            await _context.SaveChangesAsync();
            return BadRequest("File integrity compromised.");
        }

        _context.ActivityLogs.Add(CreateActivityLog("View", fileRecord.OriginalFileName));
        await _context.SaveChangesAsync();

        var safeFileName = fileRecord.OriginalFileName.Replace("\"", string.Empty);
        Response.Headers["Content-Disposition"] =
            $"inline; filename=\"{safeFileName}\"; filename*=UTF-8''{Uri.EscapeDataString(safeFileName)}";

        var stream = new FileStream(fileRecord.FilePath, FileMode.Open, FileAccess.Read, System.IO.FileShare.Read);
        return File(stream, contentType, enableRangeProcessing: true);
    }

    private static string? GetPreviewContentType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".jpeg" => "image/jpeg",
            ".txt" => "text/plain",
            _ => null
        };
    }
}
