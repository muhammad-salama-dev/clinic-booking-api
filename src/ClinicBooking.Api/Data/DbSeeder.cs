using ClinicBooking.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClinicBooking.Api.Data;

public static class DbSeeder
{
    /// <summary>Creates the database if needed and adds a default admin and sample doctors.</summary>
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();

        await db.Database.EnsureCreatedAsync();

        if (!await db.Users.AnyAsync(u => u.Role == UserRole.Admin))
        {
            var admin = new User
            {
                FullName = "Clinic Admin",
                Email = config["Seed:AdminEmail"] ?? "admin@clinic.com",
                Role = UserRole.Admin
            };
            admin.PasswordHash = hasher.HashPassword(admin, config["Seed:AdminPassword"] ?? "Admin@12345");
            db.Users.Add(admin);
        }

        if (!await db.Doctors.AnyAsync())
        {
            db.Doctors.AddRange(
                new Doctor { FullName = "Dr. Ahmed Hassan", Specialty = "Cardiology", ConsultationFee = 500 },
                new Doctor { FullName = "Dr. Mona Adel", Specialty = "Dermatology", ConsultationFee = 400 },
                new Doctor { FullName = "Dr. Karim Nabil", Specialty = "Pediatrics", ConsultationFee = 350 },
                new Doctor { FullName = "Dr. Sara Fathy", Specialty = "Dentistry", ConsultationFee = 300 });
        }

        await db.SaveChangesAsync();
    }
}
