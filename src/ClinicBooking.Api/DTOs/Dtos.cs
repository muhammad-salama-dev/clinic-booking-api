using System.ComponentModel.DataAnnotations;
using ClinicBooking.Api.Models;

namespace ClinicBooking.Api.DTOs;

// ---------- Auth ----------
public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 3)] string FullName,
    [Required, EmailAddress] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(int Id, string FullName, string Email, UserRole Role);

public record AuthResponse(string Token, DateTime ExpiresAt, UserDto User);

// ---------- Doctors ----------
public record DoctorDto(int Id, string FullName, string Specialty, decimal ConsultationFee);

public record CreateDoctorRequest(
    [Required, StringLength(100, MinimumLength = 3)] string FullName,
    [Required, StringLength(100)] string Specialty,
    [Range(0, 100000)] decimal ConsultationFee);

public record AvailableSlotsResponse(int DoctorId, DateOnly Date, IReadOnlyList<DateTime> Slots);

// ---------- Appointments ----------
public record BookAppointmentRequest(
    [Range(1, int.MaxValue)] int DoctorId,
    [Required] DateTime StartTime,
    [StringLength(500)] string? Notes);

public record AppointmentDto(
    int Id,
    DateTime StartTime,
    AppointmentStatus Status,
    string? Notes,
    int DoctorId,
    string DoctorName,
    string Specialty,
    int PatientId,
    string PatientName);
