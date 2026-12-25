using Task5.Models.Requests;
using Task5.Models.Responses;
using Task5.Services;

namespace Task5.Endpoints;

public static class AuthenticationEndpoints
{
    public static void MapAuthenticationEndpoints(this WebApplication application)
    {
        application.MapGet("/health", () => Results.Ok(new ApiMessageResponse("ok")));

        application.MapPost("/api/auth/register", async (
            RegisterRequest request,
            HttpContext context,
            UserService userService) =>
        {
            var outcome = await userService.RegisterAsync(
                request.FullName,
                request.Email,
                request.Password,
                GetBaseUrl(context));
            if (!outcome.Succeeded)
            {
                return outcome.IsConflict
                    ? Results.Conflict(new ErrorResponse(outcome.Error))
                    : Results.BadRequest(new ErrorResponse(outcome.Error));
            }
            return Results.Ok(outcome.Response);
        });

        application.MapPost("/api/auth/login", async (
            LoginRequest request,
            UserService userService) =>
        {
            var outcome = await userService.LoginAsync(request.Email, request.Password);
            if (!outcome.Succeeded)
            {
                return Results.BadRequest(new ErrorResponse(outcome.Error));
            }
            return Results.Ok(new ApiMessageResponse("Signed in."));
        });

        application.MapPost("/api/auth/logout", async (UserService userService) =>
        {
            await userService.LogoutAsync();
            return Results.Ok(new ApiMessageResponse("Signed out."));
        });

        application.MapGet("/api/auth/verify", async (
            string? userId,
            string? token,
            UserService userService) =>
        {
            var outcome = await userService.VerifyEmailAsync(userId, token);
            string redirectQuery = outcome.Succeeded ? "verified=true" : "verified=false";
            return Results.Redirect($"/login.html?{redirectQuery}");
        });

        application.MapPost("/api/auth/forgot-password", async (
            ForgotPasswordRequest request,
            HttpContext context,
            UserService userService) =>
        {
            var response = await userService.RequestPasswordResetAsync(request.Email, GetBaseUrl(context));
            return Results.Ok(response);
        });

        application.MapPost("/api/auth/reset-password", async (
            ResetPasswordRequest request,
            UserService userService) =>
        {
            var outcome = await userService.ResetPasswordAsync(
                request.UserId,
                request.Token,
                request.NewPassword);
            if (!outcome.Succeeded)
            {
                return Results.BadRequest(new ErrorResponse(outcome.Message));
            }
            return Results.Ok(new ApiMessageResponse(outcome.Message));
        });
    }

    private static string GetBaseUrl(HttpContext context)
    {
        return $"{context.Request.Scheme}://{context.Request.Host}";
    }
}
