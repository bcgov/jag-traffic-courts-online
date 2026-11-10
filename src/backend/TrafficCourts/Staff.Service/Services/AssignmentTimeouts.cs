namespace TrafficCourts.Staff.Service.Services;

/// <summary>
/// How long a staff assignment lasts before the oracle-data-api unassign jobs clear it.
/// Reads the same settings as oracle-data-api so both services agree.
/// </summary>
public class AssignmentTimeouts
{
    public const int DefaultMinutes = 30;

    /// <summary>OCCAM dispute assignment (<c>OCCAM_DISPUTES.USER_ASSIGNED_DTM</c>).</summary>
    public int DisputeMinutes { get; init; } = DefaultMinutes;

    /// <summary>TCO dispute VTC assignment (<c>TCO_DISPUTES.VTC_ASSIGNED_DTM</c>).</summary>
    public int JJDisputeMinutes { get; init; } = DefaultMinutes;

    public static AssignmentTimeouts FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return new AssignmentTimeouts
        {
            DisputeMinutes = configuration.GetValue("UNASSIGN_DISPUTES_TIMEOUT_MINUTES", DefaultMinutes),
            JJDisputeMinutes = configuration.GetValue("UNASSIGN_JJDISPUTES_TIMEOUT_MINUTES", DefaultMinutes),
        };
    }

    /// <summary>
    /// Returns when an assignment is expected to be released, in the user's time zone.
    /// The unassign job's schedule is not taken into account, so the actual release can be up to one run interval later.
    /// </summary>
    /// <param name="assignedTs">The assigned timestamp as stored by the database (Pacific wall-clock time, <c>SYSDATE</c>).</param>
    /// <param name="timeoutMinutes">The assignment timeout.</param>
    /// <param name="timeZone">The user's time zone.</param>
    public static DateTimeOffset? GetReleaseTs(DateTime? assignedTs, int timeoutMinutes, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        if (assignedTs is null)
        {
            return null;
        }

        var assigned = DateTime.SpecifyKind(assignedTs.Value, DateTimeKind.Unspecified);
        var pacific = new DateTimeOffset(assigned, ClockExtensions.VancouverTimeZoneInfo.GetUtcOffset(assigned));

        return TimeZoneInfo.ConvertTime(pacific.AddMinutes(timeoutMinutes), timeZone);
    }
}
