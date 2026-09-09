using EducationAssistant.Application.Abstractions;
using EducationAssistant.Domain.Labs;

namespace EducationAssistant.Application.Analytics.Teacher;

public static class DeadlineCalculator
{
    // Component-aware deadline statuses (per task19 §8).
    public const string StatusCompletedOnTime = "completed_on_time";
    public const string StatusCompletedLate = "completed_late";
    public const string StatusPartiallyCompletedOnTime = "partially_completed_on_time";
    public const string StatusPartiallyCompletedLate = "partially_completed_late";
    public const string StatusOverdueNotCompleted = "overdue_not_completed";
    public const string StatusNotDueYetNotCompleted = "not_due_yet_not_completed";
    public const string StatusNoDeadline = "no_deadline";

    /// <summary>Returns the number of started weeks past the deadline (ceil). Returns 0 if on time.</summary>
    public static int CalculateLateWeeks(DateTimeOffset submittedAt, DateTimeOffset deadline)
    {
        var delay = submittedAt - deadline;
        if (delay.Ticks <= 0) return 0;
        return (int)Math.Ceiling(delay.TotalDays / 7.0);
    }

    public static TeacherLabStudentDeadlineRowDto BuildStudentDeadlineRow(
        TeacherStudentInfo student,
        LaboratoryWork lab,
        bool codeEnabled,
        bool reportEnabled,
        IReadOnlyDictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent,
        DateTimeOffset now)
    {
        var deadline = lab.DeadlineUtc;

        var (codeStatus, codeLatest) = ComponentStatus(byStudentLabComponent, student.StudentId, lab.Id, LabComponentType.Code, codeEnabled);
        var (reportStatus, reportLatest) = ComponentStatus(byStudentLabComponent, student.StudentId, lab.Id, LabComponentType.Report, reportEnabled);

        // Latest activity across enabled components
        DateTimeOffset? lastSubmittedAt = null;
        if (codeLatest is not null) lastSubmittedAt = codeLatest;
        if (reportLatest is not null && (lastSubmittedAt is null || reportLatest > lastSubmittedAt)) lastSubmittedAt = reportLatest;

        // Attempt count: total over enabled components
        int attemptCount = 0;
        if (codeEnabled && byStudentLabComponent.TryGetValue((student.StudentId, lab.Id, LabComponentType.Code), out var codeSubs))
            attemptCount += codeSubs.Count;
        if (reportEnabled && byStudentLabComponent.TryGetValue((student.StudentId, lab.Id, LabComponentType.Report), out var reportSubs))
            attemptCount += reportSubs.Count;

        var status = DetermineSubmissionStatus(codeEnabled, codeStatus, reportEnabled, reportStatus, deadline, lastSubmittedAt, now);

        int delayDays = 0, delayWeeks = 0;
        if (lastSubmittedAt.HasValue && deadline.HasValue && lastSubmittedAt.Value > deadline.Value)
        {
            var delay = lastSubmittedAt.Value - deadline.Value;
            delayDays = (int)Math.Ceiling(delay.TotalDays);
            delayWeeks = CalculateLateWeeks(lastSubmittedAt.Value, deadline.Value);
        }

        return new TeacherLabStudentDeadlineRowDto(
            student.StudentId, student.FullName, status, deadline, lastSubmittedAt,
            attemptCount, delayDays, delayWeeks,
            codeEnabled, reportEnabled, codeStatus, reportStatus);
    }

