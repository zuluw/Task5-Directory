using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Task5.Data;
using Task5.Models.Domain;
using Task5.Models.Responses;

namespace Task5.Services;

public class UserService
{
    private const int MinimumPasswordLength = 1;

    private const int ActivityWindowDays = 7;

    private const string IsoDateFormat = "yyyy-MM-dd";

    private readonly ApplicationDbContext _databaseContext;

    private readonly UserManager<ApplicationUser> _userManager;

    private readonly SignInManager<ApplicationUser> _signInManager;

    private readonly EmailService _emailService;

    private readonly ILogger<UserService> _logger;

    public UserService(
        ApplicationDbContext databaseContext,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        EmailService emailService,
        ILogger<UserService> logger)
    {
        _databaseContext = databaseContext;
        _userManager = userManager;
        _signInManager = signInManager;
        _emailService = emailService;
        _logger = logger;
    }

    public async Task<(bool Succeeded, AuthResponse? Response, string Error, bool IsConflict)> RegisterAsync(
        string? rawFullName,
        string? rawEmail,
        string? password,
        string baseUrl)
    {
        string fullName = (rawFullName ?? string.Empty).Trim();
        string email = (rawEmail ?? string.Empty).Trim();
        string validationError = ValidateRegistrationInput(fullName, email, password);
        if (!string.IsNullOrEmpty(validationError))
        {
            return (false, null, validationError, false);
        }
        var user = new ApplicationUser
        {
            UserName = Guid.NewGuid().ToString("N"),
            Email = email,
            FullName = fullName,
            Status = UserStatus.Unverified,
            EmailConfirmed = false,
            RegisteredAt = DateTime.UtcNow
        };
        try
        {
            var identityResult = await _userManager.CreateAsync(user, password!);
            if (!identityResult.Succeeded)
            {
                string error = string.Join(" ", identityResult.Errors.Select(item => item.Description));
                return (false, null, error, false);
            }
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            _logger.LogInformation("Duplicate registration attempt rejected by database unique index for {Email}.", email);
            return (false, null, "An account with this email already exists.", true);
        }
        await RecordActivityAsync(user.Id, ActivityActionType.Register);
        string verificationUrl = await BuildVerificationUrlAsync(user, baseUrl);
        _emailService.QueueConfirmationEmail(email, fullName, verificationUrl);
        var response = new AuthResponse(
            "Account created. A confirmation link has been sent. You can also sign in right away.",
            verificationUrl);
        return (true, response, string.Empty, false);
    }

