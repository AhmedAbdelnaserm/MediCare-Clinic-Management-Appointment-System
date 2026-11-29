using MediCare.Common.Enum;
using MediCare.Presentation.Web.Frontend.Mvc.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.SuperAdmin.Controllers;

[Area("SuperAdmin")]
[Authorize(Roles = nameof(UserRolesEnum.SuperAdmin))]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    public async Task<IActionResult> Index(int days = 30, CancellationToken cancellationToken = default)
    {
        var model = await _dashboardService.GetSuperAdminAsync(days, cancellationToken);

        return View(model);
    }
}
