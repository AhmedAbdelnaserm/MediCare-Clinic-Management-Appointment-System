using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Patient.Controllers;

[Area("Patient")]
[Authorize(Roles = nameof(UserRolesEnum.Patient))]
public class RecordsController : Controller
{
    private readonly IMedicalRecordAppService _medicalRecordService;
    private readonly IFileStorageService _fileStorage;

    public RecordsController(IMedicalRecordAppService medicalRecordService, IFileStorageService fileStorage)
    {
        _medicalRecordService = medicalRecordService;
        _fileStorage = fileStorage;
    }

    public async Task<IActionResult> Index()
    {
        var response = await _medicalRecordService.GetMyPatientRecords();

        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        return View(response.Data ?? new());
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        var response = await _medicalRecordService.GetAttachment(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
            return NotFound();

        var stream = _fileStorage.OpenRead(response.Data.StorageKey);

        return File(stream, response.Data.ContentType, response.Data.FileName);
    }
}
