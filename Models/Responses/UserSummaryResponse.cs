namespace Task5.Models.Responses;

public record UserSummaryResponse(
    string Id,
    string FullName,
    string Email,
    string Status,
    DateTime RegisteredAt,
    DateTime? LastLoginAt,
    IReadOnlyList<DailyActivityPoint> DailyActivity);
