namespace Task5.Models.Responses;

public record ErrorResponse(string Error, string? RedirectUrl = null);
