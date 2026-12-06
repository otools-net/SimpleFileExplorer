using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Timeline;

/// <summary>The dated pictures and videos of one month in a timeline.</summary>
/// <param name="Year">The year, on the cameras' clocks.</param>
/// <param name="Month">The month, 1 to 12.</param>
/// <param name="Count">How many pictures and videos were taken that month.</param>
/// <param name="After">
/// The <c>after</c> cursor of a search sorted by date taken, newest first (<c>sort=taken&amp;desc=true</c>), whose
/// first page starts with this month.
/// </param>
public sealed record TimelineMonth(int Year, int Month, int Count, string After);

/// <summary>
/// How many pictures and videos of a scope (a folder and everything below it, or a search there) were taken each
/// month, newest month first, and how many have no date taken: the timeline sizes itself from them before loading.
/// </summary>
/// <param name="Months">The months that have any, newest first.</param>
/// <param name="Undated">How many pictures and videos have no date taken (listed after the dated ones).</param>
/// <param name="UndatedAfter">The <c>after</c> cursor whose first page starts with the undated ones.</param>
public sealed record TimelineBuckets(IReadOnlyList<TimelineMonth> Months, int Undated, string UndatedAfter);

/// <summary>The pictures and videos taken on a day of the year, in one earlier year.</summary>
/// <param name="Year">The year they were taken.</param>
/// <param name="Count">How many were taken that day that year.</param>
/// <param name="Items">The first of them in the order they were taken, at most the route's number per year.</param>
public sealed record OnThisDayYear(int Year, int Count, IReadOnlyList<LibraryItem> Items);

/// <summary>The pictures and videos taken on a day of the year in the years before it, newest year first.</summary>
/// <param name="Month">The month of the day asked about.</param>
/// <param name="Day">Its day of the month.</param>
/// <param name="Years">The earlier years that have any, newest first, at most <see cref="TimelineService.MaxYears"/>.
/// </param>
public sealed record OnThisDay(int Month, int Day, IReadOnlyList<OnThisDayYear> Years);
