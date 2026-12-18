using ClinicBooking.Api.Data;
using ClinicBooking.Api.DTOs;
using ClinicBooking.Api.Extensions;
using ClinicBooking.Api.Models;
using ClinicBooking.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
[Produces("application/json")]
public class AppointmentsController : ControllerBase
{
    private readonly ClinicDbContext _db;
    private readonly AppointmentRules _rules;
    private readonly TimeProvider _clock;

    public AppointmentsController(ClinicDbContext db, AppointmentRules rules, TimeProvider clock)
    {
        _db = db;
        _rules = rules;
        _clock = clock;
    }

    /// <summary>
    /// List appointments. Patients see only their own; admins see all and can filter.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<AppointmentDto>>> GetAll(
        [FromQuery] int? doctorId, [FromQuery] DateOnly? date, [FromQuery] AppointmentStatus? status)
    {
        var query = _db.Appointments.AsNoTracking().AsQueryable();

        if (!User.IsAdmin())
        {
            var userId = User.GetUserId();
            query = query.Where(a => a.PatientId == userId);
        }

        if (doctorId is not null) query = query.Where(a => a.DoctorId == doctorId);
        if (status is not null) query = query.Where(a => a.Status == status.Value);
        if (date is not null)
        {
            var start = date.Value.ToDateTime(TimeOnly.MinValue);
            var end = start.AddDays(1);
            query = query.Where(a => a.StartTime >= start && a.StartTime < end);
        }

        return await query.OrderBy(a => a.StartTime).Select(ToDto).ToListAsync();
    }

    /// <summary>Get one appointment.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDto>> GetById(int id)
    {
        var dto = await VisibleAppointments().Where(a => a.Id == id).Select(ToDto).FirstOrDefaultAsync();
        return dto is null ? NotFound() : dto;
    }

    /// <summary>Book an appointment for the logged-in patient.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDto>> Book(BookAppointmentRequest request)
    {
        var doctor = await _db.Doctors.FirstOrDefaultAsync(d => d.Id == request.DoctorId && d.IsActive);
        if (doctor is null)
            return Problem(statusCode: 404, title: "Doctor not found.");

        var start = DateTime.SpecifyKind(request.StartTime, DateTimeKind.Unspecified);
        var dayStart = start.Date;
        var dayEnd = dayStart.AddDays(1);

        var bookedForDoctor = await _db.Appointments
            .Where(a => a.DoctorId == doctor.Id
                        && a.Status != AppointmentStatus.Cancelled
                        && a.StartTime >= dayStart && a.StartTime < dayEnd)
            .Select(a => a.StartTime)
            .ToListAsync();

        var error = _rules.ValidateBooking(start, bookedForDoctor, _clock.GetLocalNow().DateTime);
        if (error is not null)
        {
            var code = error.Contains("already booked") ? 409 : 400;
            return Problem(statusCode: code, title: error);
        }

        var patientId = User.GetUserId();
        var patientBusy = await _db.Appointments.AnyAsync(a =>
            a.PatientId == patientId && a.StartTime == start && a.Status == AppointmentStatus.Scheduled);
        if (patientBusy)
            return Problem(statusCode: 409, title: "You already have another appointment at this time.");

        var appointment = new Appointment
        {
            DoctorId = doctor.Id,
            PatientId = patientId,
            StartTime = start,
            Notes = request.Notes?.Trim()
        };
        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync();

        var dto = await _db.Appointments.AsNoTracking()
            .Where(a => a.Id == appointment.Id).Select(ToDto).FirstAsync();
        return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, dto);
    }

    /// <summary>Cancel an appointment (the patient who booked it, or an admin).</summary>
    [HttpPatch("{id:int}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(int id)
    {
        var appointment = await VisibleAppointments().AsTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment is null) return NotFound();

        if (appointment.Status != AppointmentStatus.Scheduled)
            return Problem(statusCode: 400, title: $"Cannot cancel an appointment that is {appointment.Status}.");

        appointment.Status = AppointmentStatus.Cancelled;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Mark an appointment as completed (Admin only).</summary>
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPatch("{id:int}/complete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Complete(int id)
    {
        var appointment = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == id);
        if (appointment is null) return NotFound();

        if (appointment.Status != AppointmentStatus.Scheduled)
            return Problem(statusCode: 400, title: $"Cannot complete an appointment that is {appointment.Status}.");

        appointment.Status = AppointmentStatus.Completed;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Appointments the current user is allowed to see.</summary>
    private IQueryable<Appointment> VisibleAppointments()
    {
        var query = _db.Appointments.AsNoTracking();
        if (User.IsAdmin()) return query;
        var userId = User.GetUserId();
        return query.Where(a => a.PatientId == userId);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Appointment, AppointmentDto>> ToDto =
        a => new AppointmentDto(
            a.Id, a.StartTime, a.Status, a.Notes,
            a.DoctorId, a.Doctor.FullName, a.Doctor.Specialty,
            a.PatientId, a.Patient.FullName);
}
