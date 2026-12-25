using Bogus;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Task5.Models.Domain;
using Task5.Options;

namespace Task5.Data;

public static class DatabaseSeeder
{
    private const int ActiveRatioThreshold = 6;

    private const int UnverifiedRatioThreshold = 9;

    private const int StatusCycleLength = 12;

    private const int MaxLastLoginHoursOffset = 240;

    private const int MinRegistrationDaysOffset = 11;

    private const int MaxRegistrationDaysOffset = 90;

    private const int ActivityWindowDays = 7;

    private const int MinActiveEvents = 4;

    private const int MaxActiveEvents = 14;

    private const int MinBlockedEvents = 1;

    private const int MaxBlockedEvents = 5;

    private const int UniqueEmailSuffixLength = 4;

    private static readonly string[] SeedActionTypes =
    [
        nameof(ActivityActionType.Login),
        nameof(ActivityActionType.AdminAction)
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<SeedOptions>>().Value;
        if (!options.Enabled)
        {
            return;
        }
        var databaseContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var faker = new Faker(options.Locale)
        {
            Random = new Randomizer(options.RandomSeed)
        };
        if (!await databaseContext.Users.AnyAsync())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await CreateDemoUsersAsync(userManager, faker, options);
        }
        if (!await databaseContext.UserActivityEvents.AnyAsync())
        {
            await CreateDemoActivityEventsAsync(databaseContext, faker);
        }
    }

    private static async Task CreateDemoUsersAsync(
        UserManager<ApplicationUser> userManager,
        Faker faker,
        SeedOptions options)
    {
        var usedEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < options.UserCount; index++)
        {
            var user = BuildDemoUser(faker, index, usedEmails);
            await userManager.CreateAsync(user, options.DefaultPassword);
        }
    }

    private static ApplicationUser BuildDemoUser(Faker faker, int index, HashSet<string> usedEmails)
    {
        string firstName = faker.Name.FirstName();
        string lastName = faker.Name.LastName();
        UserStatus status = ResolveStatus(index);
        var registeredAt = DateTime.UtcNow.AddDays(-faker.Random.Int(MinRegistrationDaysOffset, MaxRegistrationDaysOffset));
        DateTime? lastLoginAt = status == UserStatus.Unverified
            ? null
            : DateTime.UtcNow.AddHours(-faker.Random.Int(1, MaxLastLoginHoursOffset));
        return new ApplicationUser
        {
            UserName = Guid.NewGuid().ToString("N"),
            Email = BuildUniqueEmail(faker, firstName, lastName, usedEmails),
            FullName = $"{firstName} {lastName}",
            Status = status,
            EmailConfirmed = status == UserStatus.Active,
            RegisteredAt = registeredAt,
            LastLoginAt = lastLoginAt
        };
    }

    private static async Task CreateDemoActivityEventsAsync(ApplicationDbContext databaseContext, Faker faker)
    {
        var users = await databaseContext.Users.AsNoTracking().ToListAsync();
        DateTime windowStartUtc = DateTime.UtcNow.Date.AddDays(-(ActivityWindowDays - 1));
        var eventsToInsert = users
            .SelectMany(user => BuildUserActivityEvents(user, faker, windowStartUtc))
            .ToList();
        if (eventsToInsert.Count == 0)
        {
            return;
        }
        databaseContext.UserActivityEvents.AddRange(eventsToInsert);
        await databaseContext.SaveChangesAsync();
    }

    private static IEnumerable<UserActivityEvent> BuildUserActivityEvents(
        ApplicationUser user,
        Faker faker,
        DateTime windowStartUtc)
    {
        if (user.LastLoginAt is null)
        {
            yield break;
        }
        DateTime lastLoginUtc = user.LastLoginAt.Value.ToUniversalTime();
        if (lastLoginUtc < windowStartUtc)
        {
            yield break;
        }
        yield return new UserActivityEvent
        {
            UserId = user.Id,
            ActionType = nameof(ActivityActionType.Login),
            OccurredAt = lastLoginUtc
        };
        int extraEventsCount = ResolveEventCount(faker, user.Status);
        for (int eventIndex = 0; eventIndex < extraEventsCount; eventIndex++)
        {
            double fraction = faker.Random.Double();
            long eventTicks = windowStartUtc.Ticks + (long)((lastLoginUtc.Ticks - windowStartUtc.Ticks) * fraction);
            yield return new UserActivityEvent
            {
                UserId = user.Id,
                ActionType = faker.PickRandom(SeedActionTypes),
                OccurredAt = new DateTime(eventTicks, DateTimeKind.Utc)
            };
        }
    }

    private static int ResolveEventCount(Faker faker, UserStatus status)
    {
        return status == UserStatus.Active
            ? faker.Random.Int(MinActiveEvents, MaxActiveEvents)
            : faker.Random.Int(MinBlockedEvents, MaxBlockedEvents);
    }

    private static string BuildUniqueEmail(
        Faker faker,
        string firstName,
        string lastName,
        HashSet<string> usedEmails)
    {
        string candidate = faker.Internet.Email(firstName, lastName).ToLowerInvariant();
        while (!usedEmails.Add(candidate))
        {
            string suffix = faker.Random.AlphaNumeric(UniqueEmailSuffixLength);
            candidate = faker.Internet.Email(firstName, lastName, uniqueSuffix: suffix).ToLowerInvariant();
        }
        return candidate;
    }

    private static UserStatus ResolveStatus(int index)
    {
        int position = index % StatusCycleLength;
        if (position < ActiveRatioThreshold)
        {
            return UserStatus.Active;
        }
        if (position < UnverifiedRatioThreshold)
        {
            return UserStatus.Unverified;
        }
        return UserStatus.Blocked;
    }
}
