using MediCare.Application.BackEnd.Dto.SuperAdminDto;
using MediCare.IApplication.BackEnd.IAppService;
using MediCare.Common.Enum;
using MediCare.Common.Helper;
using MediCare.Common.Helper;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IUnitOfWork;

namespace MediCare.Application.BackEnd.AppService;

/// <summary>
/// Read-only system-wide directory for SuperAdmin: every doctor, patient and
/// appointment across all clinics. No write paths here; management actions
/// stay in their own services.
/// </summary>
public class SuperAdminDirectoryAppService : ISuperAdminDirectoryAppService
{
    private const string AppointmentIncludes =
        "Patient.User,Slot.ClinicDoctor.Doctor.User,Slot.ClinicDoctor.Doctor.Specialization,Slot.ClinicDoctor.Clinic,MedicalRecords";

    private readonly IUnitOfWork _unitOfWork;

    public SuperAdminDirectoryAppService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<(bool Success, string Error, List<SuperAdminDoctorDto> Doctors)> GetDoctors(string? term)
    {
        try
        {
            var doctors = await _unitOfWork.DoctorRepository.GetWhereAsync(
                d => d.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
                "User,Specialization");
            var clinicDoctors = await _unitOfWork.ClinicDoctorRepository.GetWhereAsync(
                cd => cd.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted && cd.IsActive,
                "Clinic");
            var appointments = await _unitOfWork.AppointmentRepository.GetWhereAsync(
                a => a.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
                "Slot.ClinicDoctor");
            var records = await _unitOfWork.MedicalRecordRepository.GetWhereAsync(
                r => r.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted);

            var items = doctors
                .Select(d => MapDoctor(
                    d,
                    clinicDoctors,
                    appointments.Count(a => a.Slot?.ClinicDoctor?.DoctorId == d.DoctorId),
                    records.Count(r => r.DoctorId == d.DoctorId)))
                .OrderBy(d => d.Name)
                .ToList();

            return (true, string.Empty, FilterDoctors(items, term));
        }
        catch (Exception ex)
        {
            return (false, $"Could not load doctors. {ex.Message}", new List<SuperAdminDoctorDto>());
        }
    }

    public async Task<(bool Success, string Error, SuperAdminDoctorDto? Doctor)> GetDoctor(int doctorId)
    {
        try
        {
            var doctor = await _unitOfWork.DoctorRepository.GetWhereAsync(
                d => d.DoctorId == doctorId && d.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
                "User,Specialization");
            var item = doctor.FirstOrDefault();
            if (item is null)
            {
                return (false, "Doctor not found.", null);
            }

            var clinicDoctors = await _unitOfWork.ClinicDoctorRepository.GetWhereAsync(
                cd => cd.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted && cd.IsActive && cd.DoctorId == doctorId,
                "Clinic");
            var appointments = await _unitOfWork.AppointmentRepository.GetWhereAsync(
                a => a.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted && a.Slot.ClinicDoctor.DoctorId == doctorId);
            var records = await _unitOfWork.MedicalRecordRepository.GetWhereAsync(
                r => r.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted && r.DoctorId == doctorId);

            return (true, string.Empty,
                MapDoctor(item, clinicDoctors, appointments.Count, records.Count));
        }
        catch (Exception ex)
        {
            return (false, $"Could not load the doctor. {ex.Message}", null);
        }
    }

