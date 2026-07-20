using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Models;
using System.Security.Claims;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator")]
public class DepartmentsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public DepartmentsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetDepartments()
    {
        var departments = await _context.Departments
            .AsNoTracking()
            .OrderBy(d => d.DepartmentName)
            .Select(d => new
            {
                d.Id,
                d.DepartmentName,
                TotalEmployees = d.Users.Count
            })
            .ToListAsync();

        return Ok(departments);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetDepartment(int id)
    {
        var department = await _context.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id);

        if (department == null)
        {
            return NotFound("Department not found");
        }

        var allowedDepartmentIds = await _context.DepartmentSharingPolicies
            .AsNoTracking()
            .Where(dsp => dsp.SourceDepartmentId == id)
            .Select(dsp => dsp.TargetDepartmentId)
            .ToListAsync();

        return Ok(new
        {
            department.Id,
            department.DepartmentName,
            AllowedDepartmentIds = allowedDepartmentIds
        });
    }

    [HttpGet("{id}/employees")]
    public async Task<IActionResult> GetDepartmentEmployees(int id)
    {
        var department = await _context.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id);

        if (department == null)
        {
            return NotFound("Department not found");
        }

        var employees = await _context.Users
            .AsNoTracking()
            .Where(u => u.DepartmentId == id)
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                Role = u.Role.RoleName,
                u.IsActive,
                u.CreatedAt
            })
            .ToListAsync();

        return Ok(new
        {
            departmentName = department.DepartmentName,
            totalEmployees = employees.Count,
            employees
        });
    }

    [HttpPost]
    public async Task<IActionResult> CreateDepartment(DepartmentRequest dto)
    {
        if (await _context.Departments.AnyAsync(d => d.DepartmentName == dto.DepartmentName))
        {
            return BadRequest("Department already exists");
        }

        var department = new Department
        {
            DepartmentName = dto.DepartmentName
        };

        _context.Departments.Add(department);
        AddAdminLog("Create Department", department.DepartmentName);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Department created successfully" });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateDepartment(int id, UpdateDepartmentRequest dto)
    {
        var department = await _context.Departments.FindAsync(id);

        if (department == null)
        {
            return NotFound("Department not found");
        }

        if (await _context.Departments.AnyAsync(d =>
            d.DepartmentName == dto.DepartmentName &&
            d.Id != id))
        {
            return BadRequest("Department already exists");
        }

        department.DepartmentName = dto.DepartmentName;

        // Update sharing policies
        var existingPolicies = await _context.DepartmentSharingPolicies
            .Where(dsp => dsp.SourceDepartmentId == id)
            .ToListAsync();

        _context.DepartmentSharingPolicies.RemoveRange(existingPolicies);

        if (dto.AllowedDepartmentIds != null && dto.AllowedDepartmentIds.Any())
        {
            var newPolicies = dto.AllowedDepartmentIds
                .Select(targetId => new DepartmentSharingPolicy
                {
                    SourceDepartmentId = id,
                    TargetDepartmentId = targetId
                })
                .ToList();

            _context.DepartmentSharingPolicies.AddRange(newPolicies);
        }

        AddAdminLog("Update Department", department.DepartmentName);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Department updated successfully" });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteDepartment(int id)
    {
        var department = await _context.Departments
            .FirstOrDefaultAsync(d => d.Id == id);

        if (department == null)
        {
            return NotFound("Department not found");
        }

        if (await _context.Users.AsNoTracking().AnyAsync(user => user.DepartmentId == id))
        {
            return BadRequest("Department has assigned users");
        }

        AddAdminLog("Delete Department", department.DepartmentName);
        _context.Departments.Remove(department);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Department deleted successfully" });
    }

    private void AddAdminLog(string action, string target)
    {
        _context.ActivityLogs.Add(new ActivityLog
        {
            Action = action,
            FileName = target,
            UserId = GetCurrentUserId(),
            UserName = User.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty
        });
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        return int.TryParse(userIdClaim?.Value, out var userId)
            ? userId
            : null;
    }
}

public class DepartmentRequest
{
    public string DepartmentName { get; set; } = string.Empty;
}

public class UpdateDepartmentRequest
{
    public string DepartmentName { get; set; } = string.Empty;

    public List<int>? AllowedDepartmentIds { get; set; }
}
