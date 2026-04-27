namespace IESEnterprise.Platform.SharedKernel.Domain.ValueObjects;

/// <summary>
/// Represents an inclusive date range with a defined start and end.
/// Used for contract periods, campaign durations, fiscal periods,
/// validity windows, and employment periods throughout the platform.
/// </summary>
public sealed record DateRange
{
    /// <summary>The inclusive start date of the range.</summary>
    public DateOnly Start { get; }

    /// <summary>The inclusive end date of the range.</summary>
    public DateOnly End { get; }

    /// <summary>
    /// Initialises a DateRange.
    /// </summary>
    /// <param name="start">The inclusive start date.</param>
    /// <param name="end">The inclusive end date. Must be on or after start.</param>
    public DateRange(DateOnly start, DateOnly end)
    {
        if (end < start)
            throw new ArgumentException(
                $"End date ({end:yyyy-MM-dd}) cannot be before start date ({start:yyyy-MM-dd}).",
                nameof(end));

        Start = start;
        End = end;
    }

    /// <summary>Creates a single-day range.</summary>
    public static DateRange SingleDay(DateOnly date) => new(date, date);

    /// <summary>Creates a range starting today (UTC date) with a specified end.</summary>
    public static DateRange From(DateOnly start, DateOnly end) => new(start, end);

    /// <summary>The number of calendar days in the range (inclusive of both ends).</summary>
    public int DurationInDays => End.DayNumber - Start.DayNumber + 1;

    /// <summary>Returns true when this range contains the specified date.</summary>
    public bool Contains(DateOnly date) => date >= Start && date <= End;

    /// <summary>Returns true when this range overlaps with another range.</summary>
    public bool Overlaps(DateRange other) => Start <= other.End && End >= other.Start;

    /// <summary>Returns true when this range is entirely within another range.</summary>
    public bool IsWithin(DateRange other) => Start >= other.Start && End <= other.End;

    /// <summary>Returns true when the range is a single day.</summary>
    public bool IsSingleDay => Start == End;

    /// <inheritdoc />
    public override string ToString() => $"{Start:yyyy-MM-dd} → {End:yyyy-MM-dd}";
}