    public async Task<(bool Success, string Error, List<SuperAdminPatientDto> Patients)> GetPatients(string? term)
    {
        try
        {
            var patients = await _unitOfWork.PatientRepository.GetPatients("User");
            var activePatients = patients
                .Where(p => p.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted)
                .ToList();
            var patientIds = activePatients.Select(p => p.PatientId).ToHashSet();

            var appointments = await _unitOfWork.AppointmentRepository.GetWhereAsync(
                a => a.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted);
            var records = await _unitOfWork.MedicalRecordRepository.GetWhereAsync(
                r => r.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted);

            var items = activePatients
                .Select(p => new SuperAdminPatientDto
                {
                    PatientId = p.PatientId,
                    Name = p.User?.FullName ?? p.Name ?? $"Patient #{p.PatientId}",
                    Email = p.User?.Email ?? string.Empty,
                    Phone = p.User?.PhoneNumber ?? p.PhoneNumber ?? string.Empty,
                    Gender = GenderName(p.GenderId),
                    JoinedAt = p.CreationTime,
                    AppointmentCount = appointments.Count(a => a.PatientId == p.PatientId),
                    RecordCount = records.Count(r => r.PatientId == p.PatientId)
                })
                .OrderBy(p => p.Name)
                .ToList();

            return (true, string.Empty, FilterPatients(items, term));
        }
        catch (Exception ex)
        {
            return (false, $"Could not load patients. {ex.Message}", new List<SuperAdminPatientDto>());
        }
    }

    public async Task<(bool Success, string Error, SuperAdminPatientDto? Patient)> GetPatient(int patientId)
    {
        try
        {
            var patients = await _unitOfWork.PatientRepository.GetWhereAsync(
                p => p.PatientId == patientId && p.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
                "User");
            var patient = patients.FirstOrDefault();
            if (patient is null)
            {
                return (false, "Patient not found.", null);
            }

            var appointments = await _unitOfWork.AppointmentRepository.GetWhereAsync(
                a => a.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted && a.PatientId == patientId);
            var records = await _unitOfWork.MedicalRecordRepository.GetWhereAsync(
                r => r.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted && r.PatientId == patientId);

            return (true, string.Empty, new SuperAdminPatientDto
            {
                PatientId = patient.PatientId,
                Name = patient.User?.FullName ?? $"Patient #{patient.PatientId}",
                Email = patient.User?.Email ?? string.Empty,
                Phone = patient.User?.PhoneNumber ?? string.Empty,
                Gender = GenderName(patient.GenderId),
                JoinedAt = patient.CreationTime,
                AppointmentCount = appointments.Count,
                RecordCount = records.Count
            });
        }
        catch (Exception ex)
        {
            return (false, $"Could not load the patient. {ex.Message}", null);
        }
    }

