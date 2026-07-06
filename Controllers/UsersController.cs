using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Models;
using SecureFileEncryption.API.Services;
using System.Security.Claims;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Administrator")]
public class UsersController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly PasswordService _passwordService;
    private readonly PasswordPolicyService _passwordPolicyService;

    public UsersController(
        ApplicationDbContext context,
        PasswordService passwordService,
        PasswordPolicyService passwordPolicyService)
    {
        _context = context;
        _passwordService = passwordService;
        _passwordPolicyService = passwordPolicyService;
    }

    [HttpGet]
    public async Task<IActionResult> GetUsers(
        int pageNumber = 1,
        int pageSize = 10,
        string searchTerm = "",
        int roleId = 0,
        int departmentId = 0)
    {
        var query = _context.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query = query.Where(u =>
                u.FullName.Contains(searchTerm) ||
                u.Email.Contains(searchTerm));
        }

        if (roleId > 0)
        {
            query = query.Where(u => u.RoleId == roleId);
        }

        if (departmentId > 0)
        {
            query = query.Where(u => u.DepartmentId == departmentId);
        }

        var totalUsers = await query.CountAsync();

        var users = await query
            .OrderBy(u => u.FullName)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.RoleId,
                RoleName = u.Role.RoleName,
                u.DepartmentId,
                DepartmentName = u.Department.DepartmentName,
                u.IsActive,
                u.CreatedAt
            })
            .ToListAsync();

        return Ok(new
        {
            totalUsers,
            pageNumber,
            pageSize,
            totalPages = (int)Math.Ceiling(totalUsers / (double)pageSize),
            users
        });
    }

    [HttpPost]
    public async Task<IActionResult> CreateUser(UserRequest dto)
    {
        if (await _context.Users.AnyAsync(u => u.Email == dto.Email))
        {
            return BadRequest("Username already exists");
        }

        var passwordError = _passwordPolicyService.ValidatePassword(dto.Password);

        if (passwordError != null)
        {
            return BadRequest(passwordError);
        }

        var validationResult = await ValidateRoleAndDepartment(dto.RoleId, dto.DepartmentId);

        if (validationResult != null)
        {
            return validationResult;
        }

        var passwordHash = _passwordService.HashPassword(dto.Password);
        var user = new User
        {
            FullName = dto.FullName,
            Email = dto.Email,
            PasswordHash = passwordHash,
            RoleId = dto.RoleId,
            DepartmentId = dto.DepartmentId,
            IsActive = true
        };

        _context.Users.Add(user);
        AddAdminLog("Create User", user.Email);
        await _context.SaveChangesAsync();

        _context.PasswordHistories.Add(new PasswordHistory
        {
            UserId = user.Id,
            PasswordHash = passwordHash
        });
        await _context.SaveChangesAsync();

        return Ok(new { Message = "User created successfully" });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUser(int id, UpdateUserRequest dto)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound("User not found");
        }

        if (IsAdministratorUser(user))
        {
            return BadRequest("Administrator account cannot be modified.");
        }

        if (await _context.Users.AnyAsync(u => u.Email == dto.Email && u.Id != id))
        {
            return BadRequest("Username already exists");
        }

        var validationResult = await ValidateRoleAndDepartment(dto.RoleId, dto.DepartmentId);

        if (validationResult != null)
        {
            return validationResult;
        }

        user.FullName = dto.FullName;
        user.Email = dto.Email;
        user.RoleId = dto.RoleId;
        user.DepartmentId = dto.DepartmentId;
        user.IsActive = dto.IsActive;

        AddAdminLog("Update User", user.Email);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "User updated successfully" });
    }

    [HttpPost("{id}/disable")]
    public async Task<IActionResult> DisableUser(int id)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound("User not found");
        }

        if (IsAdministratorUser(user))
        {
            return BadRequest("Administrator account cannot be deactivated.");
        }

        user.IsActive = false;
        AddAdminLog("Disable User", user.Email);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "User disabled successfully" });
    }

    [HttpPost("{id}/enable")]
    public async Task<IActionResult> EnableUser(int id)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound("User not found");
        }

        if (IsAdministratorUser(user))
        {
            return BadRequest("Administrator account cannot be modified.");
        }

        user.IsActive = true;
        AddAdminLog("Enable User", user.Email);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "User enabled successfully" });
    }

    [HttpPost("{id}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest dto)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound("User not found");
        }

        if (IsAdministratorUser(user))
        {
            return BadRequest("Administrator account password cannot be reset here.");
        }

        var passwordError = _passwordPolicyService.ValidatePassword(dto.Password);

        if (passwordError != null)
        {
            return BadRequest(passwordError);
        }

        if (await _passwordPolicyService.WasRecentlyUsedAsync(_context, user.Id, dto.Password))
        {
            return BadRequest("You cannot reuse one of the user's last 5 passwords.");
        }

        var newHash = _passwordService.HashPassword(dto.Password);
        user.PasswordHash = newHash;
        user.PasswordChangedAt = DateTime.UtcNow;
        user.MustChangePassword = true;
        _context.PasswordHistories.Add(new PasswordHistory
        {
            UserId = user.Id,
            PasswordHash = newHash
        });
        AddAdminLog("Reset Password", user.Email);
        await _context.SaveChangesAsync();

        return Ok(new { Message = "Password reset successfully" });
    }

    private async Task<IActionResult?> ValidateRoleAndDepartment(int roleId, int departmentId)
    {
        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Id == roleId);

        if (role == null)
        {
            return BadRequest("Invalid role");
        }

        if (role.RoleName == "Administrator")
        {
            return BadRequest("Creating Administrator accounts is not allowed.");
        }

        if (role.RoleName != "Employee" && role.RoleName != "Auditor")
        {
            return BadRequest("Only Employee and Auditor roles can be assigned.");
        }

        if (!await _context.Departments.AnyAsync(d => d.Id == departmentId))
        {
            return BadRequest("Invalid department");
        }

        return null;
    }

    private static bool IsAdministratorUser(User user)
    {
        return user.Role?.RoleName == "Administrator";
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

public class UserRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public int DepartmentId { get; set; }
}

public class UpdateUserRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public int DepartmentId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ResetPasswordRequest
{
    public string Password { get; set; } = string.Empty;
}
