using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Models;
using System.Security.Claims;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/security-center")]
[Authorize(Roles = "Administrator,Auditor")]
public class SecurityCenterController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public SecurityCenterController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
    {
        var now = DateTime.UtcNow;

        return Ok(new
        {
            failedLogins = await _context.SecurityAlerts.CountAsync(a => a.AlertType == "Failed Login"),
            lockedAccounts = await _context.Users.CountAsync(u => u.LockoutEnd != null && u.LockoutEnd > now),
            activeSessions = await _context.Sessions.CountAsync(s => s.IsActive),
            integrityFailures = await _context.SecurityAlerts.CountAsync(a => a.AlertType == "Integrity Violation"),
            expiredSharedFiles = await _context.FileShares.CountAsync(s =>
                s.ExpirationDate != null && s.ExpirationDate.Value.Date < now.Date),
            securityAlerts = await _context.SecurityAlerts.CountAsync(a => !a.IsResolved)
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetSecurityCenter()
    {
        var now = DateTime.UtcNow;

        var lockedUsers = await _context.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .Where(u => u.LockoutEnd != null && u.LockoutEnd > now)
            .OrderBy(u => u.LockoutEnd)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                Role = u.Role.RoleName,
                Department = u.Department.DepartmentName,
                u.FailedLoginAttempts,
                u.LockoutEnd
            })
            .ToListAsync();

        var alerts = await _context.SecurityAlerts
            .OrderByDescending(a => a.CreatedAt)
            .Take(50)
            .Select(a => new
            {
                a.Id,
                a.AlertType,
                a.Message,
                a.Severity,
                a.UserName,
                a.IpAddress,
                a.CreatedAt,
                a.IsResolved
            })
            .ToListAsync();

        var recentLogins = await _context.Sessions
            .Include(s => s.User)
            .OrderByDescending(s => s.LoginTime)
            .Take(20)
            .Select(s => new
            {
                s.Id,
                User = s.User.FullName,
                s.IpAddress,
                s.Browser,
                s.Device,
                s.LoginTime,
                s.LastActivity,
                s.IsActive
            })
            .ToListAsync();

        var failedLogins = await _context.ActivityLogs
            .Where(log => log.Action == "Failed Login")
            .OrderByDescending(log => log.Timestamp)
            .Take(20)
            .Select(log => new
            {
                log.UserName,
                log.FileName,
                log.Timestamp
            })
            .ToListAsync();

        var activeSessions = await _context.Sessions
            .Include(s => s.User)
            .Where(s => s.IsActive)
            .OrderByDescending(s => s.LastActivity)
            .Take(50)
            .Select(s => new
            {
                s.Id,
                User = s.User.FullName,
                s.IpAddress,
                s.Device,
                s.LastActivity
            })
            .ToListAsync();

        var expiredShares = await _context.FileShares
            .Include(s => s.File)
            .Include(s => s.SharedByUser)
            .Include(s => s.SharedWithUser)
            .Where(s => s.ExpirationDate != null && s.ExpirationDate.Value.Date < now.Date)
            .OrderByDescending(s => s.ExpirationDate)
            .Take(50)
            .Select(s => new
            {
                s.Id,
                FileName = s.File.OriginalFileName,
                Owner = s.SharedByUser.FullName,
                Recipient = s.SharedWithUser.FullName,
                s.ExpirationDate,
                s.IsRevoked
            })
            .ToListAsync();

        var integrityViolations = await _context.Files
            .Where(f => f.IntegrityFailureCount > 0)
            .OrderByDescending(f => f.IntegrityFailureCount)
            .Select(f => new
            {
                f.Id,
                FileName = f.OriginalFileName,
                f.IntegrityFailureCount
            })
            .ToListAsync();

        return Ok(new
        {
            lockedUsers,
            alerts,
            recentLogins,
            failedLogins,
            activeSessions,
            expiredShares,
            integrityViolations
        });
    }

    [HttpPost("unlock-user/{userId}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> UnlockUser(int userId)
    {
        var user = await _context.Users.FindAsync(userId);

        if (user == null)
        {
            return NotFound("User not found.");
        }

        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        _context.ActivityLogs.Add(new ActivityLog
        {
            Action = "Account Unlocked",
            FileName = user.Email,
            UserId = GetCurrentUserId(),
            UserName = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty
        });
        await _context.SaveChangesAsync();

        return Ok(new { message = "Account unlocked." });
    }

    [HttpPost("alerts/{alertId}/resolve")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> ResolveAlert(int alertId)
    {
        var alert = await _context.SecurityAlerts.FindAsync(alertId);

        if (alert == null)
        {
            return NotFound("Alert not found.");
        }

        alert.IsResolved = true;
        await _context.SaveChangesAsync();

        return Ok(new { message = "Alert resolved." });
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdClaim?.Value, out var userId) ? userId : null;
    }
}
