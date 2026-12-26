using HospitalIS.Data;
using HospitalIS.Models;
using HospitalIS.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("App_Data/local.json", optional: true)
    .AddEnvironmentVariables().AddCommandLine(args);

// Give separate databases separate login cookies and data-protection scopes.
var connection = builder.Configuration.GetConnectionString("Default");
var database = new Npgsql.NpgsqlConnectionStringBuilder(connection).Database;
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connection));
builder.Services.AddDataProtection().SetApplicationName($"HospitalIS.Radiology.{database}");

// Cookie login
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        // A status or password change invalidates old sessions, even after reactivation.
        o.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var user = context.Principal!;
            int.TryParse(user.FindFirst("login_version")?.Value, out var version);
            var active = await db.Users.AnyAsync(u => u.UserId == user.Id()
                && u.Status == AccountStatus.Active && u.LoginVersion == version && u.Email == user.Identity!.Name);
            if (!active)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            }
        };
        o.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
        o.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        o.SlidingExpiration = true;
        o.Cookie.HttpOnly = true;
        o.Cookie.Name = "HospitalIS.Radiology.Auth";
    });

builder.Services.AddSingleton<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddMemoryCache();

builder.Services.AddScoped<IPhotoService, PhotoService>();
builder.Services.AddHttpClient<DoctorCalendar>(client => client.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<CalendarSync>();
builder.Services.AddHostedService<CalendarRetry>();

builder.Services.AddControllersWithViews(o =>
{
    // Public pages explicitly opt out of authentication.
    o.Filters.Add(new AuthorizeFilter());
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    // Do not cache pages, so the Back button after logout cannot show patient screens
    o.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
});

var app = builder.Build();

// Apply migrations and seed (roles, test accounts, 30 fake patients)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await Seed.RunAsync(scope.ServiceProvider);
}

if (app.Environment.IsDevelopment()) app.UseDeveloperExceptionPage();
else app.UseExceptionHandler("/Home/Error");
app.UseStatusCodePagesWithReExecute("/Home/StatusPage", "?code={0}");
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers.XContentTypeOptions = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "same-origin";
    await next();
});
// Never serve the Phase 1 uploads directory as public static content.
app.UseWhen(ctx => ctx.Request.Path.StartsWithSegments("/images")
    || ctx.Request.Path.StartsWithSegments("/css")
    || ctx.Request.Path.StartsWithSegments("/js"), branch => branch.UseStaticFiles());

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
