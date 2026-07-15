using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Models;
using System.Diagnostics;
using System.Security.Claims;
using System.Text;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator,Auditor")]
public class ReportsController : ControllerBase
{
    private static readonly string[] FileTypeLabels =
    {
        "PDF",
        "DOCX",
        "XLSX",
        "PNG",
        "JPG",
        "ZIP",
        "TXT"
    };

    private readonly ApplicationDbContext _context;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(ApplicationDbContext context, ILogger<ReportsController> logger)
    {
        _context = context;
        _logger = logger;
    }

    [HttpGet("filter-options")]
    public async Task<IActionResult> GetFilterOptions()
    {
        var departments = await _context.Departments
            .OrderBy(d => d.DepartmentName)
            .Select(d => new { d.Id, d.DepartmentName })
            .ToListAsync();

        var roles = await _context.Roles
            .OrderBy(r => r.RoleName)
            .Select(r => new { r.Id, r.RoleName })
            .ToListAsync();

        return Ok(new { departments, roles });
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard([FromQuery] ReportFilter filter)
    {
        return await RunLoggedAsync(
            "Reports dashboard",
            async () => Ok(await BuildDashboardReport(filter)));
    }

    [HttpGet("file-types")]
    public async Task<IActionResult> GetFileTypes([FromQuery] ReportFilter filter)
    {
        return Ok(await BuildFileTypesReport(filter));
    }

    [HttpGet("encryption-statistics")]
    public async Task<IActionResult> GetEncryptionStatistics([FromQuery] ReportFilter filter)
    {
        return Ok(await BuildEncryptionStatisticsReport(filter));
    }

    [HttpGet("activity-summary")]
    public async Task<IActionResult> GetActivitySummary([FromQuery] ReportFilter filter)
    {
        return Ok(await BuildActivitySummaryReport(filter));
    }

    [HttpGet("top-users")]
    public async Task<IActionResult> GetTopUsers([FromQuery] ReportFilter filter)
    {
        return await RunLoggedAsync(
            "Reports top-users",
            async () => Ok(await BuildTopUsersReport(filter)));
    }

    [HttpGet("top-departments")]
    public async Task<IActionResult> GetTopDepartments([FromQuery] ReportFilter filter)
    {
        return Ok(await BuildTopDepartmentsReport(filter));
    }

    [HttpGet("shared-files")]
    public async Task<IActionResult> GetSharedFiles([FromQuery] ReportFilter filter)
    {
        return await RunLoggedAsync(
            "Reports shared-files",
            async () => Ok(await BuildSharedFilesReport(filter)));
    }

    [HttpGet("security-events")]
    public async Task<IActionResult> GetSecurityEvents([FromQuery] ReportFilter filter)
    {
        return Ok(await BuildSecurityEventsReport(filter));
    }

    [HttpGet("export/{reportName}")]
    public async Task<IActionResult> ExportReport(
        string reportName,
        [FromQuery] string format,
        [FromQuery] ReportFilter filter)
    {
        var rows = await BuildExportRows(reportName, filter);

        if (rows.Count == 0)
        {
            rows.Add(new Dictionary<string, string>
            {
                ["Message"] = "No data found for the selected report and filters."
            });
        }

        var safeReportName = NormalizeReportName(reportName);
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");

        if (format.Equals("excel", StringComparison.OrdinalIgnoreCase) ||
            format.Equals("xlsx", StringComparison.OrdinalIgnoreCase))
        {
            AddReportLog("Export Excel", safeReportName);
            await _context.SaveChangesAsync();

            var bytes = BuildExcelCompatibleWorkbook(rows, safeReportName);
            return File(
                bytes,
                "application/vnd.ms-excel",
                $"{safeReportName}-{timestamp}.xls");
        }

        if (format.Equals("pdf", StringComparison.OrdinalIgnoreCase))
        {
            AddReportLog("Export PDF", safeReportName);
            await _context.SaveChangesAsync();

            var bytes = BuildPdf(rows, safeReportName);
            return File(
                bytes,
                "application/pdf",
                $"{safeReportName}-{timestamp}.pdf");
        }

        return BadRequest("Export format must be pdf or excel.");
    }

    private async Task<object> BuildDashboardReport(ReportFilter filter)
    {
        var files = ApplyFileFilters(filter);
        var shares = ApplyShareFilters(filter);
        var downloads = ApplyActivityFilters(filter)
            .Where(log => log.Action.Contains("Download"));

        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var nextMonth = monthStart.AddMonths(1);

        return new
        {
            totalUsers = await ApplyUserFilters(filter).CountAsync(),
            totalDepartments = await ApplyDepartmentFilters(filter).CountAsync(),
            totalFiles = await files.CountAsync(),
            encryptedFiles = await files.CountAsync(f => f.File.IsEncrypted),
            archivedFiles = await files.CountAsync(f => f.File.IsArchived),
            sharedFiles = await shares
                .Where(s => !s.Share.IsRevoked)
                .Select(s => s.Share.FileId)
                .Distinct()
                .CountAsync(),
            filesUploadedToday = await files.CountAsync(f =>
                f.File.UploadedAt >= today && f.File.UploadedAt < tomorrow),
            filesUploadedThisMonth = await files.CountAsync(f =>
                f.File.UploadedAt >= monthStart && f.File.UploadedAt < nextMonth),
            filesDownloadedToday = await downloads.CountAsync(log =>
                log.Timestamp >= today && log.Timestamp < tomorrow),
            filesDownloadedThisMonth = await downloads.CountAsync(log =>
                log.Timestamp >= monthStart && log.Timestamp < nextMonth),
            uploadsPerMonth = await BuildMonthlyActivitySeries("Upload", filter),
            downloadsPerMonth = await BuildMonthlyActivitySeries("Download", filter)
        };
    }

    private async Task<List<LabelCountDto>> BuildFileTypesReport(ReportFilter filter)
    {
        var files = await ApplyFileFilters(filter)
            .Select(f => f.File.OriginalFileName)
            .ToListAsync();

        var counts = FileTypeLabels.ToDictionary(label => label, _ => 0);

        foreach (var fileName in files)
        {
            var extension = Path.GetExtension(fileName)
                .TrimStart('.')
                .ToUpperInvariant();

            if (extension == "JPEG")
            {
                extension = "JPG";
            }

            if (counts.ContainsKey(extension))
            {
                counts[extension]++;
            }
        }

        return FileTypeLabels
            .Select(label => new LabelCountDto(label, counts[label]))
            .ToList();
    }

    private async Task<object> BuildEncryptionStatisticsReport(ReportFilter filter)
    {
        var files = ApplyFileFilters(filter);

        return new
        {
            encrypted = await files.CountAsync(f => f.File.IsEncrypted),
            notEncrypted = await files.CountAsync(f => !f.File.IsEncrypted),
            archived = await files.CountAsync(f => f.File.IsArchived)
        };
    }

    private async Task<List<LabelCountDto>> BuildActivitySummaryReport(ReportFilter filter)
    {
        var logs = ApplyActivityFilters(filter);

        var actions = new[]
        {
            new { Label = "Uploads", Pattern = "Upload" },
            new { Label = "Downloads", Pattern = "Download" },
            new { Label = "Encryptions", Pattern = "Encrypt" },
            new { Label = "Decryptions", Pattern = "Decrypt" },
            new { Label = "Archives", Pattern = "Archive" },
            new { Label = "Restores", Pattern = "Restore" },
            new { Label = "Permanent Deletes", Pattern = "Permanent Delete" },
            new { Label = "Shares", Pattern = "Share" }
        };

        var result = new List<LabelCountDto>();

        foreach (var action in actions)
        {
            result.Add(new LabelCountDto(
                action.Label,
                await logs.CountAsync(log => log.Action.Contains(action.Pattern))));
        }

        return result;
    }

    private async Task<List<TopUserDto>> BuildTopUsersReport(ReportFilter filter)
    {
        var logs = ApplyActivityFilters(filter)
            .Where(log => log.UserId != null);

        var rows = await logs
            .GroupBy(log => new
            {
                log.UserId,
                log.UserName,
                log.UserDepartment,
                log.UserRole
            })
            .Select(group => new
            {
                User = group.Key.UserName,
                Department = group.Key.UserDepartment,
                Role = group.Key.UserRole,
                ActivityCount = group.Count()
            })
            .OrderByDescending(item => item.ActivityCount)
            .ThenBy(item => item.User)
            .Take(10)
            .ToListAsync();

        return rows
            .Select(row => new TopUserDto(
                row.User,
                row.Department,
                row.Role,
                row.ActivityCount))
            .ToList();
    }

    private async Task<List<TopDepartmentDto>> BuildTopDepartmentsReport(ReportFilter filter)
    {
        var fileRows = await ApplyFileFilters(filter)
            .GroupBy(row => new { row.DepartmentId, row.DepartmentName })
            .Select(group => new
            {
                group.Key.DepartmentId,
                group.Key.DepartmentName,
                TotalFiles = group.Count()
            })
            .ToListAsync();

        var shareRows = await ApplyShareFilters(filter)
            .Where(row => !row.Share.IsRevoked)
            .GroupBy(row => new { row.DepartmentId, row.DepartmentName })
            .Select(group => new
            {
                group.Key.DepartmentId,
                group.Key.DepartmentName,
                TotalShares = group.Count()
            })
            .ToListAsync();

        return fileRows
            .Select(fileRow => new TopDepartmentDto(
                fileRow.DepartmentName,
                fileRow.TotalFiles,
                shareRows.FirstOrDefault(shareRow =>
                    shareRow.DepartmentId == fileRow.DepartmentId)?.TotalShares ?? 0))
            .Concat(shareRows
                .Where(shareRow => fileRows.All(fileRow =>
                    fileRow.DepartmentId != shareRow.DepartmentId))
                .Select(shareRow => new TopDepartmentDto(
                    shareRow.DepartmentName,
                    0,
                    shareRow.TotalShares)))
            .OrderByDescending(row => row.TotalFiles)
            .ThenByDescending(row => row.TotalShares)
            .ThenBy(row => row.Department)
            .ToList();
    }

    private async Task<List<SharedFileReportDto>> BuildSharedFilesReport(ReportFilter filter)
    {
        var rows = await ApplyShareFilters(filter)
            .GroupBy(row => new
            {
                row.Share.FileId,
                row.FileName,
                row.Owner,
                row.DepartmentName
            })
            .Select(group => new
            {
                Filename = group.Key.FileName,
                Owner = group.Key.Owner,
                Department = group.Key.DepartmentName,
                ShareCount = group.Count()
            })
            .OrderByDescending(row => row.ShareCount)
            .ThenBy(row => row.Filename)
            .Take(10)
            .ToListAsync();

        return rows
            .Select(row => new SharedFileReportDto(
                row.Filename,
                row.Owner,
                row.Department,
                row.ShareCount))
            .ToList();
    }

    private async Task<object> BuildSecurityEventsReport(ReportFilter filter)
    {
        var logs = ApplyActivityFilters(filter);
        var shares = ApplyShareFilters(filter);
        var today = DateTime.UtcNow.Date;

        return new
        {
            failedDownloads = await logs.CountAsync(log =>
                log.Action.Contains("Failed Download")),
            unauthorizedAccess = await logs.CountAsync(log =>
                log.Action.Contains("Unauthorized") ||
                log.Action.Contains("Forbidden")),
            expiredShares = await shares.CountAsync(row =>
                row.Share.ExpirationDate != null &&
                row.Share.ExpirationDate.Value.Date < today),
            revokedShares = await shares.CountAsync(row => row.Share.IsRevoked)
        };
    }

    private async Task<List<Dictionary<string, string>>> BuildExportRows(
        string reportName,
        ReportFilter filter)
    {
        var normalized = NormalizeReportName(reportName);
        var rows = new List<Dictionary<string, string>>();

        switch (normalized)
        {
            case "dashboard":
                var dashboard = await BuildDashboardReport(filter);
                foreach (var property in dashboard.GetType().GetProperties())
                {
                    if (property.Name.EndsWith("PerMonth", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    rows.Add(new Dictionary<string, string>
                    {
                        ["Metric"] = ToTitle(property.Name),
                        ["Value"] = property.GetValue(dashboard)?.ToString() ?? "0"
                    });
                }
                break;

            case "file-types":
                rows.AddRange((await BuildFileTypesReport(filter)).Select(item =>
                    new Dictionary<string, string>
                    {
                        ["File Type"] = item.Label,
                        ["Count"] = item.Count.ToString()
                    }));
                break;

            case "encryption-statistics":
                var encryption = await BuildEncryptionStatisticsReport(filter);
                foreach (var property in encryption.GetType().GetProperties())
                {
                    rows.Add(new Dictionary<string, string>
                    {
                        ["Status"] = ToTitle(property.Name),
                        ["Count"] = property.GetValue(encryption)?.ToString() ?? "0"
                    });
                }
                break;

            case "activity-summary":
                rows.AddRange((await BuildActivitySummaryReport(filter)).Select(item =>
                    new Dictionary<string, string>
                    {
                        ["Action"] = item.Label,
                        ["Count"] = item.Count.ToString()
                    }));
                break;

            case "top-users":
                rows.AddRange((await BuildTopUsersReport(filter)).Select(item =>
                    new Dictionary<string, string>
                    {
                        ["User"] = item.User,
                        ["Department"] = item.Department,
                        ["Role"] = item.Role,
                        ["Activity Count"] = item.ActivityCount.ToString()
                    }));
                break;

            case "top-departments":
                rows.AddRange((await BuildTopDepartmentsReport(filter)).Select(item =>
                    new Dictionary<string, string>
                    {
                        ["Department"] = item.Department,
                        ["Total Files"] = item.TotalFiles.ToString(),
                        ["Total Shares"] = item.TotalShares.ToString()
                    }));
                break;

            case "shared-files":
                rows.AddRange((await BuildSharedFilesReport(filter)).Select(item =>
                    new Dictionary<string, string>
                    {
                        ["Filename"] = item.Filename,
                        ["Owner"] = item.Owner,
                        ["Department"] = item.Department,
                        ["Share Count"] = item.ShareCount.ToString()
                    }));
                break;

            case "security-events":
                var security = await BuildSecurityEventsReport(filter);
                foreach (var property in security.GetType().GetProperties())
                {
                    rows.Add(new Dictionary<string, string>
                    {
                        ["Event"] = ToTitle(property.Name),
                        ["Count"] = property.GetValue(security)?.ToString() ?? "0"
                    });
                }
                break;
        }

        return rows;
    }

    private async Task<List<MonthlyCountDto>> BuildMonthlyActivitySeries(
        string actionPattern,
        ReportFilter filter)
    {
        var logs = await ApplyActivityFilters(filter)
            .Where(log => log.Action.Contains(actionPattern))
            .Select(log => log.Timestamp)
            .ToListAsync();

        return logs
            .GroupBy(timestamp => new { timestamp.Year, timestamp.Month })
            .Select(group => new MonthlyCountDto(
                $"{group.Key.Year}-{group.Key.Month:00}",
                group.Count()))
            .OrderBy(item => item.Month)
            .ToList();
    }

    private IQueryable<User> ApplyUserFilters(ReportFilter filter)
    {
        var query = _context.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .AsNoTracking()
            .AsQueryable();

        if (filter.DepartmentId > 0)
        {
            query = query.Where(u => u.DepartmentId == filter.DepartmentId);
        }

        if (filter.RoleId > 0)
        {
            query = query.Where(u => u.RoleId == filter.RoleId);
        }

        if (filter.DateFrom != null)
        {
            query = query.Where(u => u.CreatedAt >= filter.DateFrom.Value.Date);
        }

        if (filter.DateTo != null)
        {
            var exclusiveEnd = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(u => u.CreatedAt < exclusiveEnd);
        }

        return query;
    }

    private IQueryable<Department> ApplyDepartmentFilters(ReportFilter filter)
    {
        var query = _context.Departments
            .AsNoTracking()
            .AsQueryable();

        if (filter.DepartmentId > 0)
        {
            query = query.Where(d => d.Id == filter.DepartmentId);
        }

        return query;
    }

    private IQueryable<FileReportRow> ApplyFileFilters(ReportFilter filter)
    {
        var query =
            from file in _context.Files.AsNoTracking()
            join owner in _context.Users.AsNoTracking().Include(u => u.Role).Include(u => u.Department)
                on file.OwnerId equals owner.Id
            select new FileReportRow
            {
                File = file,
                Owner = owner.FullName,
                DepartmentId = owner.DepartmentId,
                DepartmentName = owner.Department.DepartmentName,
                RoleId = owner.RoleId,
                RoleName = owner.Role.RoleName
            };

        if (filter.DepartmentId > 0)
        {
            query = query.Where(row => row.DepartmentId == filter.DepartmentId);
        }

        if (filter.RoleId > 0)
        {
            query = query.Where(row => row.RoleId == filter.RoleId);
        }

        if (filter.DateFrom != null)
        {
            query = query.Where(row => row.File.UploadedAt >= filter.DateFrom.Value.Date);
        }

        if (filter.DateTo != null)
        {
            var exclusiveEnd = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(row => row.File.UploadedAt < exclusiveEnd);
        }

        return query;
    }

    private IQueryable<ActivityReportRow> ApplyActivityFilters(ReportFilter filter)
    {
        var query =
            from log in _context.ActivityLogs.AsNoTracking()
            join user in _context.Users.AsNoTracking().Include(u => u.Role).Include(u => u.Department)
                on log.UserId equals user.Id into userRows
            from user in userRows.DefaultIfEmpty()
            select new ActivityReportRow
            {
                Log = log,
                Action = log.Action,
                FileName = log.FileName,
                UserId = log.UserId,
                UserName = log.UserName,
                Timestamp = log.Timestamp,
                DepartmentId = user == null ? 0 : user.DepartmentId,
                UserDepartment = user == null ? "" : user.Department.DepartmentName,
                RoleId = user == null ? 0 : user.RoleId,
                UserRole = user == null ? "" : user.Role.RoleName
            };

        if (filter.DepartmentId > 0)
        {
            query = query.Where(row => row.DepartmentId == filter.DepartmentId);
        }

        if (filter.RoleId > 0)
        {
            query = query.Where(row => row.RoleId == filter.RoleId);
        }

        if (filter.DateFrom != null)
        {
            query = query.Where(row => row.Timestamp >= filter.DateFrom.Value.Date);
        }

        if (filter.DateTo != null)
        {
            var exclusiveEnd = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(row => row.Timestamp < exclusiveEnd);
        }

        return query;
    }

    private IQueryable<ShareReportRow> ApplyShareFilters(ReportFilter filter)
    {
        var query =
            from share in _context.FileShares.AsNoTracking()
            join file in _context.Files.AsNoTracking() on share.FileId equals file.Id
            join owner in _context.Users.AsNoTracking().Include(u => u.Role).Include(u => u.Department)
                on share.SharedByUserId equals owner.Id
            select new ShareReportRow
            {
                Share = share,
                FileName = file.OriginalFileName,
                Owner = owner.FullName,
                DepartmentId = owner.DepartmentId,
                DepartmentName = owner.Department.DepartmentName,
                RoleId = owner.RoleId,
                RoleName = owner.Role.RoleName
            };

        if (filter.DepartmentId > 0)
        {
            query = query.Where(row => row.DepartmentId == filter.DepartmentId);
        }

        if (filter.RoleId > 0)
        {
            query = query.Where(row => row.RoleId == filter.RoleId);
        }

        if (filter.DateFrom != null)
        {
            query = query.Where(row => row.Share.SharedDate >= filter.DateFrom.Value.Date);
        }

        if (filter.DateTo != null)
        {
            var exclusiveEnd = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(row => row.Share.SharedDate < exclusiveEnd);
        }

        return query;
    }

    private void AddReportLog(string action, string reportName)
    {
        _context.ActivityLogs.Add(new ActivityLog
        {
            Action = action,
            FileName = reportName,
            UserId = GetCurrentUserId(),
            UserName = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty
        });
    }

    private async Task<IActionResult> RunLoggedAsync(
        string endpointName,
        Func<Task<IActionResult>> action)
    {
        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("{EndpointName} endpoint entered.", endpointName);

        try
        {
            _logger.LogInformation("{EndpointName} database query started.", endpointName);
            var result = await action();
            _logger.LogInformation(
                "{EndpointName} completed in {ElapsedMilliseconds} ms.",
                endpointName,
                stopwatch.ElapsedMilliseconds);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "{EndpointName} failed after {ElapsedMilliseconds} ms.",
                endpointName,
                stopwatch.ElapsedMilliseconds);
            throw;
        }
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdClaim?.Value, out var userId) ? userId : null;
    }

    private static string NormalizeReportName(string reportName)
    {
        return reportName.Trim().ToLowerInvariant() switch
        {
            "filetypes" => "file-types",
            "encryptionstatistics" => "encryption-statistics",
            "activitysummary" => "activity-summary",
            "topusers" => "top-users",
            "topdepartments" => "top-departments",
            "sharedfiles" => "shared-files",
            "securityevents" => "security-events",
            var value => value
        };
    }

    private static string ToTitle(string value)
    {
        var builder = new StringBuilder();

        for (var i = 0; i < value.Length; i++)
        {
            if (i > 0 && char.IsUpper(value[i]) && !char.IsWhiteSpace(value[i - 1]))
            {
                builder.Append(' ');
            }

            builder.Append(i == 0 ? char.ToUpperInvariant(value[i]) : value[i]);
        }

        return builder.ToString();
    }

    private static byte[] BuildExcelCompatibleWorkbook(
        List<Dictionary<string, string>> rows,
        string reportName)
    {
        var headers = rows.SelectMany(row => row.Keys).Distinct().ToList();
        var html = new StringBuilder();

        html.Append("<html><head><meta charset=\"utf-8\"></head><body>");
        html.Append($"<h2>{HtmlEncode(ToTitle(reportName.Replace("-", " ")))}</h2>");
        html.Append("<table border=\"1\"><thead><tr>");

        foreach (var header in headers)
        {
            html.Append($"<th>{HtmlEncode(header)}</th>");
        }

        html.Append("</tr></thead><tbody>");

        foreach (var row in rows)
        {
            html.Append("<tr>");

            foreach (var header in headers)
            {
                row.TryGetValue(header, out var value);
                html.Append($"<td>{HtmlEncode(value ?? string.Empty)}</td>");
            }

            html.Append("</tr>");
        }

        html.Append("</tbody></table></body></html>");
        return Encoding.UTF8.GetBytes(html.ToString());
    }

    private static byte[] BuildPdf(List<Dictionary<string, string>> rows, string reportName)
    {
        var lines = new List<string>
        {
            ToTitle(reportName.Replace("-", " ")),
            $"Generated UTC: {DateTime.UtcNow:yyyy-MM-dd HH:mm}",
            ""
        };

        var headers = rows.SelectMany(row => row.Keys).Distinct().ToList();
        lines.Add(string.Join(" | ", headers));

        foreach (var row in rows)
        {
            lines.Add(string.Join(" | ", headers.Select(header =>
            {
                row.TryGetValue(header, out var value);
                return value ?? string.Empty;
            })));
        }

        var content = new StringBuilder();
        content.AppendLine("BT");
        content.AppendLine("/F1 10 Tf");
        content.AppendLine("40 760 Td");
        content.AppendLine("14 TL");

        foreach (var line in lines.Take(48))
        {
            content.AppendLine($"({PdfEncode(TrimForPdf(line))}) Tj");
            content.AppendLine("T*");
        }

        content.AppendLine("ET");

        var stream = Encoding.ASCII.GetBytes(content.ToString());
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {stream.Length} >>\nstream\n{content}endstream"
        };

        var pdf = new StringBuilder();
        var offsets = new List<int> { 0 };
        pdf.Append("%PDF-1.4\n");

        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(pdf.ToString()));
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xrefOffset = Encoding.ASCII.GetByteCount(pdf.ToString());
        pdf.Append($"xref\n0 {objects.Count + 1}\n");
        pdf.Append("0000000000 65535 f \n");

