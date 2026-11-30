using MediCare.Application.BackEnd.AppService;
using MediCare.Application.BackEnd.Localization;
using MediCare.Application.Identity.AppService;
using MediCare.Common.Interface;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.IApplication.Identity.IAppService;
using MediCare.Presentation.Shared.Services;
using MediCare.Presentation.Web.Frontend.Mvc.Services;

namespace MediCare.Presentation.Web.Frontend.Mvc.Configuration;

public static class FrontendResolveServices
{
    public static IServiceCollection AddFrontendResolveServices(
        this IServiceCollection services)
    {
        services.AddScoped<ILocalizationService, LocalizationService>();
        services.AddScoped<ICityAppService, CityAppService>();
        services.AddScoped<IAreaAppService, AreaAppService>();
        services.AddScoped<IClinicAppService, ClinicAppService>();
        services.AddScoped<IClinicAdminAppService, ClinicAdminAppService>();
        services.AddScoped<IClinicDoctorAppService, ClinicDoctorAppService>();
        services.AddScoped<IAppointmentAppService, AppointmentAppService>();
        services.AddScoped<IDoctorDirectoryAppService, DoctorDirectoryAppService>();
        services.AddScoped<IMedicalRecordAppService, MedicalRecordAppService>();
        services.AddScoped<INotificationAppService, NotificationAppService>();
        services.AddScoped<INotificationPublisher, NotificationPublisher>();
        services.AddScoped<IClinicAppointmentAppService, ClinicAppointmentAppService>();
        services.AddScoped<ISlotGenerationAppService, SlotGenerationAppService>();
        services.AddScoped<ISuperAdminDirectoryAppService, SuperAdminDirectoryAppService>();
        services.AddScoped<IPatientProfileAppService, PatientProfileAppService>();
        services.AddScoped<IDoctorProfileAppService, DoctorProfileAppService>();

        services.AddAutoMapper(
            cfg => { },
            typeof(CityAppService).Assembly
        );

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IFileStorageService, FileStorageService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddScoped<IEmailVerificationService, EmailVerificationService>();
        services.AddScoped<IAppointmentEmailService, AppointmentEmailService>();
        services.AddScoped<IDoctorTimeOffAppService, DoctorTimeOffAppService>();
        services.AddHostedService<AppointmentReminderService>();

        return services;
    }
}