using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.DTOs;
using SecureFileEncryption.API.Models;
using SecureFileEncryption.API.Services;
using System.Security.Claims;

namespace SecureFileEncryption.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private const int MaxFailedLoginAttempts = 5;
    private const int LockoutMinutes = 15;

    private readonly ApplicationDbContext _context;
    private readonly PasswordService _passwordService;
    private readonly PasswordPolicyService _passwordPolicyService;
    private readonly JwtService _jwtService;

    public AuthController(
        ApplicationDbContext context,
        PasswordService passwordService,
        PasswordPolicyService passwordPolicyService,
        JwtService jwtService)
    {
        _context = context;
        _passwordService = passwordService;
        _passwordPolicyService = passwordPolicyService;
        _jwtService = jwtService;
    }

    [Authorize(Roles = "Administrator")]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var passwordError = _passwordPolicyService.ValidatePassword(dto.Password);

        if (passwordError != null)
        {
            return BadRequest(passwordError);
        }

        if (dto.DepartmentId <= 0)
        {
            return BadRequest("Department is required");
        }

        if (await _context.Users.AnyAsync(u => u.Email == dto.Email))
        {
            return BadRequest("Username already exists");
        }

        var roleId = dto.RoleId > 0 ? dto.RoleId : 2;
        var selectedRole = await _context.Roles.FindAsync(roleId);
        var selectedDepartment = await _context.Departments.FindAsync(dto.DepartmentId);

        if (selectedRole == null)
        {
            return BadRequest("Invalid role");
        }

        if (selectedDepartment == null)
        {
            return BadRequest("Invalid department");
        }

        if (selectedRole.RoleName == "Administrator")
        {
            return BadRequest("Creating Administrator accounts is not allowed.");
        }

        if (selectedRole.RoleName != "Employee" && selectedRole.RoleName != "Auditor")
        {
            return BadRequest("Only Employee and Auditor roles can be assigned.");
        }

        var passwordHash = _passwordService.HashPassword(dto.Password);
        var user = new User
        {
            FullName = dto.FullName,
            Email = dto.Email,
            PasswordHash = passwordHash,
            RoleId = selectedRole.Id,
            DepartmentId = selectedDepartment.Id,
            IsActive = true,
            PasswordChangedAt = DateTime.UtcNow
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        _context.PasswordHistories.Add(new PasswordHistory
        {
            UserId = user.Id,
            PasswordHash = passwordHash
        });
        await _context.SaveChangesAsync();

        return Ok(new { Message = "User Registered Successfully" });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var now = DateTime.UtcNow;
        var user = await _context.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Email == dto.Email);

        if (user == null)
        {
            return Unauthorized("Invalid username or password.");
        }

        if (!user.IsActive)
        {
            return Unauthorized("Your account has been disabled.");
        }

        if (user.LockoutEnd != null && user.LockoutEnd > now)
        {
            return Unauthorized($"Your account is temporarily locked until {user.LockoutEnd.Value:yyyy-MM-dd HH:mm:ss} UTC.");
        }

        if (user.LockoutEnd != null)
        {
            user.LockoutEnd = null;
            user.FailedLoginAttempts = 0;
            await _context.SaveChangesAsync();
        }

        var valid = _passwordService.VerifyPassword(dto.Password, user.PasswordHash);

        if (!valid)
        {
            user.FailedLoginAttempts++;
            await _context.SaveChangesAsync();

            if (user.FailedLoginAttempts >= MaxFailedLoginAttempts)
            {
                user.LockoutEnd = DateTime.UtcNow.AddMinutes(LockoutMinutes);
                await _context.SaveChangesAsync();

                AddActivityLog("Account Locked", user.Email, user.Id, user.FullName);
                AddSecurityAlert("Account Lockout", $"{user.Email} was locked after 5 failed attempts.", "High", user);
                await TrySaveAuditAsync();

                return Unauthorized("Too many failed login attempts. Your account has been locked for 15 minutes.");
            }

            AddActivityLog("Failed Login", user.Email, user.Id, user.FullName);
            AddSecurityAlert("Failed Login", $"Failed login attempt for {user.Email}", "Medium", user);
            await TrySaveAuditAsync();

            return Unauthorized("Invalid username or password.");
        }

        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.OtpCode = null;
        user.OtpExpiresAt = null;
        user.OtpGeneratedAt = null;

        var session = new UserSession
        {
            UserId = user.Id,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
            Browser = Request.Headers.UserAgent.ToString(),
            Device = GetDevice(Request.Headers.UserAgent.ToString())
        };

        _context.Sessions.Add(session);
        AddActivityLog("Login", user.Email, user.Id, user.FullName);
        AddActivityLog("Session Created", user.Email, user.Id, user.FullName);
        AddSecurityAlert("New Login", $"{user.FullName} signed in.", "Low", user);
        await _context.SaveChangesAsync();

        var token = _jwtService.GenerateToken(user, session.Id);
        var passwordExpiresAt = user.PasswordChangedAt.AddDays(90);

        return Ok(new
        {
            token,
            mustChangePassword = user.MustChangePassword || passwordExpiresAt <= DateTime.UtcNow,
            passwordExpiresAt,
            passwordExpiresSoon = passwordExpiresAt <= DateTime.UtcNow.AddDays(7)
        });
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest dto)
    {
        var userId = GetCurrentUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var user = await _context.Users.FindAsync(userId.Value);

        if (user == null)
        {
            return NotFound("User not found.");
        }

        if (!_passwordService.VerifyPassword(dto.CurrentPassword, user.PasswordHash))
        {
            return BadRequest("Current password is incorrect.");
        }

        var passwordError = _passwordPolicyService.ValidatePassword(dto.NewPassword);

        if (passwordError != null)
        {
            return BadRequest(passwordError);
        }

        if (await _passwordPolicyService.WasRecentlyUsedAsync(_context, user.Id, dto.NewPassword))
        {
            return BadRequest("You cannot reuse one of your last 5 passwords.");
        }

        var newHash = _passwordService.HashPassword(dto.NewPassword);
        user.PasswordHash = newHash;
        user.PasswordChangedAt = DateTime.UtcNow;
        user.MustChangePassword = false;

        _context.PasswordHistories.Add(new PasswordHistory
        {
            UserId = user.Id,
            PasswordHash = newHash
        });

        AddActivityLog("Password Changed", user.Email, user.Id, user.FullName);
        AddSecurityAlert("Password Change", $"{user.Email} changed their password.", "Medium", user);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Password changed successfully." });
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var session = await GetCurrentSessionAsync();

        if (session != null)
        {
            session.IsActive = false;
            session.LogoutTime = DateTime.UtcNow;
            AddActivityLog("Session Ended", session.User.Email, session.UserId, session.User.FullName);
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "Logged out successfully." });
    }

    [Authorize]
    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions()
    {
        var userId = GetCurrentUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var sessions = await _context.Sessions
            .Where(session => session.UserId == userId.Value)
            .OrderByDescending(session => session.LastActivity)
            .Select(session => new
            {
                session.Id,
                session.LoginTime,
                session.LogoutTime,
                session.IpAddress,
                session.Browser,
                session.Device,
                session.LastActivity,
                session.IsActive
            })
            .ToListAsync();

        return Ok(sessions);
    }

    [Authorize]
    [HttpPost("sessions/{sessionId}/terminate")]
    public async Task<IActionResult> TerminateSession(int sessionId)
    {
        var userId = GetCurrentUserId();

        if (userId == null)
        {
            return Unauthorized();
        }

        var session = await _context.Sessions
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId.Value);

        if (session == null)
        {
            return NotFound("Session not found.");
        }

        session.IsActive = false;
        session.LogoutTime = DateTime.UtcNow;
        AddActivityLog("Session Ended", session.User.Email, session.UserId, session.User.FullName);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Session terminated." });
    }

    [Authorize(Roles = "Administrator")]
    [HttpGet("registration-options")]
    public async Task<IActionResult> GetRegistrationOptions()
    {
        var roles = await _context.Roles
            .Where(r => r.RoleName != "Administrator")
            .OrderBy(r => r.RoleName)
            .Select(r => new { r.Id, r.RoleName })
            .ToListAsync();

        var departments = await _context.Departments
            .OrderBy(d => d.DepartmentName)
            .Select(d => new { d.Id, d.DepartmentName })
            .ToListAsync();

        return Ok(new { roles, departments });
    }

    private async Task TrySaveAuditAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
        }
        catch
        {
            // Authentication state was already saved; audit failures should not change the login result.
        }
    }

    private async Task<bool> HasAdministratorAsync()
    {
        return await _context.Users
            .Include(u => u.Role)
            .AnyAsync(u => u.Role.RoleName == "Administrator");
    }

    private async Task<UserSession?> GetCurrentSessionAsync()
    {
        var sessionIdClaim = User.FindFirst("SessionId")?.Value;

        if (!int.TryParse(sessionIdClaim, out var sessionId))
        {
            return null;
        }

        return await _context.Sessions
            .Include(session => session.User)
            .FirstOrDefaultAsync(session => session.Id == sessionId);
    }

    private int? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdClaim?.Value, out var userId) ? userId : null;
    }

    private string GetDevice(string userAgent)
    {
        return userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
            ? "Mobile"
            : "Desktop";
    }

    private void AddActivityLog(string action, string target, int? userId, string userName)
    {
        _context.ActivityLogs.Add(new ActivityLog
        {
            Action = action,
            FileName = target,
            UserId = userId,
            UserName = userName
        });
    }

    private void AddSecurityAlert(string type, string message, string severity, User user)
    {
        _context.SecurityAlerts.Add(new SecurityAlert
        {
            AlertType = type,
            Message = message,
            Severity = severity,
            UserId = user.Id,
            UserName = user.FullName,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty
        });
    }
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;

    public string NewPassword { get; set; } = string.Empty;
}
