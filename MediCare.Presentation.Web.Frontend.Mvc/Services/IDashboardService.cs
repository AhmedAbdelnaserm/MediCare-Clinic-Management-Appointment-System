using MediCare.Core.Entity.Entity;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Dashboard;

namespace MediCare.Presentation.Web.Frontend.Mvc.Services;

public interface IDashboardService
{
    Task<SuperAdminDashboardViewModel> GetSuperAdminAsync(int days = 30, CancellationToken cancellationToken = default);

    Task<ClinicAdminDashboardViewModel> GetClinicAdminAsync(string? userId, CancellationToken cancellationToken = default);

    Task<DoctorDashboardViewModel> GetDoctorAsync(string? userId, CancellationToken cancellationToken = default);

    Task<PatientDashboardViewModel> GetPatientAsync(string? userId, CancellationToken cancellationToken = default);
}
