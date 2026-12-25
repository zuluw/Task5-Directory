using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Task5.Data;
using Task5.Endpoints;
using Task5.Middleware;
using Task5.Models.Domain;
using Task5.Options;
using Task5.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection(SeedOptions.SectionName));
builder.Services.AddAuthorization();

string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure();
    });
});

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 1;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredUniqueChars = 1;
    options.User.RequireUniqueEmail = false;
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.LoginPath = "/login.html";
    options.SlidingExpiration = true;
});

builder.Services.AddScoped<UserService>();
builder.Services.AddSingleton<EmailService>();

var application = builder.Build();

application.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor
});

using (var scope = application.Services.CreateScope())
{
    var databaseContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await databaseContext.Database.MigrateAsync();
    await DatabaseSeeder.SeedAsync(application.Services);
}

application.UseAuthentication();
application.UseAuthorization();
application.UseMiddleware<UserStatusMiddleware>();
application.UseDefaultFiles();
application.UseStaticFiles();

application.MapAuthenticationEndpoints();
application.MapUserEndpoints();

string? port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    application.Run($"http://0.0.0.0:{port}");
}
else
{
    application.Run();
}
