using TrustCabinet.Domain.Entities;
using TrustCabinet.Domain.Enums;
using TrustCabinet.Domain.Meetings;

namespace TrustCabinet.Web.Tests.Meetings;

public sealed class MeetingSubmissionReadinessTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 1, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset BeforeStart = Start.AddDays(-1);

    [Fact]
    public void Submission_readiness_does_not_depend_on_agenda_content()
    {
        var meeting = new Meeting
        {
            Title = "Giao ban tuần",
            Status = MeetingStatus.Rejected,
            Sensitivity = Sensitivity.Normal,
            Mode = MeetingMode.Online,
            PlannedStartTime = Start,
            PlannedEndTime = Start.AddHours(1),
            CreatedById = Guid.CreateVersion7(),
        };
        Assert.Empty(MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart));
        meeting.AgendaItems.Add(new AgendaItem { Title = " " });
        Assert.Empty(MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart));
    }

    [Fact]
    public void Submission_readiness_requires_a_valid_planned_schedule()
    {
        var meeting = new Meeting
        {
            Title = "Giao ban tuần",
            Status = MeetingStatus.Draft,
            Sensitivity = Sensitivity.Normal,
            Mode = MeetingMode.InPerson,
            CreatedById = Guid.CreateVersion7(),
        };

        var missing = MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart);
        Assert.Contains("plannedStartTime", missing.Keys);
        Assert.Contains("plannedEndTime", missing.Keys);

        meeting.PlannedStartTime = Start;
        meeting.PlannedEndTime = Start;
        Assert.Equal(
            "Thời gian kết thúc phải sau thời gian bắt đầu.",
            MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart)["plannedEndTime"]);
    }

    [Fact]
    public void Meeting_readiness_reuses_information_rules_and_keeps_optional_fields_optional()
    {
        var meeting = new Meeting
        {
            Title = "  Giao ban tuần  ",
            Description = string.Empty,
            Status = MeetingStatus.Draft,
            Sensitivity = Sensitivity.Normal,
            Mode = MeetingMode.Online,
            Location = string.Empty,
            PlannedStartTime = Start,
            PlannedEndTime = Start.AddHours(1),
            CreatedById = Guid.CreateVersion7(),
            AgendaItems =
            [
                new AgendaItem
                {
                    Position = 1,
                    Title = "Báo cáo",
                    PresenterId = Guid.CreateVersion7(),
                },
            ],
        };

        Assert.Empty(MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart));

        meeting.Title = " ";
        meeting.Sensitivity = (Sensitivity)999;
        meeting.Description = new string('x', 4001);
        meeting.OnlineLink = new string('l', 1001);
        var invalid = MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart);

        Assert.Contains("title", invalid.Keys);
        Assert.Contains("sensitivity", invalid.Keys);
        Assert.Contains("description", invalid.Keys);
        Assert.Contains("onlineLink", invalid.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Submission_readiness_refuses_a_start_that_is_now_or_already_past(int minutesAfterStart)
    {
        var meeting = new Meeting
        {
            Title = "Giao ban tuần",
            Status = MeetingStatus.Draft,
            Sensitivity = Sensitivity.Normal,
            Mode = MeetingMode.InPerson,
            PlannedStartTime = Start,
            PlannedEndTime = Start.AddHours(1),
            CreatedById = Guid.CreateVersion7(),
        };

        var errors = MeetingSubmissionReadinessRules.Validate(meeting, Start.AddMinutes(minutesAfterStart));

        Assert.Equal("Thời gian bắt đầu phải sau thời điểm hiện tại.", Assert.Single(errors).Value);
        Assert.Equal("plannedStartTime", errors.Keys.Single());
        Assert.Empty(MeetingSubmissionReadinessRules.Validate(meeting, Start.AddTicks(-1)));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("ftp://meet.example.com/room")]
    [InlineData("meet.example.com/room")]
    public void Submission_readiness_refuses_a_stored_online_link_that_is_not_http_or_https(string link)
    {
        var meeting = new Meeting
        {
            Title = "Giao ban tuần",
            Status = MeetingStatus.Draft,
            Sensitivity = Sensitivity.Normal,
            Mode = MeetingMode.Online,
            OnlineLink = link,
            PlannedStartTime = Start,
            PlannedEndTime = Start.AddHours(1),
            CreatedById = Guid.CreateVersion7(),
        };

        Assert.Equal(
            "Link họp trực tuyến phải là địa chỉ http hoặc https.",
            MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart)["onlineLink"]);

        meeting.OnlineLink = "https://meet.example.com/room?id=1";
        Assert.Empty(MeetingSubmissionReadinessRules.Validate(meeting, BeforeStart));
    }
}
