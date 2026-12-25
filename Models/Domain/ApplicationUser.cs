using Microsoft.AspNetCore.Identity;

namespace Task5.Models.Domain;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    public UserStatus Status { get; set; } = UserStatus.Unverified;

    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastLoginAt { get; set; }
}
