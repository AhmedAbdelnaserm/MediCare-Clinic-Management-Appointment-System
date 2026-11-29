using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Core.IRepository.IRepository;
using MediCare.Infrastructure.Repository.Base;
using MediCare.Infrastructure.Repository.Context;
using System.Linq.Expressions;

namespace MediCare.Infrastructure.Repository.Repository;

public class AppointmentRepository : BaseRepository<Appointment>, IAppointmentRepository
{
    public const string AppointmentIncludes =
        "Patient.User,Slot.ClinicDoctor.Doctor.User,Slot.ClinicDoctor.Doctor.Specialization,Slot.ClinicDoctor.Clinic";

    public AppointmentRepository(ApplicationDbContext appDbContext) : base(appDbContext)
    {
    }

    public override Expression<Func<Appointment, object>> ColumnsMap(string sortingExpression)
    {
        return sortingExpression?.ToLower() switch
        {
            "startat" => x => x.StartAt,
            "creationtime" => x => x.CreationTime,
            _ => x => x.AppointmentId
        };
    }

    public async Task<Appointment?> GetAppointment(int appointmentId, string includeProperties = "")
    {
        return await FirstOrDefaultAsync(
            appointment => appointment.AppointmentId == appointmentId
                           && appointment.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? AppointmentIncludes : includeProperties);
    }

    public async Task<List<Appointment>> GetByDoctorId(int doctorId, string includeProperties = "")
    {
        return await GetWhereAsync(
            appointment => appointment.Slot.ClinicDoctor.DoctorId == doctorId
                           && appointment.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? AppointmentIncludes : includeProperties);
    }

    public async Task<List<Appointment>> GetByPatientId(int patientId, string includeProperties = "")
    {
        return await GetWhereAsync(
            appointment => appointment.PatientId == patientId
                           && appointment.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? AppointmentIncludes : includeProperties);
    }

    public async Task<List<Appointment>> GetByClinicId(int clinicId, string includeProperties = "")
    {
        return await GetWhereAsync(
            appointment => appointment.Slot.ClinicDoctor.ClinicId == clinicId
                           && appointment.DeleteStatusId == (int)DeleteStatusEnum.NotDeleted,
            includeProperties == string.Empty ? AppointmentIncludes : includeProperties);
    }
}