    public static TeacherLabDeadlineSummaryDto BuildDeadlineSummary(
        IReadOnlyList<TeacherLabStudentDeadlineRowDto> rows, int totalStudents)
    {
        var fullySubmitted = rows.Count(r =>
            r.SubmissionStatus is StatusCompletedOnTime or StatusCompletedLate);
        var partial = rows.Count(r =>
            r.SubmissionStatus is StatusPartiallyCompletedOnTime or StatusPartiallyCompletedLate);
        var notSubmitted = totalStudents - fullySubmitted - partial;
        var onTime = rows.Count(r =>
            r.SubmissionStatus is StatusCompletedOnTime or StatusPartiallyCompletedOnTime);
        var late = rows.Count(r =>
            r.SubmissionStatus is StatusCompletedLate or StatusPartiallyCompletedLate);
        var overdueNotSubmitted = rows.Count(r => r.SubmissionStatus == StatusOverdueNotCompleted);
        var notDueYet = rows.Count(r => r.SubmissionStatus == StatusNotDueYetNotCompleted);

        var anySubmitted = fullySubmitted + partial;
        var delayDays = rows.Where(r => r.DelayDays > 0).Select(r => (double)r.DelayDays).ToList();
        var delayWeeks = rows.Where(r => r.DelayWeeks > 0).Select(r => (double)r.DelayWeeks).ToList();

        return new TeacherLabDeadlineSummaryDto(
            totalStudents,
            fullySubmitted,
            partial,
            notSubmitted,
            onTime,
            late,
            overdueNotSubmitted,
            notDueYet,
            totalStudents > 0 ? Math.Round((double)anySubmitted / totalStudents, 2) : 0,
            anySubmitted > 0 ? Math.Round((double)onTime / anySubmitted, 2) : 0,
            anySubmitted > 0 ? Math.Round((double)late / anySubmitted, 2) : 0,
            delayDays.Count > 0 ? Math.Round(delayDays.Average(), 1) : null,
            delayWeeks.Count > 0 ? Math.Round(delayWeeks.Average(), 1) : null,
            rows.Count > 0 ? Math.Round(rows.Average(r => r.AttemptCount), 1) : 0);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns: (status, latestCompletedAtUtc).
    /// status is "not_started" | "processing" | "failed" | "completed", or null if disabled.
    /// </summary>
    private static (string? Status, DateTimeOffset? LastSubmittedAtUtc) ComponentStatus(
        IReadOnlyDictionary<(int StudentId, int LabId, LabComponentType Component), List<LabSubmission>> byStudentLabComponent,
        int studentId, int labId, LabComponentType component, bool enabled)
    {
        if (!enabled) return (null, null);
        if (!byStudentLabComponent.TryGetValue((studentId, labId, component), out var subs) || subs.Count == 0)
            return ("not_started", null);

        // subs ordered desc by created
        var latest = subs[0];
        var latestTime = latest.CompletedAtUtc ?? latest.CreatedAtUtc;

        // Has any completed?
        var hasCompleted = subs.Any(s => s.Status == LabSubmissionStatus.Completed);
        var status = hasCompleted ? "completed"
            : latest.Status switch
            {
                LabSubmissionStatus.Processing => "processing",
                LabSubmissionStatus.Failed => "failed",
                _ => "not_started",
            };
        return (status, latestTime);
    }

    private static string DetermineSubmissionStatus(
        bool codeEnabled, string? codeStatus,
        bool reportEnabled, string? reportStatus,
        DateTimeOffset? deadline,
        DateTimeOffset? lastSubmittedAt,
        DateTimeOffset now)
    {
        if (deadline is null) return StatusNoDeadline;

        var enabledCount = (codeEnabled ? 1 : 0) + (reportEnabled ? 1 : 0);
        var completedCount = (codeEnabled && codeStatus == "completed" ? 1 : 0)
                             + (reportEnabled && reportStatus == "completed" ? 1 : 0);

        if (completedCount == 0)
            return now > deadline.Value ? StatusOverdueNotCompleted : StatusNotDueYetNotCompleted;

        var late = lastSubmittedAt.HasValue && lastSubmittedAt.Value > deadline.Value;
        if (completedCount == enabledCount)
            return late ? StatusCompletedLate : StatusCompletedOnTime;

        return late ? StatusPartiallyCompletedLate : StatusPartiallyCompletedOnTime;
    }
}
