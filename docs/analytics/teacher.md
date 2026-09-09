# Teacher Analytics (task6.md + task7.md deadlines)

## Domain & migrations

- Domain entity `TeacherStudentGroupAssignment` (many-to-many Teacher ↔ StudentGroup) in `src/Domain/Education/`.
- Migration `20260321000000_AddTeacherGroupAssignments`: table `teacher_student_group_assignments` with unique index `(teacher_user_id, student_group_id)`.

## Application

- `ITeacherAssignmentRepository` in `Application/Abstractions/` with records `TeacherGroupInfo` and `TeacherStudentInfo`.
- `ILabSubmissionRepository` extended with `GetAllCompletedWithResultByStudentsAsync(IReadOnlyCollection<int>)` for bulk group queries.
- `AnalyticsHelper` static class in `Application/Analytics/` — shared logic: `PickBest`, `BuildSummary`, `BuildInsights`, `ParseReteachTopics`, `StripMarkdownFences`. `GetMyAnalyticsQueryHandler` refactored to use it.
- Teacher MediatR queries in `Application/Analytics/Teacher/`:
  - `GetTeacherGroupsQuery` → list of assigned groups with student counts
  - `GetTeacherGroupStudentsQuery` → students of a group (sorted Surname/Name/Patronymic), returns `Forbidden` flag
  - `GetTeacherGroupAnalyticsQuery` → aggregate analytics (per-lab averages, student risk rows, group insights with `ReteachTopics`)
  - `GetTeacherStudentAnalyticsQuery` → individual analytics + `TeacherStudentComparisonDto` vs group average

## Endpoints

`AnalyticsController` extended with 4 teacher endpoints (all under `[Authorize]`):

- `GET /api/analytics/teacher/groups` — assigned groups with student counts
- `GET /api/analytics/teacher/groups/{groupId}/students` — sorted student list (Surname/Name/Patronymic)
- `GET /api/analytics/teacher/groups/{groupId}` — group aggregate analytics
- `GET /api/analytics/teacher/groups/{groupId}/students/{studentId}` — individual student analytics with group comparison

All return 403 if teacher not assigned to the requested group.

## Risk levels & JSON parsing

- Risk level rule: `high` (score<5 OR many high issues OR down trend), `medium`, `low`, `none` (no submissions).
- `AnalyticsHelper` JSON parsing looks for `analytics` at root first; falls back to `student_view.analytics`. `StripMarkdownFences` handles AI responses that wrap JSON in ` ```json ` fences.

## Frontend

`TeacherAnalyticsComponent` (standalone) — filter panel with group selector, mode toggle (По группе / По студенту), searchable student dropdown.

- Group view: summary cards, SVG progress chart, score breakdown, issues bars, students table with risk badges, group insights.
- Student view: summary cards, progress chart with group-average overlay (dashed grey line), score breakdown, comparison table with delta coloring, individual insights.
- `InternalApiService` teacher methods: `getTeacherAnalyticsGroups()`, `getTeacherGroupStudents(groupId)`, `getTeacherGroupAnalytics(groupId)`, `getTeacherStudentAnalytics(groupId, studentId)`.
- `AnalyticsComponent` detects `AuthService.isTeacher()` and renders `<ea-teacher-analytics>` instead of personal analytics.
- Access control: all teacher endpoints verify `IsTeacherAssignedToGroupAsync`; student endpoint additionally checks student is in the group.

## Lab Deadlines & Deadline Analytics (task7.md)

- `LaboratoryWork.DeadlineUtc` is optional (nullable = no penalty). See [Labs Management](../labs/management.md).
- **Penalty rule**: `ceil(daysLate / 7)` weeks late = penalty points deducted. `adjustedScore = max(0, rawScore - penalty)`. Raw score is unchanged.
- **Submission statuses**: `on_time`, `late_submitted`, `overdue_not_submitted`, `not_due_yet_not_submitted`, `no_deadline`. Logic in `DeadlineCalculator` (`Application/Analytics/Teacher/`).
- **Teacher analytics accepts optional `?labId` query param** on both group and student endpoints:
  - `GET /api/analytics/teacher/groups/{groupId}?labId={labId}` — when `labId` provided, response includes `SelectedLab`, `DeadlineSummary`, `DeadlineStudents` blocks.
  - `GET /api/analytics/teacher/groups/{groupId}/students/{studentId}?labId={labId}` — when `labId` provided, response includes `SelectedLab`, `SelectedLabSubmission` block with student+lab deadline details.
- Without `labId`, all existing teacher analytics behavior is unchanged.
- **4 filter modes** — group only / group+lab / group+student / group+lab+student — all handled by the same endpoints.
- Frontend `TeacherAnalyticsComponent`: lab selector dropdown (loads from `GET /api/labs`), deadline summary cards + student table in group+lab mode, `TeacherStudentLabDeadlineDto` card in student+lab mode.
- `InternalApiService`: `getTeacherGroupAnalytics(groupId, labId?)` and `getTeacherStudentAnalytics(groupId, studentId, labId?)`.
