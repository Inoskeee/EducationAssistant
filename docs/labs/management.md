# Labs Management — Teacher Create/Edit (task9.md)

## Teacher endpoints

- `POST /api/labs` (Teacher/Admin) — `multipart/form-data`: `title`, `description`, `streamId`, `maxAttempts`, `deadlineUtc?`, `assignmentFile`. Returns `201 Created` + `{ ok, reason, labId }`.
- `GET /api/labs/teacher` (Teacher/Admin) — all labs with stream codes, attempt defaults, assignment-file flag.
- `GET /api/labs/{labId}/teacher-detail` (Teacher/Admin) — single lab for pre-filling the edit form; includes stream assignments.
- `PUT /api/labs/{labId}` (Teacher/Admin) — same form fields as POST; `assignmentFile` is optional (`null` = keep existing).
- `GET /api/labs/{labId}/assignment-file` — download the teacher's assignment file; student access requires lab assigned to their stream, teachers/admins always allowed.

## Student GET /api/labs changes

`GET /api/labs` requires auth and is student-filtered: only labs whose `LaboratoryWorkStreamAssignment` matches the student's `StreamId`. Response includes per-lab attempt info: `attemptsUsed`, `attemptsAllowed`, `remainingAttempts`, `canSubmit`. Teacher/Admin role gets the full unfiltered list.

`GetStudentLabWorksQuery` computes `attemptsAllowed = lab.DefaultMaxAttempts + (LabAttemptAllowance.ExtraAttempts ?? 0)` for each lab.

## Attempt limit enforcement

In `AnalyzeLabCommandHandler` (inside the serializable transaction): if `attemptsUsed >= attemptsAllowed` → returns `attempt_limit_reached` immediately without creating a submission. Frontend shows a block message and disables the upload control.

## Rich text editor

`TeacherLabCreateComponent` uses **ngx-quill** (Quill) for the description field. Description is stored as HTML. The student view renders it via `[innerHTML]` with Angular's built-in DOM sanitization.

## Lab Deadlines (task7.md)

- `LaboratoryWork` has an optional `DateTimeOffset? DeadlineUtc` field. Nullable = no deadline, no penalty applies.
- Migration `20260322000000_AddLabDeadline`: adds `deadline_utc` column to `laboratory_work`.
- `LabWorkDto` now includes `DeadlineUtc` (returned by `GET /api/labs`).
- **Penalty rule**: `ceil(daysLate / 7)` weeks late = penalty points deducted. `adjustedScore = max(0, rawScore - penalty)`. Raw score is unchanged.
- **Submission statuses**: `on_time`, `late_submitted`, `overdue_not_submitted`, `not_due_yet_not_submitted`, `no_deadline`. Logic in `DeadlineCalculator` static class (`Application/Analytics/Teacher/`).

## MediatR commands/queries (`Application/Labs/`)

- `CreateLaboratoryWorkCommand` / `CreateLaboratoryWorkCommandHandler`
- `UpdateLaboratoryWorkCommand` / `UpdateLaboratoryWorkCommandHandler`
- `GetLabForTeacherQuery` / `GetLabForTeacherQueryHandler`
- `GetStudentLabWorksQuery` / `GetStudentLabWorksQueryHandler`
- `GetTeacherLabWorksQuery` / `GetTeacherLabWorksQueryHandler`

## Repository extensions

`ILaboratoryWorkRepository` gained: `GetByIdWithDetailsAsync` (tracked, includes StreamAssignments + AssignmentFile, for updates), `GetByIdForTeacherAsync` (AsNoTracking + Stream nav, for edit form), `GetAllActiveByStreamAsync`, `GetAllForTeacherAsync`, `RemoveStreamAssignments`, `AddStreamAssignment`, `AddAssignmentFile`.
