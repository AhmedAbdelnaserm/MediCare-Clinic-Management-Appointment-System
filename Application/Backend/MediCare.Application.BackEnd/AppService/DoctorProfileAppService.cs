using AutoMapper;
using MediCare.Application.BackEnd.Base;
using MediCare.Application.BackEnd.Dto.DoctorDto;
using MediCare.Application.BackEnd.Localization;
using MediCare.Common.Dto;
using MediCare.Common.Enum;
using MediCare.Common.Interface;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;
using MediCare.IApplication.BackEnd.IAppService;
using Microsoft.Extensions.Logging;

namespace MediCare.Application.BackEnd.AppService;

/// <summary>
/// A doctor's own bio and photo. The doctor is always resolved from the
/// signed-in user, never from the request. Photos are checked by their real
/// bytes (jpg, png, webp), capped at 2 MB, and stored under random names.
/// </summary>
public class DoctorProfileAppService : BaseAppService, IDoctorProfileAppService
{
    private const int NotDeleted = (int)DeleteStatusEnum.NotDeleted;
    public const int MaxBioLength = 1000;
    public const long MaxPhotoBytes = 2 * 1024 * 1024;

    private readonly IFileStorageService _fileStorage;

    public DoctorProfileAppService(
        IMapper mapper,
        ILocalizationService localization,
        ILogger<DoctorProfileAppService> logger,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IFileStorageService fileStorage)
        : base(mapper, localization, logger, unitOfWork, currentUser)
    {
        _fileStorage = fileStorage;
    }

    public async Task<ResponseDto<DoctorProfileDto>> GetMyProfile()
    {
        var response = new ResponseDto<DoctorProfileDto>();

        var doctor = await FindMyDoctor();
        if (doctor == null)
            return response.GetErrorResponse("Doctor profile not found.");

        return response.GetSuccessResponse(ToDto(doctor), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<DoctorProfileDto>> UpdateMyBio(string? bio)
    {
        var response = new ResponseDto<DoctorProfileDto>();

        var doctor = await FindMyDoctor();
        if (doctor == null)
            return response.GetErrorResponse("Doctor profile not found.");

        var clean = (bio ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (clean.Length > MaxBioLength)
            return response.GetErrorResponse($"The bio can be at most {MaxBioLength} characters.");

        doctor.EnDescription = clean;

        try
        {
            UnitOfWork.DoctorRepository.Update(doctor);
            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Updating the bio of doctor {DoctorId} failed", doctor.DoctorId);
            return response.GetErrorResponse("We could not save your bio. Please try again.");
        }

        return response.GetSuccessResponse(ToDto(doctor), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<DoctorProfileDto>> SetMyPhoto(Stream content, long length)
    {
        var response = new ResponseDto<DoctorProfileDto>();

        var doctor = await FindMyDoctor();
        if (doctor == null)
            return response.GetErrorResponse("Doctor profile not found.");

        if (content == null || length <= 0)
            return response.GetErrorResponse("Please choose a photo.");

        if (length > MaxPhotoBytes)
            return response.GetErrorResponse("The photo must be 2 MB or smaller.");

        // Read at most the cap + 1 byte so a lying Content-Length cannot slip through.
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await content.ReadAsync(chunk.AsMemory(0, chunk.Length))) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxPhotoBytes)
                return response.GetErrorResponse("The photo must be 2 MB or smaller.");
        }

        var extension = DetectImageExtension(buffer.GetBuffer(), (int)buffer.Length);
        if (extension == null)
            return response.GetErrorResponse("Only JPG, PNG or WEBP photos are allowed.");

        buffer.Position = 0;
        string newKey;
        try
        {
            newKey = await _fileStorage.SaveAsync(buffer, "photo" + extension);
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Saving the photo of doctor {DoctorId} failed", doctor.DoctorId);
            return response.GetErrorResponse("We could not save your photo. Please try again.");
        }

        var oldKey = doctor.ProfileImage;
        doctor.ProfileImage = newKey;

        try
        {
            UnitOfWork.DoctorRepository.Update(doctor);
            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Updating the photo of doctor {DoctorId} failed", doctor.DoctorId);
            TryDelete(newKey);
            return response.GetErrorResponse("We could not save your photo. Please try again.");
        }

        TryDelete(oldKey);

        return response.GetSuccessResponse(ToDto(doctor), Localization.GeneralSuccess);
    }

    public async Task<ResponseDto<DoctorProfileDto>> RemoveMyPhoto()
    {
        var response = new ResponseDto<DoctorProfileDto>();

        var doctor = await FindMyDoctor();
        if (doctor == null)
            return response.GetErrorResponse("Doctor profile not found.");

        var oldKey = doctor.ProfileImage;
        doctor.ProfileImage = null;

        try
        {
            UnitOfWork.DoctorRepository.Update(doctor);
            await UnitOfWork.Commit();
        }
        catch (Exception exception)
        {
            Logger.LogError(exception, "Removing the photo of doctor {DoctorId} failed", doctor.DoctorId);
            return response.GetErrorResponse("We could not remove your photo. Please try again.");
        }

        TryDelete(oldKey);

        return response.GetSuccessResponse(ToDto(doctor), Localization.GeneralSuccess);
    }

    public async Task<string?> GetMyPhotoKey()
    {
        var doctor = await FindMyDoctor();
        return SafeKey(doctor?.ProfileImage);
    }

    public async Task<string?> GetPublicPhotoKey(int doctorId)
    {
        var doctors = await UnitOfWork.DoctorRepository.GetWhereAsync(
            doctor => doctor.DoctorId == doctorId && doctor.DeleteStatusId == NotDeleted,
            "ClinicDoctors");
        var found = doctors.FirstOrDefault();

        var bookable = found?.ClinicDoctors.Any(
            clinicDoctor => clinicDoctor.IsActive && clinicDoctor.DeleteStatusId == NotDeleted) == true;

        return bookable ? SafeKey(found!.ProfileImage) : null;
    }

    private async Task<Doctor?> FindMyDoctor()
    {
        var userId = CurrentUser.UserId;
        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var doctors = await UnitOfWork.DoctorRepository.GetWhereAsync(
            doctor => doctor.UserId == userId && doctor.DeleteStatusId == NotDeleted,
            "User");

        return doctors.FirstOrDefault();
    }

    private string? SafeKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key != Path.GetFileName(key))
            return null;

        return _fileStorage.Exists(key) ? key : null;
    }

    private void TryDelete(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return;

        try { _fileStorage.Delete(key); }
        catch (Exception exception) { Logger.LogWarning(exception, "Could not delete old doctor photo"); }
    }

    private DoctorProfileDto ToDto(Doctor doctor) => new()
    {
        DoctorId = doctor.DoctorId,
        DoctorName = string.IsNullOrWhiteSpace(doctor.User?.FullName) ? "MediCare Doctor" : doctor.User!.FullName!.Trim(),
        Bio = doctor.EnDescription,
        HasPhoto = !string.IsNullOrWhiteSpace(doctor.ProfileImage)
    };

    /// <summary>The extension is decided from the file's own bytes, never its name.</summary>
    public static string? DetectImageExtension(byte[] data, int length)
    {
        if (length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            return ".jpg";

        if (length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47
            && data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
            return ".png";

        if (length >= 12 && data[0] == 'R' && data[1] == 'I' && data[2] == 'F' && data[3] == 'F'
            && data[8] == 'W' && data[9] == 'E' && data[10] == 'B' && data[11] == 'P')
            return ".webp";

        return null;
    }
}
