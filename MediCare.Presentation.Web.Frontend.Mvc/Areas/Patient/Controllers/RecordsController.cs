using MediCare.Presentation.Web.Frontend.Mvc.Helpers;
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

    public async Task<IActionResult> Index(int? page = null, int? pageSize = null)
    {
        var response = await _medicalRecordService.GetMyPatientRecords();

        ViewBag.Error = response.Code == ResultStatusEnum.Success ? null : response.Message;

        var paged = Paging.Paginate(response.Data ?? new(), page, pageSize);
        ViewBag.Pager = paged.Pager;

        return View(paged.Items);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, bool inline = false)
    {
        var response = await _medicalRecordService.GetAttachment(id);

        if (response.Code != ResultStatusEnum.Success || response.Data == null)
            return NotFound();

        var stream = _fileStorage.OpenRead(response.Data.StorageKey);

        return FileDelivery.Send(this, stream, response.Data.ContentType, response.Data.FileName, inline);
    }
}
