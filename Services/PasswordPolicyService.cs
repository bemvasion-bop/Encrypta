using SecureFileEncryption.API.Data;
using Microsoft.EntityFrameworkCore;

namespace SecureFileEncryption.API.Services;

public class PasswordPolicyService
{
    private readonly PasswordService _passwordService;

    public PasswordPolicyService(PasswordService passwordService)
    {
        _passwordService = passwordService;
    }

    public string? ValidatePassword(string password)
    {
        if (password.Length < 12)
        {
            return "Password must be at least 12 characters.";
        }

        if (!password.Any(char.IsUpper))
        {
            return "Password must include an uppercase letter.";
        }

        if (!password.Any(char.IsLower))
        {
            return "Password must include a lowercase letter.";
        }

        if (!password.Any(char.IsDigit))
        {
            return "Password must include a number.";
        }

        if (!password.Any(ch => !char.IsLetterOrDigit(ch)))
        {
            return "Password must include a special character.";
        }

        return null;
    }

    public async Task<bool> WasRecentlyUsedAsync(
        ApplicationDbContext context,
        int userId,
        string password)
    {
        var recentHashes = await context.PasswordHistories
            .Where(history => history.UserId == userId)
            .OrderByDescending(history => history.CreatedAt)
            .Take(5)
            .Select(history => history.PasswordHash)
            .ToListAsync();

        return recentHashes.Any(hash => _passwordService.VerifyPassword(password, hash));
    }
}
