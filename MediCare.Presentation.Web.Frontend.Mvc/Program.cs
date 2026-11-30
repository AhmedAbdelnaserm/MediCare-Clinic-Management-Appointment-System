using MediCare.Presentation.Shared.Configuration;
using MediCare.Presentation.Web.Frontend.Mvc.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.Configure<MediCare.Presentation.Web.Frontend.Mvc.Services.SmtpSettings>(
    builder.Configuration.GetSection("Smtp"));

builder.Services.Configure<MediCare.Presentation.Web.Frontend.Mvc.Services.ReminderSettings>(
    builder.Configuration.GetSection("Reminders"));

builder.Services
    .AddDbServices(builder.Configuration)
    .AddInfrastructureServices()
    .AddIdentityServices()
    .AddFrontendResolveServices()
    .AddFrontendAuthentication();

var app = builder.Build();

// Demo data for presentations: Development only, opt-in via DemoSeed:Enabled,
// and only while the database has no clinic, so a real database is never touched.
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("DemoSeed:Enabled"))
{
    using var demoScope = app.Services.CreateScope();

    var demoLogger = demoScope.ServiceProvider
        .GetRequiredService<ILoggerFactory>()
        .CreateLogger("DemoSeed");

    await MediCare.Presentation.Web.Frontend.Mvc.Services.DemoDataSeeder
        .SeedAsync(demoScope.ServiceProvider, demoLogger);

    // More clinics, admins and doctors for testing. Idempotent.
    await MediCare.Presentation.Web.Frontend.Mvc.Services.DemoDataExtras
        .SeedAsync(demoScope.ServiceProvider, demoLogger);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Friendly pages for 404 and other status codes, and basic security headers.
app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

    await next();
});

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();