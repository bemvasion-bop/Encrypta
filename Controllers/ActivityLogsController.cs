using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using System.Security.Claims;

namespace SecureFileEncryption.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ActivityLogsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ActivityLogsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetLogs(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "")
    {
        var query = _context.ActivityLogs
            .AsNoTracking()
            .AsQueryable();

        if (User.IsInRole("Employee") || User.IsInRole("Auditor"))
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim == null || !int.TryParse(userIdClaim.Value, out var userId))
            {
                return Unauthorized();
            }

            if (User.IsInRole("Auditor"))
            {
                var sharedFileNames = await _context.FileShares
                    .AsNoTracking()
                    .Where(share =>
                        share.SharedWithUserId == userId &&
                        !share.IsRevoked &&
                        (share.ExpirationDate == null || share.ExpirationDate.Value.Date >= DateTime.UtcNow.Date))
                    .Join(
                        _context.Files.AsNoTracking(),
                        share => share.FileId,
                        file => file.Id,
                        (share, file) => file.OriginalFileName)
                    .ToListAsync();

                query = query.Where(log =>
                    log.UserId == userId ||
                    sharedFileNames.Contains(log.FileName));
            }
            else
            {
                query = query.Where(log => log.UserId == userId);
            }
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(log =>
                log.Action.Contains(searchTerm) ||
                log.FileName.Contains(searchTerm) ||
                log.UserName.Contains(searchTerm));
        }

        var totalLogs = await query.CountAsync();

        var logs = await query
            .OrderByDescending(x => x.Timestamp)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(log => new
            {
                log.Id,
                log.Action,
                log.FileName,
                log.UserId,
                log.UserName,
                log.Timestamp
            })
            .ToListAsync();

        return Ok(new
        {
            totalLogs,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(
                totalLogs / (double)pageSize),
            logs
        });
    }
}