    public async Task<(bool Succeeded, string Error)> LoginAsync(string? rawEmail, string? password)
    {
        string email = (rawEmail ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            return (false, "Email and password are required.");
        }
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return (false, "Invalid email or password.");
        }
        if (user.Status == UserStatus.Blocked)
        {
            return (false, "Your account is blocked.");
        }
        var signInResult = await _signInManager.PasswordSignInAsync(user, password, isPersistent: false, lockoutOnFailure: false);
        if (!signInResult.Succeeded)
        {
            return (false, "Invalid email or password.");
        }
        user.LastLoginAt = DateTime.UtcNow;
        AddActivityEvent(user.Id, ActivityActionType.Login);
        await _databaseContext.SaveChangesAsync();
        return (true, string.Empty);
    }

    public async Task LogoutAsync()
    {
        await _signInManager.SignOutAsync();
    }

    public async Task<(bool Succeeded, string Message)> VerifyEmailAsync(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            return (false, "Invalid confirmation link.");
        }
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return (false, "Account does not exist.");
        }
        var confirmResult = await _userManager.ConfirmEmailAsync(user, token);
        if (!confirmResult.Succeeded)
        {
            return (false, "Confirmation link is invalid or expired.");
        }
        if (user.Status == UserStatus.Unverified)
        {
            user.Status = UserStatus.Active;
        }
        AddActivityEvent(user.Id, ActivityActionType.VerifyEmail);
        await _databaseContext.SaveChangesAsync();
        return (true, "Email verified.");
    }

    public async Task<ForgotPasswordResponse> RequestPasswordResetAsync(string? rawEmail, string baseUrl)
    {
        const string genericMessage = "If an active account exists for this email, a reset link has been generated.";
        string email = (rawEmail ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(email) || !email.Contains('@'))
        {
            return new ForgotPasswordResponse(genericMessage, null);
        }
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || user.Status == UserStatus.Blocked)
        {
            return new ForgotPasswordResponse(genericMessage, null);
        }
        string resetUrl = await BuildPasswordResetUrlAsync(user, baseUrl);
        _emailService.QueuePasswordResetEmail(email, user.FullName, resetUrl);
        return new ForgotPasswordResponse(genericMessage, resetUrl);
    }

    public async Task<(bool Succeeded, string Message)> ResetPasswordAsync(
        string? userId,
        string? token,
        string? newPassword)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            return (false, "Invalid password reset link.");
        }
        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < MinimumPasswordLength)
        {
            return (false, "Password cannot be empty.");
        }
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return (false, "Account does not exist.");
        }
        if (user.Status == UserStatus.Blocked)
        {
            return (false, "Your account is blocked.");
        }
        var resetResult = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (!resetResult.Succeeded)
        {
            string error = string.Join(" ", resetResult.Errors.Select(item => item.Description));
            return (false, error);
        }
        await RecordActivityAsync(user.Id, ActivityActionType.PasswordReset);
        return (true, "Password updated. You can sign in now.");
    }

    public async Task<List<UserSummaryResponse>> GetUsersAsync(string? sortBy, string? sortDirection)
    {
        IQueryable<ApplicationUser> query = _databaseContext.Users.AsNoTracking();
        query = ApplySorting(query, sortBy, sortDirection);
        var users = await query.ToListAsync();
        var activityLookup = await LoadDailyActivityLookupAsync();
        return users
            .Select(user => new UserSummaryResponse(
                user.Id,
                user.FullName,
                user.Email ?? string.Empty,
                user.Status.ToString(),
                user.RegisteredAt,
                user.LastLoginAt,
                BuildDailySeriesForUser(user.Id, activityLookup)))
            .ToList();
    }

    public async Task<CurrentUserResponse?> GetCurrentUserAsync(string userId)
    {
        var user = await _databaseContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(record => record.Id == userId);
        if (user is null)
        {
            return null;
        }
        return new CurrentUserResponse(user.Id, user.FullName, user.Email ?? string.Empty, user.Status.ToString());
    }

    public async Task<int> BlockUsersAsync(IEnumerable<string> userIds, string actorUserId)
    {
        var targetIds = NormalizeUserIds(userIds);
        if (targetIds.Count == 0)
        {
            return 0;
        }
        var users = await _databaseContext.Users
            .Where(user => targetIds.Contains(user.Id))
            .ToListAsync();
        foreach (var user in users)
        {
            user.Status = UserStatus.Blocked;
        }
        AddActivityEventIfValid(actorUserId, ActivityActionType.AdminAction);
        await _databaseContext.SaveChangesAsync();
        return users.Count;
    }

    public async Task<int> UnblockUsersAsync(IEnumerable<string> userIds, string actorUserId)
    {
        var targetIds = NormalizeUserIds(userIds);
        if (targetIds.Count == 0)
        {
            return 0;
        }
        var users = await _databaseContext.Users
            .Where(user => targetIds.Contains(user.Id))
            .ToListAsync();
        foreach (var user in users)
        {
            user.Status = user.EmailConfirmed ? UserStatus.Active : UserStatus.Unverified;
        }
        AddActivityEventIfValid(actorUserId, ActivityActionType.AdminAction);
        await _databaseContext.SaveChangesAsync();
        return users.Count;
    }

    public async Task<int> DeleteUsersAsync(IEnumerable<string> userIds, string actorUserId)
    {
        var targetIds = NormalizeUserIds(userIds);
        if (targetIds.Count == 0)
        {
            return 0;
        }
        var users = await _databaseContext.Users
            .Where(user => targetIds.Contains(user.Id))
            .ToListAsync();
        _databaseContext.Users.RemoveRange(users);
        if (!targetIds.Contains(actorUserId))
        {
            AddActivityEventIfValid(actorUserId, ActivityActionType.AdminAction);
        }
        await _databaseContext.SaveChangesAsync();
        return users.Count;
    }

    public async Task<int> DeleteUnverifiedUsersAsync(string actorUserId)
    {
        var unverifiedUsers = await _databaseContext.Users
            .Where(user => user.Status == UserStatus.Unverified)
            .ToListAsync();
        if (unverifiedUsers.Count == 0)
        {
            return 0;
        }
        bool deletesSelf = unverifiedUsers.Any(user => user.Id == actorUserId);
        _databaseContext.Users.RemoveRange(unverifiedUsers);
        if (!deletesSelf)
        {
            AddActivityEventIfValid(actorUserId, ActivityActionType.AdminAction);
        }
        await _databaseContext.SaveChangesAsync();
        return unverifiedUsers.Count;
    }

    private async Task RecordActivityAsync(string userId, ActivityActionType actionType)
    {
        AddActivityEvent(userId, actionType);
        await _databaseContext.SaveChangesAsync();
    }

    private void AddActivityEventIfValid(string userId, ActivityActionType actionType)
    {
        if (!string.IsNullOrWhiteSpace(userId))
        {
            AddActivityEvent(userId, actionType);
        }
    }

    private void AddActivityEvent(string userId, ActivityActionType actionType)
    {
        _databaseContext.UserActivityEvents.Add(new UserActivityEvent
        {
            UserId = userId,
            ActionType = actionType.ToString(),
            OccurredAt = DateTime.UtcNow
        });
    }

    private async Task<Dictionary<(string UserId, string DateKey), (int Count, DateTime LastEventAt)>> LoadDailyActivityLookupAsync()
    {
        DateTime windowStartUtc = DateTime.UtcNow.Date.AddDays(-(ActivityWindowDays - 1));
        var recentEvents = await _databaseContext.UserActivityEvents
            .AsNoTracking()
            .Where(activity => activity.OccurredAt >= windowStartUtc)
            .Select(activity => new { activity.UserId, activity.OccurredAt })
            .ToListAsync();
        var lookup = new Dictionary<(string UserId, string DateKey), (int Count, DateTime LastEventAt)>();
        foreach (var item in recentEvents)
        {
            DateTime occurredUtc = item.OccurredAt.ToUniversalTime();
            string dateKey = occurredUtc.ToString(IsoDateFormat, CultureInfo.InvariantCulture);
            var key = (item.UserId, dateKey);
            if (!lookup.TryGetValue(key, out var existing))
            {
                lookup[key] = (1, occurredUtc);
                continue;
            }
            DateTime latest = occurredUtc > existing.LastEventAt ? occurredUtc : existing.LastEventAt;
            lookup[key] = (existing.Count + 1, latest);
        }
        return lookup;
    }

    private static List<DailyActivityPoint> BuildDailySeriesForUser(
        string userId,
        Dictionary<(string UserId, string DateKey), (int Count, DateTime LastEventAt)> lookup)
    {
        DateTime windowStartUtc = DateTime.UtcNow.Date.AddDays(-(ActivityWindowDays - 1));
        var series = new List<DailyActivityPoint>(ActivityWindowDays);
        for (int offset = 0; offset < ActivityWindowDays; offset++)
        {
            string dateKey = windowStartUtc.AddDays(offset).ToString(IsoDateFormat, CultureInfo.InvariantCulture);
            if (lookup.TryGetValue((userId, dateKey), out var entry))
            {
                series.Add(new DailyActivityPoint(dateKey, entry.Count, entry.LastEventAt));
            }
            else
            {
                series.Add(new DailyActivityPoint(dateKey, 0, null));
            }
        }
        return series;
    }

    private async Task<string> BuildVerificationUrlAsync(ApplicationUser user, string baseUrl)
    {
        string token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        string encodedUserId = Uri.EscapeDataString(user.Id);
        string encodedToken = Uri.EscapeDataString(token);
        return $"{baseUrl}/api/auth/verify?userId={encodedUserId}&token={encodedToken}";
    }

    private async Task<string> BuildPasswordResetUrlAsync(ApplicationUser user, string baseUrl)
    {
        string token = await _userManager.GeneratePasswordResetTokenAsync(user);
        string encodedUserId = Uri.EscapeDataString(user.Id);
        string encodedToken = Uri.EscapeDataString(token);
        return $"{baseUrl}/reset-password.html?userId={encodedUserId}&token={encodedToken}";
    }

    private static string ValidateRegistrationInput(string fullName, string email, string? password)
    {
        if (string.IsNullOrEmpty(fullName))
        {
            return "Full name is required.";
        }
        if (string.IsNullOrEmpty(email) || !email.Contains('@'))
        {
            return "A valid email address is required.";
        }
        if (string.IsNullOrEmpty(password) || password.Length < MinimumPasswordLength)
        {
            return "Password cannot be empty.";
        }
        return string.Empty;
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgresException
               && postgresException.SqlState == PostgresErrorCodes.UniqueViolation;
    }

    private static List<string> NormalizeUserIds(IEnumerable<string>? userIds)
    {
        if (userIds is null)
        {
            return [];
        }
        return userIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();
    }

    private static IQueryable<ApplicationUser> ApplySorting(
        IQueryable<ApplicationUser> query,
        string? sortBy,
        string? sortDirection)
    {
        bool descending = !string.Equals(sortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        string normalizedField = (sortBy ?? string.Empty).Trim().ToLowerInvariant();
        return normalizedField switch
        {
            "name" => descending
                ? query.OrderByDescending(user => user.FullName)
                : query.OrderBy(user => user.FullName),
            "email" => descending
                ? query.OrderByDescending(user => user.Email)
                : query.OrderBy(user => user.Email),
            "status" => descending
                ? query.OrderByDescending(user => user.Status)
                : query.OrderBy(user => user.Status),
            "registeredat" => descending
                ? query.OrderByDescending(user => user.RegisteredAt)
                : query.OrderBy(user => user.RegisteredAt),
            _ => descending
                ? query.OrderBy(user => user.LastLoginAt == null)
                    .ThenByDescending(user => user.LastLoginAt)
                    .ThenByDescending(user => user.RegisteredAt)
                : query.OrderBy(user => user.LastLoginAt == null)
                    .ThenBy(user => user.LastLoginAt)
                    .ThenBy(user => user.RegisteredAt)
        };
    }
}
