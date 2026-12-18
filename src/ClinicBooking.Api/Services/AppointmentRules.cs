namespace ClinicBooking.Api.Services;

/// <summary>Clinic working hours, read from the "Clinic" section of appsettings.json.</summary>
public class ClinicSettings
{
    public int OpeningHour { get; set; } = 9;
    public int ClosingHour { get; set; } = 17;
    public int SlotMinutes { get; set; } = 30;
    public int MaxDaysAhead { get; set; } = 60;
    // Left empty here on purpose: the config binder appends to existing lists,
    // so defaults belong in appsettings.json ("ClosedDays": [ "Friday" ]).
    public List<DayOfWeek> ClosedDays { get; set; } = new();
}

/// <summary>
/// Pure booking rules with no database dependency, so they are easy to unit test.
/// </summary>
public class AppointmentRules
{
    private readonly ClinicSettings _settings;

    public AppointmentRules(ClinicSettings settings)
    {
        if (settings.SlotMinutes <= 0 || settings.ClosingHour <= settings.OpeningHour)
            throw new ArgumentException("Invalid clinic settings.");
        _settings = settings;
    }

    public bool IsClosedOn(DateOnly date) => _settings.ClosedDays.Contains(date.DayOfWeek);

    /// <summary>All slot start times for a day, ignoring bookings.</summary>
    public IReadOnlyList<DateTime> GetDailySlots(DateOnly date)
    {
        if (IsClosedOn(date)) return Array.Empty<DateTime>();

        var slots = new List<DateTime>();
        var start = date.ToDateTime(new TimeOnly(_settings.OpeningHour, 0));
        var end = date.ToDateTime(new TimeOnly(_settings.ClosingHour, 0));
        for (var t = start; t.AddMinutes(_settings.SlotMinutes) <= end; t = t.AddMinutes(_settings.SlotMinutes))
            slots.Add(t);
        return slots;
    }

    /// <summary>Slots that are in the future and not already booked.</summary>
    public IReadOnlyList<DateTime> GetAvailableSlots(DateOnly date, IEnumerable<DateTime> bookedStarts, DateTime now)
    {
        var booked = new HashSet<DateTime>(bookedStarts);
        return GetDailySlots(date).Where(s => s > now && !booked.Contains(s)).ToList();
    }

    /// <summary>Returns an error message, or null when the start time can be booked.</summary>
    public string? ValidateBooking(DateTime start, IEnumerable<DateTime> bookedStarts, DateTime now)
    {
        if (start <= now)
            return "Cannot book an appointment in the past.";

        if (start > now.AddDays(_settings.MaxDaysAhead))
            return $"Appointments can be booked at most {_settings.MaxDaysAhead} days ahead.";

        var date = DateOnly.FromDateTime(start);
        if (IsClosedOn(date))
            return $"The clinic is closed on {date.DayOfWeek}.";

        if (!GetDailySlots(date).Contains(start))
            return $"Start time must be a {_settings.SlotMinutes}-minute slot between " +
                   $"{_settings.OpeningHour:00}:00 and {_settings.ClosingHour:00}:00.";

        if (bookedStarts.Contains(start))
            return "This slot is already booked.";

        return null;
    }
}
