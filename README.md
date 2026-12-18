# 🏥 Clinic Booking API

A RESTful API for booking doctor appointments, built with **ASP.NET Core 8**,
**Entity Framework Core** and **JWT authentication**.

Patients can register, browse doctors, see free time slots and book or cancel
appointments. Admins manage doctors and all appointments.

## Features

- **JWT authentication** with hashed passwords (ASP.NET Core Identity hasher)
- **Role-based authorization**: `Admin` and `Patient`
- **Smart booking rules**
  - 30-minute slots inside working hours (configurable)
  - Closed days (Friday by default)
  - No booking in the past or more than 60 days ahead
  - No double booking of a doctor, and no overlapping bookings for a patient
- **Available slots endpoint** showing each doctor's free times for any date
- **SQLite** out of the box, switch to **SQL Server** with one config line
- **Swagger UI** with a built-in "Authorize" button for testing secured endpoints
- Standard **ProblemDetails** error responses, DTOs and validation
- **Unit tests** (xUnit) for the booking rules
- Database is created and seeded automatically on first run

## Tech Stack

C# · ASP.NET Core 8 Web API · Entity Framework Core 8 · SQLite / SQL Server · JWT Bearer · Swagger (Swashbuckle) · xUnit

## Project Structure

```
src/ClinicBooking.Api
├── Controllers/     Auth, Doctors, Appointments
├── Data/            DbContext + seed data
├── DTOs/            Request / response models with validation
├── Models/          Entities (User, Doctor, Appointment)
├── Services/        TokenService (JWT), AppointmentRules (booking logic)
└── Program.cs       DI, auth, Swagger setup
tests/ClinicBooking.Tests   xUnit tests for booking rules
```

## Getting Started

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
cd src/ClinicBooking.Api
dotnet run
```

Open **http://localhost:5256/swagger**.

Default admin: `admin@clinic.com` / `Admin@12345`

Run the tests from the repository root:

```bash
dotnet test
```

### Using SQL Server

In `appsettings.json` set `"Database": { "Provider": "SqlServer" }` and update
`ConnectionStrings:SqlServer`.

> ⚠️ Change `Jwt:Key` and the seed admin password before deploying anywhere.

## API Endpoints

| Method | Endpoint | Access | Description |
|---|---|---|---|
| POST | `/api/auth/register` | Public | Register a patient |
| POST | `/api/auth/login` | Public | Log in, returns a JWT |
| GET | `/api/auth/me` | Logged in | Current user |
| GET | `/api/doctors?specialty=` | Public | List doctors |
| GET | `/api/doctors/{id}` | Public | Doctor details |
| GET | `/api/doctors/{id}/slots?date=` | Public | Free slots on a date |
| POST | `/api/doctors` | Admin | Add a doctor |
| PUT | `/api/doctors/{id}` | Admin | Update a doctor |
| DELETE | `/api/doctors/{id}` | Admin | Deactivate a doctor |
| GET | `/api/appointments` | Logged in | Own appointments (admin: all, with filters) |
| GET | `/api/appointments/{id}` | Owner / Admin | Appointment details |
| POST | `/api/appointments` | Logged in | Book an appointment |
| PATCH | `/api/appointments/{id}/cancel` | Owner / Admin | Cancel |
| PATCH | `/api/appointments/{id}/complete` | Admin | Mark as completed |

## Example: Book an Appointment

```http
POST /api/appointments
Authorization: Bearer <token>

{ "doctorId": 1, "startTime": "2027-01-05T10:30:00", "notes": "Follow-up visit" }
```

Booking a taken slot returns:

```json
{ "status": 409, "title": "This slot is already booked." }
```

---
Built by **Muhammad Salama**, .NET Developer.
