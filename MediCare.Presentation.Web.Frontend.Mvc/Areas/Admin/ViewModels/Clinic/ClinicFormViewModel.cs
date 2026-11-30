using System.ComponentModel.DataAnnotations;

namespace MediCare.Presentation.Web.Frontend.Mvc.Areas.Admin.ViewModels;

public class ClinicFormViewModel
{
    [Required(ErrorMessage = "Clinic name is required.")]
    [StringLength(200, ErrorMessage = "The clinic name can be at most 200 characters.")]
    public string EnName { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "The description can be at most 1000 characters.")]
    public string EnDescription { get; set; } = string.Empty;

    [Required(ErrorMessage = "Address is required.")]
    [StringLength(300, ErrorMessage = "The address can be at most 300 characters.")]
    public string Address { get; set; } = string.Empty;

    [RegularExpression(@"^\+?[0-9\s\-().]{6,20}$", ErrorMessage = "Enter a valid phone number (digits only).")]
    public string? PhoneNumber { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please select a city.")]
    public int CityId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please select an area.")]
    public int AreaId { get; set; }
}