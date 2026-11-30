using MediCare.Application.BackEnd.Dto.DoctorDto;
using MediCare.Common.Dto;

namespace MediCare.IApplication.BackEnd.IAppService;

public interface IDoctorProfileAppService
{
    /// <summary>The signed-in doctor's own profile. Identity comes from the session only.</summary>
    Task<ResponseDto<DoctorProfileDto>> GetMyProfile();

    Task<ResponseDto<DoctorProfileDto>> UpdateMyBio(string? bio);

    /// <summary>Validates and stores a new photo for the signed-in doctor, replacing the old one.</summary>
    Task<ResponseDto<DoctorProfileDto>> SetMyPhoto(Stream content, long length);

    Task<ResponseDto<DoctorProfileDto>> RemoveMyPhoto();

    /// <summary>Storage key of the signed-in doctor's own photo, or null.</summary>
    Task<string?> GetMyPhotoKey();

    /// <summary>Storage key of a bookable doctor's photo, or null. Used by signed-in patients.</summary>
    Task<string?> GetPublicPhotoKey(int doctorId);
}