        foreach (var offset in offsets.Skip(1))
        {
            pdf.Append($"{offset:0000000000} 00000 n \n");
        }

        pdf.Append("trailer\n");
        pdf.Append($"<< /Size {objects.Count + 1} /Root 1 0 R >>\n");
        pdf.Append("startxref\n");
        pdf.Append($"{xrefOffset}\n");
        pdf.Append("%%EOF");

        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static string TrimForPdf(string value)
    {
        return value.Length <= 120 ? value : value[..117] + "...";
    }

    private static string PdfEncode(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("(", "\\(")
            .Replace(")", "\\)");
    }

    private static string HtmlEncode(string value)
    {
        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }
}

public class ReportFilter
{
    public DateTime? DateFrom { get; set; }

    public DateTime? DateTo { get; set; }

    public int DepartmentId { get; set; }

    public int RoleId { get; set; }
}

public record LabelCountDto(string Label, int Count);

public record MonthlyCountDto(string Month, int Count);

public record TopUserDto(string User, string Department, string Role, int ActivityCount);

public record TopDepartmentDto(string Department, int TotalFiles, int TotalShares);

public record SharedFileReportDto(string Filename, string Owner, string Department, int ShareCount);

public class FileReportRow
{
    public FileRecord File { get; set; } = null!;

    public string Owner { get; set; } = string.Empty;

    public int DepartmentId { get; set; }

    public string DepartmentName { get; set; } = string.Empty;

    public int RoleId { get; set; }

    public string RoleName { get; set; } = string.Empty;
}

public class ActivityReportRow
{
    public ActivityLog Log { get; set; } = null!;

    public string Action { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public int? UserId { get; set; }

    public string UserName { get; set; } = string.Empty;

    public DateTime Timestamp { get; set; }

    public int DepartmentId { get; set; }

    public string UserDepartment { get; set; } = string.Empty;

    public int RoleId { get; set; }

    public string UserRole { get; set; } = string.Empty;
}

public class ShareReportRow
{
    public SecureFileEncryption.API.Models.FileShare Share { get; set; } = null!;

    public string FileName { get; set; } = string.Empty;

    public string Owner { get; set; } = string.Empty;

    public int DepartmentId { get; set; }

    public string DepartmentName { get; set; } = string.Empty;

    public int RoleId { get; set; }

    public string RoleName { get; set; } = string.Empty;
}
