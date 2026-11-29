namespace MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Dashboard;

/// <summary>One KPI card shown at the top of a dashboard.</summary>
public class DashboardStatViewModel
{
    public string Label { get; set; } = string.Empty;

    /// <summary>Pre-formatted value so the view never has to deal with culture.</summary>
    public string Value { get; set; } = "0";

    /// <summary>Icon name understood by <see cref="Helpers.DashIcon"/>.</summary>
    public string Icon { get; set; } = "activity";

    /// <summary>violet | blue | green | orange | red</summary>
    public string Tone { get; set; } = "violet";

    /// <summary>Optional management screen this card links to.</summary>
    public string? LinkUrl { get; set; }

    public string? DeltaText { get; set; }

    public bool DeltaUp { get; set; }
}

public class DashboardSeriesPoint
{
    public string Label { get; set; } = string.Empty;

    public int Value { get; set; }
}

public class DashboardStatusSlice
{
    public string Label { get; set; } = string.Empty;

    public int Count { get; set; }

    public double Percent { get; set; }

    public string Color { get; set; } = "#94a3b8";
}

public class DashboardAppointmentViewModel
{
    public string Time { get; set; } = string.Empty;

    public string PatientName { get; set; } = string.Empty;

    public string SubText { get; set; } = string.Empty;

    public string StatusLabel { get; set; } = string.Empty;

    /// <summary>confirmed | completed | cancelled | noshow | progress | muted</summary>
    public string StatusTone { get; set; } = "muted";

    public bool Highlight { get; set; }

    public string Initials { get; set; } = string.Empty;
}

public class DashboardClinicRowViewModel
{
    public string Name { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public int Doctors { get; set; }

    public string Status { get; set; } = "Active";
}

public class DashboardActivityViewModel
{
    public string Text { get; set; } = string.Empty;

    public string When { get; set; } = string.Empty;

    /// <summary>violet | blue | green | orange</summary>
    public string Tone { get; set; } = "violet";
}


public class DashboardUpcomingAppointmentViewModel
{
    public int AppointmentId { get; set; }

    public string DoctorName { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public string DateText { get; set; } = string.Empty;

    public string TimeText { get; set; } = string.Empty;

    public string StatusLabel { get; set; } = "Confirmed";

    public string StatusTone { get; set; } = "confirmed";

    public string Initials { get; set; } = string.Empty;
}

public class SuperAdminDashboardViewModel
{
    public string DisplayName { get; set; } = string.Empty;

    public string RoleLabel { get; set; } = "Platform Administrator";

    public string RangeLabel { get; set; } = "Last 30 Days";

    /// <summary>Selected trend window in days (30, 90 or 365).</summary>
    public int Days { get; set; } = 30;

    public List<DashboardStatViewModel> Stats { get; set; } = new();

    public List<DashboardSeriesPoint> Trend { get; set; } = new();

    public List<DashboardStatusSlice> StatusBreakdown { get; set; } = new();

    public int StatusTotal { get; set; }

    public List<DashboardClinicRowViewModel> RecentClinics { get; set; } = new();

    public List<DashboardActivityViewModel> RecentActivity { get; set; } = new();

    public bool HasTrend => Trend.Any(point => point.Value > 0);

    public bool HasStatus => StatusTotal > 0;
}

public class ClinicAdminDashboardViewModel
{
    public string DisplayName { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public string ClinicAddress { get; set; } = string.Empty;

    public string RoleLabel { get; set; } = "Clinic Admin";

    public List<DashboardStatViewModel> Stats { get; set; } = new();

    public List<DashboardAppointmentViewModel> TodayAppointments { get; set; } = new();

    public double UtilizationPercent { get; set; }


    public bool HasClinic => !string.IsNullOrWhiteSpace(ClinicName);
}

public class DoctorDashboardViewModel
{
    public string DisplayName { get; set; } = string.Empty;

    public string Specialty { get; set; } = string.Empty;

    public string ClinicName { get; set; } = string.Empty;

    public string RoleLabel { get; set; } = "Doctor";

    public List<DashboardStatViewModel> Stats { get; set; } = new();

    public List<DashboardAppointmentViewModel> TodaySchedule { get; set; } = new();

    public List<DashboardStatusSlice> StatusBreakdown { get; set; } = new();

    public int StatusTotal { get; set; }


    public bool HasStatus => StatusTotal > 0;
}

public class PatientDashboardViewModel
{
    public string DisplayName { get; set; } = string.Empty;

    public string RoleLabel { get; set; } = "Patient";

    public DashboardUpcomingAppointmentViewModel? Upcoming { get; set; }

    public int MedicalRecordsCount { get; set; }

    public int PrescriptionsCount { get; set; }

    public int VisitsCount { get; set; }


    public string? BookingHref { get; set; }
}
