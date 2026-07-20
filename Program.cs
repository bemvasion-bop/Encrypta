using Microsoft.EntityFrameworkCore;
using SecureFileEncryption.API.Data;
using SecureFileEncryption.API.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using DotNetEnv;
using SecureFileEncryption.API.Models;


var builder = WebApplication.CreateBuilder(args);

// Load .env for local development (optional)
try
{
    Env.Load();
}
catch
{
    // Ignore if .env does not exist
}

// Load Secrets/connection.json if it exists
builder.Configuration
    .AddJsonFile(
        Path.Combine("Secrets", "connection.json"),
        optional: true,
        reloadOnChange: false);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<PasswordService>();
builder.Services.AddScoped<PasswordPolicyService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<EncryptionService>();
builder.Services.AddScoped<EmailService>();
builder.Services.AddScoped<FileIntegrityService>();
builder.Services.AddAuthentication(options =>

{
    options.DefaultAuthenticateScheme = 
        JwtBearerDefaults.AuthenticationScheme;

    options.DefaultChallengeScheme = 
        JwtBearerDefaults.AuthenticationScheme;

})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = 
        new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = 
                builder.Configuration["Jwt:Issuer"],

            ValidAudience = 
                builder.Configuration["Jwt:Audience"],

            IssuerSigningKey = 
                new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(
                        builder.Configuration["Jwt:Key"]!))
        };
});


builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReact",
        policy =>
        {
            if (builder.Environment.IsDevelopment())
            {
                // Development: Allow localhost:5173
                policy.WithOrigins("http://localhost:5173")
                      .AllowAnyHeader()
                      .AllowAnyMethod();
            }
            else
            {
                // Production: Allow same-origin requests
                policy.AllowAnyOrigin()
                      .AllowAnyHeader()
                      .AllowAnyMethod();
            }
        });
});

var app = builder.Build();

// Ensure Uploads folder exists
var uploadsPath = Path.Combine(app.Environment.ContentRootPath, "Uploads");
if (!Directory.Exists(uploadsPath))
{
    Directory.CreateDirectory(uploadsPath);
}

//await EnsureDefaultAdministratorAsync(app.Services);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// Serve static files from wwwroot
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("AllowReact");
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var sessionIdClaim = context.User.FindFirst("SessionId")?.Value;

        if (int.TryParse(sessionIdClaim, out var sessionId))
        {
            using var scope = context.RequestServices.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            
            // Use AsNoTracking for read-only session validation
            var session = await dbContext.Sessions
                .AsNoTracking()
                .Where(s => s.Id == sessionId)
                .Select(s => new
                {
                    s.Id,
                    s.IsActive,
                    s.LastActivity
                })
                .FirstOrDefaultAsync();

            if (session == null || !session.IsActive)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Session is no longer active.");
                return;
            }

            // Only update LastActivity if more than 1 minute has passed
            if (session.LastActivity <= DateTime.UtcNow.AddMinutes(-1))
            {
                await dbContext.Sessions
                    .Where(s => s.Id == sessionId)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(s => s.LastActivity, DateTime.UtcNow));
            }
        }
    }

    await next();
});
app.UseAuthorization();

app.MapControllers();

// SPA fallback - serve index.html for non-API routes
app.MapFallbackToFile("index.html");

app.Run();

static async Task EnsureDefaultAdministratorAsync(IServiceProvider services)
{
    const string defaultAdminUsername = "admin";
    const string defaultAdminPassword = "Admin@123456";

    using var scope = services.CreateScope();
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var passwordService = scope.ServiceProvider.GetRequiredService<PasswordService>();

    var administratorRole = await EnsureRoleAsync(context, "Administrator");
    var employeeRole = await EnsureRoleAsync(context, "Employee");
    await EnsureRoleAsync(context, "Auditor");

    var defaultDepartment = await context.Departments
        .FirstOrDefaultAsync(department => department.DepartmentName == "Information Technology");

    if (defaultDepartment == null)
    {
        defaultDepartment = new Department { DepartmentName = "Information Technology" };
        context.Departments.Add(defaultDepartment);
        await context.SaveChangesAsync();
    }

    var adminUsers = await context.Users
        .Include(user => user.Role)
        .Where(user => user.Role.RoleName == "Administrator")
        .OrderBy(user => user.Id)
        .ToListAsync();

    var existingDefaultAdmin = await context.Users
        .FirstOrDefaultAsync(user => user.Email == defaultAdminUsername);

    var administrator = existingDefaultAdmin ?? adminUsers.FirstOrDefault();
    var passwordHash = passwordService.HashPassword(defaultAdminPassword);

    if (administrator == null)
    {
        administrator = new User();
        context.Users.Add(administrator);
    }

    administrator.FullName = "Administrator";
    administrator.Email = defaultAdminUsername;
    administrator.PasswordHash = passwordHash;
    administrator.RoleId = administratorRole.Id;
    administrator.DepartmentId = defaultDepartment.Id;
    administrator.IsActive = true;
    administrator.FailedLoginAttempts = 0;
    administrator.LockoutEnd = null;
    administrator.MustChangePassword = false;
    administrator.PasswordChangedAt = DateTime.UtcNow;
    administrator.OtpCode = null;
    administrator.OtpExpiresAt = null;
    administrator.OtpGeneratedAt = null;

    foreach (var extraAdministrator in adminUsers.Where(user => user.Id != administrator.Id))
    {
        extraAdministrator.RoleId = employeeRole.Id;
    }

    await context.SaveChangesAsync();

    if (!await context.PasswordHistories.AnyAsync(history =>
            history.UserId == administrator.Id &&
            history.PasswordHash == passwordHash))
    {
        context.PasswordHistories.Add(new PasswordHistory
        {
            UserId = administrator.Id,
            PasswordHash = passwordHash
        });
    }

    await context.SaveChangesAsync();
}

static async Task<Role> EnsureRoleAsync(ApplicationDbContext context, string roleName)
{
    var role = await context.Roles.FirstOrDefaultAsync(r => r.RoleName == roleName);

    if (role != null)
    {
        return role;
    }

    role = new Role { RoleName = roleName };
    context.Roles.Add(role);
    await context.SaveChangesAsync();

    return role;
}
