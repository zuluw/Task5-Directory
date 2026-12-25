using System.Security.Claims;
using Task5.Models.Requests;
using Task5.Models.Responses;
using Task5.Services;

namespace Task5.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication application)
    {
        application.MapGet("/api/users/me", async (
            HttpContext context,
            UserService userService) =>
        {
            string userId = GetCurrentUserId(context);
            var currentUser = await userService.GetCurrentUserAsync(userId);
            if (currentUser is null)
            {
                return Results.Unauthorized();
            }
            return Results.Ok(currentUser);
        });

        application.MapGet("/api/users", async (
            string? sortBy,
            string? sortDirection,
            UserService userService) =>
        {
            var users = await userService.GetUsersAsync(sortBy, sortDirection);
            return Results.Ok(users);
        });

        application.MapPost("/api/users/block", async (
            BulkUsersRequest request,
            HttpContext context,
            UserService userService) =>
        {
            string actorUserId = GetCurrentUserId(context);
            int count = await userService.BlockUsersAsync(request.UserIds ?? [], actorUserId);
            return Results.Ok(new ApiMessageResponse($"{count} user(s) blocked."));
        });

        application.MapPost("/api/users/unblock", async (
            BulkUsersRequest request,
            HttpContext context,
            UserService userService) =>
        {
            string actorUserId = GetCurrentUserId(context);
            int count = await userService.UnblockUsersAsync(request.UserIds ?? [], actorUserId);
            return Results.Ok(new ApiMessageResponse($"{count} user(s) unblocked."));
        });

        application.MapPost("/api/users/delete", async (
            BulkUsersRequest request,
            HttpContext context,
            UserService userService) =>
        {
            string actorUserId = GetCurrentUserId(context);
            int count = await userService.DeleteUsersAsync(request.UserIds ?? [], actorUserId);
            return Results.Ok(new ApiMessageResponse($"{count} user(s) deleted."));
        });

        application.MapPost("/api/users/delete-unverified", async (
            HttpContext context,
            UserService userService) =>
        {
            string actorUserId = GetCurrentUserId(context);
            int count = await userService.DeleteUnverifiedUsersAsync(actorUserId);
            return Results.Ok(new ApiMessageResponse($"{count} unverified user(s) deleted."));
        });
    }

    private static string GetCurrentUserId(HttpContext context)
    {
        return context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    }
}
