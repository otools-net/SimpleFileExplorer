namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>When a schedule runs, as <see cref="ScheduleCalculator"/> reads it.</summary>
/// <param name="Kind">Once, every <paramref name="IntervalMinutes"/>, or weekly on <paramref name="Days"/>.</param>
/// <param name="StartUtc">The first run, and a weekly schedule's time of day.</param>
/// <param name="IntervalMinutes">The interval of <see cref="ScheduleKind.Interval"/>; none when 0 or less.</param>
/// <param name="Days">The days of <see cref="ScheduleKind.Weekly"/>, one bit per day from Sunday (bit 0).</param>
public sealed record Recurrence(ScheduleKind Kind, DateTime StartUtc, int IntervalMinutes, int Days);
