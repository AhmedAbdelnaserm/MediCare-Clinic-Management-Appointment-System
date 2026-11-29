using MediCare.Presentation.Shared.Configuration;
using MediCare.Presentation.Web.Frontend.Mvc.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.Configure<MediCare.Presentation.Web.Frontend.Mvc.Services.SmtpSettings>(
    builder.Configuration.GetSection("Smtp"));

builder.Services
    .AddDbServices(builder.Configuration)
    .AddInfrastructureServices()
    .AddIdentityServices()
    .AddFrontendResolveServices()
    .AddFrontendAuthentication();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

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