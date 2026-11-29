using MediCare.Common.Enum;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Doctor;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Doctor.Controllers;

[Area("Doctor")]
[Authorize(Roles = nameof(UserRolesEnum.Doctor))]
public class RecordsController : Controller
{
    private readonly IMedicalRecordAppService _records;

    public RecordsController(IMedicalRecordAppService records)
    {
        _records = records;
    }

    /// <summary>
    /// Records this doctor wrote. The service resolves the doctor from the
    /// session, so a doctor can only ever list their own records.
    /// </summary>
    public async Task<IActionResult> Index(string? term = null)
    {
        var response = await _records.GetMyDoctorRecords(term);

        var model = new DoctorRecordsViewModel
        {
            Term = term,
            Records = response.Data ?? new()
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }
}
