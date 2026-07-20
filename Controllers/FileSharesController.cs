using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Models;
using SecureFileEncryption.API.Services;
using System.Security.Claims;
using FileShareModel = SecureFileEncryption.API.Models.FileShare;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/files")]
[Authorize]
public class FileSharesController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly EmailService _emailService;

    public FileSharesController(ApplicationDbContext context, EmailService emailService)
    {
        _context = context;
        _emailService = emailService;
    }

    [Authorize(Roles = "Employee")]
    [HttpGet("share-recipients")]
    public async Task<IActionResult> GetShareRecipients()
    {
        var currentUserId = GetCurrentUserId();

        if (currentUserId == null)
        {
            return Unauthorized();
        }

        var currentUser = await _context.Users
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == currentUserId.Value);

        if (currentUser == null)
        {
            return Unauthorized();
        }

        // Get allowed department IDs based on sharing policy
        var allowedDepartmentIds = await _context.DepartmentSharingPolicies
            .Where(dsp => dsp.SourceDepartmentId == currentUser.DepartmentId)
            .Select(dsp => dsp.TargetDepartmentId)
            .ToListAsync();

        var users = await _context.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .Where(u =>
                u.Id != currentUserId.Value &&
                u.IsActive &&
                u.Role.RoleName == "Employee" &&
                allowedDepartmentIds.Contains(u.DepartmentId))
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                RoleName = u.Role.RoleName,
                DepartmentName = u.Department.DepartmentName
            })
            .ToListAsync();

        return Ok(users);
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("share")]
    public async Task<IActionResult> ShareFile(FileShareRequest dto)
    {
        var currentUserId = GetCurrentUserId();

        if (currentUserId == null)
        {
            return Unauthorized();
        }

        if (!TryParsePermission(dto.Permission, out var permission))
        {
            return BadRequest("Invalid permission");
        }

        var file = await _context.Files.FirstOrDefaultAsync(f =>
            f.Id == dto.FileId &&
            f.OwnerId == currentUserId.Value);

        if (file == null)
        {
            return NotFound("File not found");
        }

        if (file.IsArchived)
        {
            return BadRequest("Cannot share archived files");
        }

        if (dto.SharedWithUserId == currentUserId.Value)
        {
            return BadRequest("Cannot share a file with yourself");
        }

        var sender = await _context.Users
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == currentUserId.Value);

        var recipient = await _context.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == dto.SharedWithUserId);

        if (recipient == null || !recipient.IsActive)
        {
            return BadRequest("Recipient must be an active user");
        }

        if (recipient.Role.RoleName != "Employee")
        {
            return BadRequest("Files can only be shared with co-employees.");
        }

        // Validate department sharing policy
        if (sender != null && recipient != null && sender.Department != null && recipient.Department != null)
        {
            var isAllowed = await _context.DepartmentSharingPolicies
                .AnyAsync(dsp =>
                    dsp.SourceDepartmentId == sender.DepartmentId &&
                    dsp.TargetDepartmentId == recipient.DepartmentId);

            if (!isAllowed)
            {
                // Log the policy violation
                _context.ActivityLogs.Add(new ActivityLog
                {
                    Action = "Department Policy Violation",
                    FileName = $"{sender.Department.DepartmentName} attempted to share \"{file.OriginalFileName}\" with {recipient.Department.DepartmentName} but the department policy denied the request.",
                    UserId = currentUserId,
                    UserName = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty
                });

                await _context.SaveChangesAsync();

                return StatusCode(403, "Your department is not permitted to share files with the selected department.");
            }
        }

        var existingShare = await _context.FileShares.FirstOrDefaultAsync(fs =>
            fs.FileId == dto.FileId &&
            fs.SharedWithUserId == dto.SharedWithUserId);

        if (existingShare != null)
        {
            if (!existingShare.IsRevoked)
            {
                return BadRequest("This file is already shared with the selected user");
            }

            existingShare.Permission = permission;
            existingShare.ExpirationDate = dto.ExpirationDate;
            existingShare.MaxDownloads = dto.MaxDownloads;
            existingShare.Watermark = dto.Watermark;
            existingShare.DownloadCount = 0;
            existingShare.IsRevoked = false;
            existingShare.SharedDate = DateTime.UtcNow;
            existingShare.SharedByUserId = currentUserId.Value;
        }
        else
        {
            _context.FileShares.Add(new FileShareModel
            {
                FileId = dto.FileId,
                SharedByUserId = currentUserId.Value,
                SharedWithUserId = dto.SharedWithUserId,
                Permission = permission,
                ExpirationDate = dto.ExpirationDate,
                MaxDownloads = dto.MaxDownloads,
                Watermark = dto.Watermark
            });
        }

        _context.ActivityLogs.Add(CreateActivityLog("Share File", file.OriginalFileName));
        await _context.SaveChangesAsync();
        await _emailService.SendEmailAsync(recipient.Email, "Encrypta file shared", $"{User.FindFirst(ClaimTypes.Name)?.Value} shared {file.OriginalFileName} with you.");

        return Ok(new { Message = "File shared successfully" });
    }

    [Authorize(Roles = "Employee")]
    [HttpGet("shared-with-me")]
    public async Task<IActionResult> GetSharedWithMe(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "",
        string sortBy = "Newest")
    {
        var currentUserId = GetCurrentUserId();

        if (currentUserId == null)
        {
            return Unauthorized();
        }

        var query = _context.FileShares
            .Include(fs => fs.File)
            .Include(fs => fs.SharedByUser)
                .ThenInclude(u => u.Department)
            .Where(fs => fs.SharedWithUserId == currentUserId.Value && !fs.IsRevoked);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(fs =>
                fs.File.OriginalFileName.Contains(searchTerm) ||
                fs.SharedByUser.FullName.Contains(searchTerm) ||
                fs.SharedByUser.Department.DepartmentName.Contains(searchTerm));
        }

        query = sortBy switch
        {
            "Oldest" => query.OrderBy(fs => fs.SharedDate),
            "NameAZ" => query.OrderBy(fs => fs.File.OriginalFileName),
            "NameZA" => query.OrderByDescending(fs => fs.File.OriginalFileName),
            _ => query.OrderByDescending(fs => fs.SharedDate)
        };

        var totalShares = await query.CountAsync();

        var shares = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(fs => new
            {
                fs.Id,
                fs.FileId,
                FileName = fs.File.OriginalFileName,
                fs.File.FileSize,
                fs.File.IsEncrypted,
                fs.File.IsArchived,
                Owner = fs.SharedByUser.FullName,
                Department = fs.SharedByUser.Department.DepartmentName,
                Permission = fs.Permission.ToString(),
                fs.SharedDate,
                fs.ExpirationDate,
                IsExpired = fs.ExpirationDate != null && fs.ExpirationDate.Value.Date < DateTime.UtcNow.Date
                ,
                fs.DownloadCount,
                fs.MaxDownloads,
                fs.Watermark
            })
            .ToListAsync();

        return Ok(new
        {
            totalShares,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(totalShares / (double)pageSize),
            shares
        });
    }

    [Authorize(Roles = "Employee")]
    [HttpGet("shared-by-me")]
    public async Task<IActionResult> GetSharedByMe(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "",
        string sortBy = "Newest")
    {
        var currentUserId = GetCurrentUserId();

        if (currentUserId == null)
        {
            return Unauthorized();
        }

        var query = _context.FileShares
            .Include(fs => fs.File)
            .Include(fs => fs.SharedWithUser)
                .ThenInclude(u => u.Department)
            .Where(fs => fs.SharedByUserId == currentUserId.Value);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(fs =>
                fs.File.OriginalFileName.Contains(searchTerm) ||
                fs.SharedWithUser.FullName.Contains(searchTerm) ||
                fs.SharedWithUser.Department.DepartmentName.Contains(searchTerm));
        }

        query = sortBy switch
        {
            "Oldest" => query.OrderBy(fs => fs.SharedDate),
            "NameAZ" => query.OrderBy(fs => fs.File.OriginalFileName),
            "NameZA" => query.OrderByDescending(fs => fs.File.OriginalFileName),
            _ => query.OrderByDescending(fs => fs.SharedDate)
        };

        var totalShares = await query.CountAsync();

        var shares = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(fs => new
            {
                fs.Id,
                fs.FileId,
                FileName = fs.File.OriginalFileName,
                Recipient = fs.SharedWithUser.FullName,
                Department = fs.SharedWithUser.Department.DepartmentName,
                Permission = fs.Permission.ToString(),
                fs.SharedDate,
                fs.ExpirationDate,
                fs.IsRevoked,
                IsExpired = fs.ExpirationDate != null && fs.ExpirationDate.Value.Date < DateTime.UtcNow.Date,
                fs.DownloadCount,
                fs.MaxDownloads,
                fs.Watermark
            })
            .ToListAsync();

        return Ok(new
        {
            totalShares,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(totalShares / (double)pageSize),
            shares
        });
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("revoke/{shareId}")]
    public async Task<IActionResult> RevokeShare(int shareId)
    {
        var share = await GetOwnedShare(shareId);

        if (share == null)
        {
            return NotFound("Share not found");
        }

        share.IsRevoked = true;
        _context.ActivityLogs.Add(CreateActivityLog("Revoke Share", share.File.OriginalFileName));
        await _context.SaveChangesAsync();
        var recipient = await _context.Users.FindAsync(share.SharedWithUserId);
        if (recipient != null)
        {
            await _emailService.SendEmailAsync(recipient.Email, "Encrypta share revoked", $"Access to {share.File.OriginalFileName} has been revoked.");
        }

        return Ok(new { Message = "Share revoked successfully" });
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("extend/{shareId}")]
    public async Task<IActionResult> ExtendShare(int shareId, ExtendShareRequest dto)
    {
        var share = await GetOwnedShare(shareId);

        if (share == null)
        {
            return NotFound("Share not found");
        }

        share.ExpirationDate = dto.ExpirationDate;
        share.IsRevoked = false;
        _context.ActivityLogs.Add(CreateActivityLog("Extend Share", share.File.OriginalFileName));
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Share extended successfully" });
    }

    [Authorize(Roles = "Employee")]
    [HttpDelete("remove-share/{shareId}")]
    public async Task<IActionResult> RemoveShare(int shareId)
    {
        var share = await GetOwnedShare(shareId);

        if (share == null)
        {
            return NotFound("Share not found");
        }

        _context.ActivityLogs.Add(CreateActivityLog("Remove Share", share.File.OriginalFileName));
        _context.FileShares.Remove(share);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Share removed successfully" });
    }

    [Authorize(Roles = "Employee")]
    [HttpPost("update-permission/{shareId}")]
    public async Task<IActionResult> UpdatePermission(int shareId, UpdateSharePermissionRequest dto)
    {
        if (!TryParsePermission(dto.Permission, out var permission))
        {
            return BadRequest("Invalid permission");
        }

        var share = await GetOwnedShare(shareId);

        if (share == null)
        {
            return NotFound("Share not found");
        }

        share.Permission = permission;
        _context.ActivityLogs.Add(CreateActivityLog("Permission Updated", share.File.OriginalFileName));
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Permission updated successfully" });
    }

    private async Task<FileShareModel?> GetOwnedShare(int shareId)
    {
        var currentUserId = GetCurrentUserId();

        if (currentUserId == null)
        {
            return null;
        }

        return await _context.FileShares
            .Include(fs => fs.File)
            .FirstOrDefaultAsync(fs =>
                fs.Id == shareId &&
                fs.SharedByUserId == currentUserId.Value);
    }

    private bool TryParsePermission(string permission, out FileSharePermission parsedPermission)
    {
        return Enum.TryParse(permission, true, out parsedPermission) &&
            Enum.IsDefined(typeof(FileSharePermission), parsedPermission) &&
            parsedPermission != FileSharePermission.Editor;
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

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        return int.TryParse(userIdClaim?.Value, out var userId)
            ? userId
            : null;
    }
}

public class FileShareRequest
{
    public int FileId { get; set; }

    public int SharedWithUserId { get; set; }

    public string Permission { get; set; } = string.Empty;

    public DateTime? ExpirationDate { get; set; }

    public int? MaxDownloads { get; set; }

    public bool Watermark { get; set; }
}

public class UpdateSharePermissionRequest
{
    public string Permission { get; set; } = string.Empty;
}

public class ExtendShareRequest
{
    public DateTime? ExpirationDate { get; set; }
}
