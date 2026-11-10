using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using TrafficCourts.Staff.Service.Services;
using Xunit;

namespace TrafficCourts.Staff.Service.Test.Services;

public class AssignmentTimeoutsTest
{
    private static readonly TimeZoneInfo _pacific = ClockExtensions.VancouverTimeZoneInfo;
    private static readonly TimeZoneInfo _edmonton = TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton");

    [Fact]
    public void GetReleaseTs_returns_null_when_not_assigned()
    {
        Assert.Null(AssignmentTimeouts.GetReleaseTs(null, 30, _pacific));
    }

    [Theory]
    [InlineData("2025-12-10T10:05:30", 30, "2025-12-10T10:35:30-08:00")] // PST, before permanent daylight time
    [InlineData("2026-07-10T10:05:30", 30, "2026-07-10T10:35:30-07:00")]
    [InlineData("2026-11-10T10:05:30", 30, "2026-11-10T10:35:30-07:00")] // permanent daylight time
    [InlineData("2026-11-10T23:50:00", 30, "2026-11-11T00:20:00-07:00")] // crosses midnight
    public void GetReleaseTs_adds_timeout_in_pacific_time(string assigned, int minutes, string expected)
    {
        var actual = AssignmentTimeouts.GetReleaseTs(DateTime.Parse(assigned), minutes, _pacific);

        Assert.Equal(DateTimeOffset.Parse(expected), actual);
        Assert.Equal(DateTimeOffset.Parse(expected).Offset, actual!.Value.Offset);
    }

    [Fact]
    public void GetReleaseTs_converts_to_users_time_zone()
    {
        // assigned 10:05 Pacific (-7) = 11:05 Mountain Daylight (-6)
        var actual = AssignmentTimeouts.GetReleaseTs(new DateTime(2027, 7, 10, 10, 5, 0), 30, _edmonton);

        Assert.Equal(new DateTimeOffset(2027, 7, 10, 11, 35, 0, TimeSpan.FromHours(-6)), actual);
        Assert.Equal(TimeSpan.FromHours(-6), actual!.Value.Offset);
    }

    [Fact]
    public void GetReleaseTs_crosses_fall_back_as_elapsed_time()
    {
        // 2025-11-02 00:50 PDT + 90 min = 01:20 PST, not 02:20 (clocks fell back from 02:00 PDT to 01:00 PST)
        var actual = AssignmentTimeouts.GetReleaseTs(new DateTime(2025, 11, 2, 0, 50, 0), 90, _pacific);

        Assert.Equal(new DateTimeOffset(2025, 11, 2, 1, 20, 0, TimeSpan.FromHours(-8)), actual);
        Assert.Equal(TimeSpan.FromHours(-8), actual!.Value.Offset);
    }

    [Fact]
    public void FromConfiguration_defaults_to_30_minutes()
    {
        var configuration = new ConfigurationBuilder().Build();

        var timeouts = AssignmentTimeouts.FromConfiguration(configuration);

        Assert.Equal(30, timeouts.DisputeMinutes);
        Assert.Equal(30, timeouts.JJDisputeMinutes);
    }

    [Fact]
    public void FromConfiguration_reads_separate_settings()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UNASSIGN_DISPUTES_TIMEOUT_MINUTES"] = "15",
                ["UNASSIGN_JJDISPUTES_TIMEOUT_MINUTES"] = "45",
            })
            .Build();

        var timeouts = AssignmentTimeouts.FromConfiguration(configuration);

        Assert.Equal(15, timeouts.DisputeMinutes);
        Assert.Equal(45, timeouts.JJDisputeMinutes);
    }
}
