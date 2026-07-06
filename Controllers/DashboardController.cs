using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using SecureFileEncryption.API.Data;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public DashboardController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("stats")]
    public IActionResult GetStats()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
        {
            return Unauthorized();
        }

        int ownerId = int.Parse(userIdClaim.Value);

        if (User.IsInRole("Administrator"))
        {
            return Ok(new
            {
                totalUsers = _context.Users.Count(),
                totalDepartments = _context.Departments.Count(),
                totalFiles = _context.Files.Count(),
                encryptedFiles = _context.Files.Count(f => f.IsEncrypted),
                archivedFiles = _context.Files.Count(f => f.IsArchived),
                totalLogs = _context.ActivityLogs.Count(),
                filesShared = _context.FileShares.Count(fs => !fs.IsRevoked),
                sharedUsers = _context.FileShares
                    .Where(fs => !fs.IsRevoked)
                    .Select(fs => fs.SharedWithUserId)
                    .Distinct()
                    .Count(),
                failedLogins = _context.SecurityAlerts.Count(a => a.AlertType == "Failed Login"),
                lockedAccounts = _context.Users.Count(u => u.LockoutEnd != null && u.LockoutEnd > DateTime.UtcNow),
                activeSessions = _context.Sessions.Count(s => s.IsActive),
                integrityFailures = _context.SecurityAlerts.Count(a => a.AlertType == "Integrity Violation"),
                expiredSharedFiles = _context.FileShares.Count(fs =>
                    fs.ExpirationDate != null && fs.ExpirationDate.Value.Date < DateTime.UtcNow.Date),
                securityAlerts = _context.SecurityAlerts.Count(a => !a.IsResolved),
                recentActivities = GetRecentActivities()
            });
        }

        if (User.IsInRole("Auditor"))
        {
            var sharedFileNames = _context.FileShares
                .Where(share =>
                    share.SharedWithUserId == ownerId &&
                    !share.IsRevoked &&
                    (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date))
                .Select(share => share.File.OriginalFileName);

            var accessibleLogs = _context.ActivityLogs
                .Where(a => a.UserId == ownerId || sharedFileNames.Contains(a.FileName));

            var securityEvents = accessibleLogs.Count(a =>
                a.Action.Contains("Disable") ||
                a.Action.Contains("Delete") ||
                a.Action.Contains("Archive") ||
                a.Action.Contains("Encrypt") ||
                a.Action.Contains("Decrypt"));

            return Ok(new
            {
                totalActivities = accessibleLogs.Count(),
                filesReviewed = _context.FileShares.Count(share =>
                    share.SharedWithUserId == ownerId &&
                    !share.IsRevoked &&
                    (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date)),
                securityEvents,
                recentActivities = accessibleLogs
                    .OrderByDescending(a => a.Timestamp)
                    .Take(5)
                    .Select(a => new
                    {
                        a.Action,
                        a.FileName,
                        a.Timestamp
                    })
                    .ToList()
            });
        }

        var totalFiles = _context.Files.Count(f => f.OwnerId == ownerId);

        var encryptedFiles = _context.Files
            .Count(f => f.OwnerId == ownerId && f.IsEncrypted);

        var archivedFiles = _context.Files
            .Count(f => f.OwnerId == ownerId && f.IsArchived);

        var totalLogs = _context.ActivityLogs.Count(a => a.UserId == ownerId);

        var filesSharedByMe = _context.FileShares.Count(fs =>
            fs.SharedByUserId == ownerId &&
            !fs.IsRevoked);

        var filesSharedWithMe = _context.FileShares.Count(fs =>
            fs.SharedWithUserId == ownerId &&
            !fs.IsRevoked &&
            (fs.ExpirationDate == null || fs.ExpirationDate.Value.Date >= DateTime.UtcNow.Date));

        var recentActivities = _context.ActivityLogs
            .Where(a => a.UserId == ownerId)
            .OrderByDescending(a => a.Timestamp)
            .Take(5)
            .Select(a => new
            {
                a.Action,
                a.FileName,
                a.Timestamp
            })
            .ToList();

        return Ok(new
        {
            totalFiles,
            encryptedFiles,
            archivedFiles,
            totalLogs,
            filesSharedByMe,
            filesSharedWithMe,
            recentActivities
        });
    }

    [HttpGet("recent")]
    public IActionResult GetRecentActivity()
    {
        var query = _context.ActivityLogs.AsQueryable();

        if (User.IsInRole("Employee") || User.IsInRole("Auditor"))
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
            {
                return Unauthorized();
            }

            if (User.IsInRole("Auditor"))
            {
                var sharedFileNames = _context.FileShares
                    .Where(share =>
                        share.SharedWithUserId == userId &&
                        !share.IsRevoked &&
                        (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date))
                    .Select(share => share.File.OriginalFileName);

                query = query.Where(a => a.UserId == userId || sharedFileNames.Contains(a.FileName));
            }
            else
            {
                query = query.Where(a => a.UserId == userId);
            }
        }

        var recentLogs = query
            .OrderByDescending(a => a.Timestamp)
            .Take(5)
            .Select(a => new
            {
                a.Action,
                a.FileName,
                a.Timestamp
            })
            .ToList();

        return Ok(recentLogs);
    }

    private object GetRecentActivities()
    {
        return _context.ActivityLogs
            .OrderByDescending(a => a.Timestamp)
            .Take(5)
            .Select(a => new
            {
                a.Action,
                a.FileName,
                a.Timestamp
            })
            .ToList();
    }
}
