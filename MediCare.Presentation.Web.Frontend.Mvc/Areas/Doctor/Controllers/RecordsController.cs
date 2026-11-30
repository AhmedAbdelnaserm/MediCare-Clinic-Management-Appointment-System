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
    public async Task<IActionResult> Index(string? patient = null, string? diagnosis = null)
    {
        var response = await _records.GetMyDoctorRecords(null);

        var records = response.Data ?? new();

        if (!string.IsNullOrWhiteSpace(patient))
            records = records.Where(record => record.PatientName.Contains(patient.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(diagnosis))
            records = records.Where(record => record.Diagnosis.Contains(diagnosis.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var model = new DoctorRecordsViewModel
        {
            Patient = patient,
            Diagnosis = diagnosis,
            Records = records
        };

        if (response.Code != ResultStatusEnum.Success)
            model.Error = response.Message;

        return View(model);
    }
}
