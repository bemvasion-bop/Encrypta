using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using System.Security.Claims;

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
    public async Task<IActionResult> GetStats()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
        {
            return Unauthorized();
        }

        var ownerId = int.Parse(userIdClaim.Value);

        if (User.IsInRole("Administrator"))
        {
            return Ok(new
            {
                totalUsers = await _context.Users.AsNoTracking().CountAsync(),
                totalDepartments = await _context.Departments.AsNoTracking().CountAsync(),
                totalFiles = await _context.Files.AsNoTracking().CountAsync(),
                encryptedFiles = await _context.Files.AsNoTracking().CountAsync(f => f.IsEncrypted),
                archivedFiles = await _context.Files.AsNoTracking().CountAsync(f => f.IsArchived),
                totalLogs = await _context.ActivityLogs.AsNoTracking().CountAsync(),
                filesShared = await _context.FileShares.AsNoTracking().CountAsync(fs => !fs.IsRevoked),
                sharedUsers = await _context.FileShares
                    .AsNoTracking()
                    .Where(fs => !fs.IsRevoked)
                    .Select(fs => fs.SharedWithUserId)
                    .Distinct()
                    .CountAsync(),
                failedLogins = await _context.SecurityAlerts.AsNoTracking().CountAsync(a => a.AlertType == "Failed Login"),
                lockedAccounts = await _context.Users.AsNoTracking().CountAsync(u =>
                    u.LockoutEnd != null && u.LockoutEnd > DateTime.UtcNow),
                activeSessions = await _context.Sessions.AsNoTracking().CountAsync(s => s.IsActive),
                integrityFailures = await _context.SecurityAlerts.AsNoTracking().CountAsync(a =>
                    a.AlertType == "Integrity Violation"),
                expiredSharedFiles = await _context.FileShares.AsNoTracking().CountAsync(fs =>
                    fs.ExpirationDate != null && fs.ExpirationDate.Value.Date < DateTime.UtcNow.Date),
                securityAlerts = await _context.SecurityAlerts.AsNoTracking().CountAsync(a => !a.IsResolved),
                recentActivities = await GetRecentActivitiesAsync()
            });
        }

        if (User.IsInRole("Auditor"))
        {
            // Materialize the shared file names first to avoid subquery blocking
            var sharedFileNames = await _context.FileShares
                .AsNoTracking()
                .Where(share =>
                    share.SharedWithUserId == ownerId &&
                    !share.IsRevoked &&
                    (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date))
                .Select(share => share.File.OriginalFileName)
                .ToListAsync();

            var accessibleLogs = _context.ActivityLogs
                .AsNoTracking()
                .Where(a => a.UserId == ownerId || sharedFileNames.Contains(a.FileName));

            var securityEvents = await accessibleLogs.CountAsync(a =>
                a.Action.Contains("Disable") ||
                a.Action.Contains("Delete") ||
                a.Action.Contains("Archive") ||
                a.Action.Contains("Encrypt") ||
                a.Action.Contains("Decrypt"));

            return Ok(new
            {
                totalActivities = await accessibleLogs.CountAsync(),
                filesReviewed = await _context.FileShares.AsNoTracking().CountAsync(share =>
                    share.SharedWithUserId == ownerId &&
                    !share.IsRevoked &&
                    (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date)),
                securityEvents,
                recentActivities = await accessibleLogs
                    .OrderByDescending(a => a.Timestamp)
                    .Take(5)
                    .Select(a => new
                    {
                        a.Action,
                        a.FileName,
                        a.Timestamp
                    })
                    .ToListAsync()
            });
        }

        var totalFiles = await _context.Files.AsNoTracking().CountAsync(f => f.OwnerId == ownerId);
        var encryptedFiles = await _context.Files.AsNoTracking().CountAsync(f =>
            f.OwnerId == ownerId && f.IsEncrypted);
        var archivedFiles = await _context.Files.AsNoTracking().CountAsync(f =>
            f.OwnerId == ownerId && f.IsArchived);
        var totalLogs = await _context.ActivityLogs.AsNoTracking().CountAsync(a => a.UserId == ownerId);
        var filesSharedByMe = await _context.FileShares.AsNoTracking().CountAsync(fs =>
            fs.SharedByUserId == ownerId &&
            !fs.IsRevoked);
        var filesSharedWithMe = await _context.FileShares.AsNoTracking().CountAsync(fs =>
            fs.SharedWithUserId == ownerId &&
            !fs.IsRevoked &&
            (fs.ExpirationDate == null || fs.ExpirationDate.Value.Date >= DateTime.UtcNow.Date));

        var recentActivities = await _context.ActivityLogs
            .AsNoTracking()
            .Where(a => a.UserId == ownerId)
            .OrderByDescending(a => a.Timestamp)
            .Take(5)
            .Select(a => new
            {
                a.Action,
                a.FileName,
                a.Timestamp
            })
            .ToListAsync();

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
    public async Task<IActionResult> GetRecentActivity()
    {
        var query = _context.ActivityLogs.AsNoTracking().AsQueryable();

        if (User.IsInRole("Employee") || User.IsInRole("Auditor"))
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
            {
                return Unauthorized();
            }

            if (User.IsInRole("Auditor"))
            {
                // Materialize the shared file names first to avoid subquery blocking
                var sharedFileNames = await _context.FileShares
                    .AsNoTracking()
                    .Where(share =>
                        share.SharedWithUserId == userId &&
                        !share.IsRevoked &&
                        (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date))
                    .Select(share => share.File.OriginalFileName)
                    .ToListAsync();

                query = query.Where(a => a.UserId == userId || sharedFileNames.Contains(a.FileName));
            }
            else
            {
                query = query.Where(a => a.UserId == userId);
            }
        }

        var recentLogs = await query
            .OrderByDescending(a => a.Timestamp)
            .Take(5)
            .Select(a => new
            {
                a.Action,
                a.FileName,
                a.Timestamp
            })
            .ToListAsync();

        return Ok(recentLogs);
    }

    private async Task<object> GetRecentActivitiesAsync()
    {
        return await _context.ActivityLogs
            .AsNoTracking()
            .OrderByDescending(a => a.Timestamp)
            .Take(5)
            .Select(a => new
            {
                a.Action,
                a.FileName,
                a.Timestamp
            })
            .ToListAsync();
    }
}
