using ClinicBooking.Api.Services;
using Xunit;

namespace ClinicBooking.Tests;

public class AppointmentRulesTests
{
    // "Now" is Monday 2027-01-04 08:00 in most tests.
    private static readonly DateTime Now = new(2027, 1, 4, 8, 0, 0);
    private static readonly DateOnly Tuesday = new(2027, 1, 5);
    private static readonly DateOnly Friday = new(2027, 1, 8);

    private readonly AppointmentRules _rules = new(new ClinicSettings
    {
        OpeningHour = 9,
        ClosingHour = 17,
        SlotMinutes = 30,
        MaxDaysAhead = 60,
        ClosedDays = new() { DayOfWeek.Friday }
    });

    [Fact]
    public void DailySlots_CoverWorkingHours()
    {
        var slots = _rules.GetDailySlots(Tuesday);

        Assert.Equal(16, slots.Count); // 8 hours * 2 slots
        Assert.Equal(new DateTime(2027, 1, 5, 9, 0, 0), slots[0]);
        Assert.Equal(new DateTime(2027, 1, 5, 16, 30, 0), slots[^1]);
    }

    [Fact]
    public void DailySlots_EmptyOnClosedDay()
    {
        Assert.Empty(_rules.GetDailySlots(Friday));
    }

    [Fact]
    public void AvailableSlots_ExcludeBookedAndPast()
    {
        var today = DateOnly.FromDateTime(Now);
        var now = Now.AddHours(2); // 10:00
        var booked = new[] { today.ToDateTime(new TimeOnly(11, 0)) };

        var slots = _rules.GetAvailableSlots(today, booked, now);

        Assert.DoesNotContain(today.ToDateTime(new TimeOnly(9, 30)), slots);
        Assert.DoesNotContain(today.ToDateTime(new TimeOnly(10, 0)), slots);
        Assert.DoesNotContain(today.ToDateTime(new TimeOnly(11, 0)), slots);
        Assert.Contains(today.ToDateTime(new TimeOnly(10, 30)), slots);
    }

    [Fact]
    public void Validate_AcceptsFreeSlot()
    {
        var start = Tuesday.ToDateTime(new TimeOnly(10, 30));
        Assert.Null(_rules.ValidateBooking(start, Array.Empty<DateTime>(), Now));
    }

    [Theory]
    [InlineData(2027, 1, 3, 10, 0, "past")]          // yesterday
    [InlineData(2027, 1, 8, 10, 0, "closed")]        // Friday
    [InlineData(2027, 1, 5, 10, 15, "slot")]         // not on a 30-minute boundary
    [InlineData(2027, 1, 5, 8, 30, "slot")]          // before opening
    [InlineData(2027, 1, 5, 17, 0, "slot")]          // at closing time
    [InlineData(2027, 6, 1, 10, 0, "days ahead")]    // too far in the future
    public void Validate_RejectsInvalidTimes(int y, int m, int d, int h, int min, string expected)
    {
        var error = _rules.ValidateBooking(new DateTime(y, m, d, h, min, 0), Array.Empty<DateTime>(), Now);

        Assert.NotNull(error);
        Assert.Contains(expected, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_RejectsDoubleBooking()
    {
        var start = Tuesday.ToDateTime(new TimeOnly(10, 0));
        var error = _rules.ValidateBooking(start, new[] { start }, Now);

        Assert.Equal("This slot is already booked.", error);
    }
}
