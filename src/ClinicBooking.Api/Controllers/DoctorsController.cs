using ClinicBooking.Api.Data;
using ClinicBooking.Api.DTOs;
using ClinicBooking.Api.Models;
using ClinicBooking.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class DoctorsController : ControllerBase
{
    private readonly ClinicDbContext _db;
    private readonly AppointmentRules _rules;
    private readonly TimeProvider _clock;

    public DoctorsController(ClinicDbContext db, AppointmentRules rules, TimeProvider clock)
    {
        _db = db;
        _rules = rules;
        _clock = clock;
    }

    /// <summary>List active doctors, optionally filtered by specialty.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<DoctorDto>>> GetAll([FromQuery] string? specialty)
    {
        var query = _db.Doctors.AsNoTracking().Where(d => d.IsActive);
        if (!string.IsNullOrWhiteSpace(specialty))
            query = query.Where(d => d.Specialty.ToLower() == specialty.Trim().ToLower());

        return await query
            .OrderBy(d => d.FullName)
            .Select(d => new DoctorDto(d.Id, d.FullName, d.Specialty, d.ConsultationFee))
            .ToListAsync();
    }

    /// <summary>Get one doctor by id.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(DoctorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DoctorDto>> GetById(int id)
    {
        var d = await _db.Doctors.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.IsActive);
        if (d is null) return NotFound();
        return new DoctorDto(d.Id, d.FullName, d.Specialty, d.ConsultationFee);
    }

    /// <summary>Get the free appointment slots of a doctor on a given date (yyyy-MM-dd).</summary>
    [HttpGet("{id:int}/slots")]
    [ProducesResponseType(typeof(AvailableSlotsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AvailableSlotsResponse>> GetAvailableSlots(int id, [FromQuery] DateOnly date)
    {
        if (!await _db.Doctors.AnyAsync(d => d.Id == id && d.IsActive))
            return NotFound();

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var booked = await _db.Appointments
            .Where(a => a.DoctorId == id
                        && a.Status != AppointmentStatus.Cancelled
                        && a.StartTime >= dayStart && a.StartTime < dayEnd)
            .Select(a => a.StartTime)
            .ToListAsync();

        var now = _clock.GetLocalNow().DateTime;
        return new AvailableSlotsResponse(id, date, _rules.GetAvailableSlots(date, booked, now));
    }

    /// <summary>Add a doctor (Admin only).</summary>
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPost]
    [ProducesResponseType(typeof(DoctorDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<DoctorDto>> Create(CreateDoctorRequest request)
    {
        var doctor = new Doctor
        {
            FullName = request.FullName.Trim(),
            Specialty = request.Specialty.Trim(),
            ConsultationFee = request.ConsultationFee
        };
        _db.Doctors.Add(doctor);
        await _db.SaveChangesAsync();

        var dto = new DoctorDto(doctor.Id, doctor.FullName, doctor.Specialty, doctor.ConsultationFee);
        return CreatedAtAction(nameof(GetById), new { id = doctor.Id }, dto);
    }

    /// <summary>Update a doctor (Admin only).</summary>
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, CreateDoctorRequest request)
    {
        var doctor = await _db.Doctors.FirstOrDefaultAsync(d => d.Id == id && d.IsActive);
        if (doctor is null) return NotFound();

        doctor.FullName = request.FullName.Trim();
        doctor.Specialty = request.Specialty.Trim();
        doctor.ConsultationFee = request.ConsultationFee;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Deactivate a doctor (Admin only). Past appointments are kept.</summary>
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var doctor = await _db.Doctors.FirstOrDefaultAsync(d => d.Id == id && d.IsActive);
        if (doctor is null) return NotFound();

        doctor.IsActive = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
