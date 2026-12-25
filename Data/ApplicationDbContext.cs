using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Task5.Models.Domain;

namespace Task5.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    private const string UniqueEmailIndexName = "IX_AspNetUsers_NormalizedEmail_Unique";

    private const string ActivityOccurredAtIndexName = "IX_UserActivityEvents_OccurredAt";

    private const int FullNameMaxLength = 200;

    private const int StatusMaxLength = 32;

    private const int ActionTypeMaxLength = 32;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserActivityEvent> UserActivityEvents => Set<UserActivityEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.FullName)
                .HasMaxLength(FullNameMaxLength)
                .IsRequired();
            entity.Property(user => user.Status)
                .HasConversion<string>()
                .HasMaxLength(StatusMaxLength)
                .IsRequired();
            entity.HasIndex(user => user.NormalizedEmail)
                .HasDatabaseName(UniqueEmailIndexName)
                .IsUnique();
        });
        builder.Entity<UserActivityEvent>(entity =>
        {
            entity.Property(activity => activity.ActionType)
                .HasMaxLength(ActionTypeMaxLength)
                .IsRequired();
            entity.HasOne(activity => activity.User)
                .WithMany()
                .HasForeignKey(activity => activity.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(activity => activity.OccurredAt)
                .HasDatabaseName(ActivityOccurredAtIndexName);
        });
    }
}
