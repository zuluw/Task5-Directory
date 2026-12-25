using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Task5.Data;
using Task5.Models.Domain;
using Task5.Models.Responses;

namespace Task5.Middleware;

public class UserStatusMiddleware
{
    private const string LoginPagePath = "/login.html";

    private static readonly HashSet<string> PublicPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/login.html",
        "/register.html",
        "/forgot-password.html",
        "/reset-password.html",
        "/auth.js",
        "/favicon.ico",
        "/health",
        "/api/auth/login",
        "/api/auth/register",
        "/api/auth/verify",
        "/api/auth/forgot-password",
        "/api/auth/reset-password",
        "/api/auth/logout"
    };

    private readonly RequestDelegate _next;

    public UserStatusMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ApplicationDbContext databaseContext)
    {
        string path = context.Request.Path.Value ?? string.Empty;
        if (IsPublicPath(path))
        {
            await _next(context);
            return;
        }
        bool isApiRequest = path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase);
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await HandleUnauthorizedAsync(context, isApiRequest, "Authentication required.");
            return;
        }
        string? userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = await databaseContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(record => record.Id == userId);
        if (user is null || user.Status == UserStatus.Blocked)
        {
            await context.SignOutAsync(IdentityConstants.ApplicationScheme);
            await HandleUnauthorizedAsync(context, isApiRequest, "Your account is blocked or deleted.");
            return;
        }
        await _next(context);
    }

    private static bool IsPublicPath(string path)
    {
        return PublicPaths.Contains(path);
    }

    private static async Task HandleUnauthorizedAsync(HttpContext context, bool isApiRequest, string message)
    {
        if (isApiRequest)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new ErrorResponse(message, LoginPagePath));
            return;
        }
        context.Response.Redirect(LoginPagePath);
    }
}