    public async Task<(bool Success, string Error, List<SuperAdminAppointmentDto> Appointments)> GetAppointments(
        string scope, string? term, int? clinicId)
    {
        try
        {
            var appointments = await _unitOfWork.AppointmentRepository.GetWhereAsync(
                a => a.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
                AppointmentIncludes);
            var items = appointments.Select(MapAppointment).ToList();

            var now = ClinicClock.Now;
            items = scope switch
            {
                "today" => items.Where(a => a.StartAt.Date == now.Date).ToList(),
                "upcoming" => items.Where(a => a.StartAt.Date >= now.Date).ToList(),
                "past" => items.Where(a => a.StartAt.Date < now.Date).ToList(),
                _ => items
            };

            if (clinicId is > 0)
            {
                items = items
                    .Where(a => appointments
                        .First(x => x.AppointmentId == a.AppointmentId)
                        .Slot.ClinicDoctor.ClinicId == clinicId)
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(term))
            {
                var t = term.Trim();
                items = items
                    .Where(a => a.PatientName.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || a.DoctorName.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || a.ClinicName.Contains(t, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            items = items.OrderByDescending(a => a.StartAt).ToList();
            return (true, string.Empty, items);
        }
        catch (Exception ex)
        {
            return (false, $"Could not load appointments. {ex.Message}", new List<SuperAdminAppointmentDto>());
        }
    }

    public async Task<(bool Success, string Error, SuperAdminAppointmentDto? Appointment)> GetAppointment(int appointmentId)
    {
        try
        {
            var appointment = await _unitOfWork.AppointmentRepository.GetAppointment(appointmentId, AppointmentIncludes);
            if (appointment is null || appointment.DeleteStatusId == (int)DeleteStatusEnum.Deleted)
            {
                return (false, "Appointment not found.", null);
            }

            return (true, string.Empty, MapAppointment(appointment));
        }
        catch (Exception ex)
        {
            return (false, $"Could not load the appointment. {ex.Message}", null);
        }
    }

    private static SuperAdminDoctorDto MapDoctor(Doctor doctor, List<ClinicDoctor> clinicDoctors, int appointmentCount, int recordCount)
        => new()
        {
            DoctorId = doctor.DoctorId,
            Name = doctor.User?.FullName ?? $"Doctor #{doctor.DoctorId}",
            Email = doctor.User?.Email ?? string.Empty,
            Phone = doctor.User?.PhoneNumber ?? string.Empty,
            SpecializationName = doctor.Specialization?.EnName ?? string.Empty,
            DoctorDegree = doctor.DoctorDegree ?? string.Empty,
            ClinicNames = clinicDoctors
                .Where(cd => cd.DoctorId == doctor.DoctorId)
                .Select(cd => cd.Clinic.EnName)
                .Distinct()
                .ToList(),
            JoinedAt = doctor.CreationTime,
            AppointmentCount = appointmentCount,
            RecordCount = recordCount
        };

    private static SuperAdminAppointmentDto MapAppointment(Appointment appointment)
    {
        var doctor = appointment.Slot.ClinicDoctor.Doctor;
        var clinic = appointment.Slot.ClinicDoctor.Clinic;
        return new SuperAdminAppointmentDto
        {
            AppointmentId = appointment.AppointmentId,
            PatientName = appointment.Patient.User?.FullName ?? appointment.Patient.Name ?? "Unknown patient",
            DoctorName = doctor.User?.FullName ?? "Unknown doctor",
            ClinicName = clinic.EnName,
            SpecializationName = doctor.Specialization?.EnName ?? string.Empty,
            StartAt = appointment.StartAt,
            EndAt = appointment.EndAt,
            AppointmentStatusId = appointment.AppointmentStatusId,
            StatusName = StatusName(appointment),
            CancelledAtUtc = appointment.CancelledAtUtc,
            CancellationReason = appointment.CancellationReason,
            HasMedicalRecord = appointment.MedicalRecords != null
                && appointment.MedicalRecords.Any(record => record.IsCurrent
                    && record.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted),
            BookedAt = appointment.CreationTime
        };
    }

    private static string StatusName(Appointment appointment)
    {
        var status = Enum.IsDefined(typeof(AppointmentStatus), appointment.AppointmentStatusId)
            ? (AppointmentStatus)appointment.AppointmentStatusId
            : AppointmentStatus.Confirmed;
        if (status == AppointmentStatus.Confirmed && appointment.EndAt < ClinicClock.Now)
        {
            return "Awaiting report";
        }

        return status.ToString();
    }

    private static string GenderName(string? genderId)
        => int.TryParse(genderId, out var id) && Enum.IsDefined(typeof(GenderEnum), id)
            ? ((GenderEnum)id).ToString()
            : string.Empty;

    private static List<SuperAdminDoctorDto> FilterDoctors(List<SuperAdminDoctorDto> doctors, string? term)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return doctors;
        }

        var t = term.Trim();

        // Email only matches a full-address search: a single letter should hit
        // names and specializations, never random characters inside an email.
        var searchEmail = t.Contains('@');

        return doctors
            .Where(d => d.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                || d.SpecializationName.Contains(t, StringComparison.OrdinalIgnoreCase)
                || d.ClinicNames.Any(c => c.Contains(t, StringComparison.OrdinalIgnoreCase))
                || (searchEmail && d.Email.Contains(t, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private static List<SuperAdminPatientDto> FilterPatients(List<SuperAdminPatientDto> patients, string? term)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return patients;
        }

        var t = term.Trim();

        // Same rule as doctors: email matches only a full-address search.
        var searchEmail = t.Contains('@');

        return patients
            .Where(p => p.Name.Contains(t, StringComparison.OrdinalIgnoreCase)
                || (searchEmail && p.Email.Contains(t, StringComparison.OrdinalIgnoreCase))
                || p.Phone.Contains(t, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
