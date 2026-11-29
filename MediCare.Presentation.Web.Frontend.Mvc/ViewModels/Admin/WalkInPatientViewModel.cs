namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Admin;

public class WalkInPatientViewModel
{
    public string Name { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string? GenderId { get; set; }

    public string? Error { get; set; }
}
