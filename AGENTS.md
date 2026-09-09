# AGENTS.md

This file provides guidance to Codex (Codex.ai/code) when working with code in this repository.

## Commands

### Backend (.NET 8)

```bash
dotnet build                                                  # Build solution
dotnet run --project src/InternalApi                         # Run API (http://localhost:5033)
dotnet test                                                   # Run all tests (no test projects exist yet)
dotnet ef database update --project src/Infrastructure.Migrations  # Apply DB migrations
dotnet ef migrations add <Name> --project src/Infrastructure.Migrations --startup-project src/Infrastructure.Migrations  # Add migration (use Infrastructure.Migrations as startup-project — InternalApi lacks EF Design)
```

### Frontend (Angular 17)

```bash
cd src/EducationAssistant.FE/client
npm install          # Install dependencies
npm start            # Dev server (http://localhost:5034), proxies /api to localhost:5033
npm run build        # Production build → outputs to ../wwwroot/browser
npm run build:prod   # Optimized production build
npm test             # Run Jasmine/Karma tests
```

Running `dotnet build` on `EducationAssistant.FE.csproj` automatically runs `npm install` and `npm run build` via MSBuild targets.

Swagger UI (dev only): `http://localhost:5033/swagger`. Health check: `GET http://localhost:5033/health`.

## Architecture

Clean Architecture full-stack app: .NET 8 API + Angular 17 frontend.

### Backend Layer Dependency

```
InternalApi → Application → Infrastructure → Domain
```

- **Domain** (`src/Domain`): Entities and enums only. No external dependencies.
- **Application** (`src/Application`): MediatR CQRS handlers + all interfaces (`IUserRepository`, `ILabAnalyzer`, `ILabSubmissionRepository`, `ILaboratoryWorkRepository`, `IUnitOfWork`, etc.). Interfaces are owned here; implementations live in outer layers.
- **Infrastructure** (`src/Infrastructure`): EF Core `EducationAssistantDbContext`, repository implementations, `Pbkdf2PasswordHasher`. PostgreSQL with snake_case column naming.
- **Infrastructure.Migrations** (`src/Infrastructure.Migrations`): Separate EF migrations project; requires `--startup-project src/Infrastructure.Migrations` (not `src/InternalApi` — InternalApi lacks EF Design reference).
- **InternalApi** (`src/InternalApi`): ASP.NET Core host. Controllers call `_mediator.Send()` only — no business logic. Also owns `OpenAiLabAnalyzer` (implements `ILabAnalyzer` via `IChatClient`) and `JwtAccessTokenProvider`.

### Domain Entities

- `User` — `int` PK, `UserRole` enum (Student, Teacher, Admin, None)
- `LaboratoryWork` — `int` PK (identity), `Number` (unique int), `Title`, optional `Description` (HTML rich text), `IsActive`, `DeadlineUtc` (nullable), `DefaultMaxAttempts` (int > 0, default 3), nav → `StreamAssignments` (list of `LaboratoryWorkStreamAssignment`), optional nav → `AssignmentFile`. Domain methods: `Update(title, description, deadlineUtc, maxAttempts)`.
- `LaboratoryWorkStreamAssignment` — many-to-many lab↔stream; `LaboratoryWorkId` + `StreamId` + `AssignedAtUtc`; unique index on pair.
- `LaboratoryWorkAssignmentFile` — 1:1 with `LaboratoryWork`; `FileName`, `ContentType`, `SizeBytes`, `Content` (`byte[]`), `UploadedAtUtc`. Domain method: `Replace(...)`.
- `LabAttemptAllowance` — per-student extra attempts override; `LaboratoryWorkId` + `StudentUserId` + `ExtraAttempts` + `Reason` + `CreatedByUserId`; unique on (lab, student). No UI yet — domain/DB ready for future.
- `LabSubmission` — `int` PK (identity), FK to `LaboratoryWork` (int) and `StudentUserId` (int), `AttemptNumber`, `OriginalFileName`, `ContentType`, `FileSizeBytes`, `Status` (enum: Processing/Completed/Failed stored as string), `ErrorMessage`, `CreatedAtUtc`, `CompletedAtUtc` (nullable), optional nav → `LabSubmissionResult`. Domain methods: `Complete(completedAt)`, `Fail(errorMessage)`.
- `LabSubmissionResult` — `int` PK (identity), 1-to-1 with `LabSubmission`, stores `ResultJson` as `jsonb`, plus extracted columns: `SchemaVersion`, `Language`, `DocumentTitle`, `AnalyzedAtUtc`, scores (`ScoresOverall/Report/Code/Readability/Correctness/Architecture/Testing`), issue counts (`IssuesTotal/High/Medium/Low`), `RecommendationsTotal`

### Frontend (Angular 17 Standalone — no NgModules)

- **`app/core/`**: `AuthService` (signal-based auth state), `InternalApiService` (typed HTTP client), `authInterceptor` (auto-attaches JWT), `auth.guard.ts`, `role.guard.ts`.
- **`app/features/`**: `login/`, `home/` (shell layout with sidebar nav), `analytics/`, `labs/`.
- `HomeComponent` is the authenticated shell — contains the topbar, sidebar nav, and `<router-outlet>`. Sub-routes (labs, analytics) render inside it.
- `HomeIndexComponent` is the empty-template default child of `/` — redirects Teacher → `/analytics`, all others → `/labs`.
- `LabsComponent` is a single-component multi-view: `view` signal toggles between `'list'`, `'lab-detail'`, and `'submission-detail'`.
- Routes: `/login` (guest-only), `/` → `HomeComponent` (authenticated shell), `/labs` (authenticated), `/labs/create` (teacher/admin), `/labs/edit/:id` (teacher/admin), `/analytics` (authenticated — all roles).
- `TeacherLabCreateComponent` is used for both create and edit — detects edit mode via `:id` route param, loads existing lab data, and patches the form.
- JWT token in `localStorage` key `ea.auth.token`; user object in `ea.auth.user`.

### Authentication

1. `POST /api/auth/login` → validates PBKDF2 hash → returns signed JWT.
2. `authInterceptor` attaches `Authorization: Bearer <token>` to all requests.
3. `ClaimTypes.NameIdentifier` (mapped) or `sub` (raw) claim holds the integer user ID; parsed in controllers via `int.TryParse`.

### Database

PostgreSQL 12+ on `localhost:5432`, database `educationassistant`, user `postgres:postgres`. All tables use snake_case column names. Serializable transactions are used when computing `AttemptNumber` to ensure correctness under concurrency (`IUnitOfWork.ExecuteInSerializableTransactionAsync`).

## Labs Feature (AI Analysis)

- `GET /api/labs` — list active lab works (no auth required)
- `GET /api/labs/{labId:int}/submissions` — submissions for current user + lab (returns 401 if no JWT)
- `GET /api/labs/submissions/{submissionId:int}` — submission detail with full result JSON (returns 401 if no JWT)
- `POST /api/labs/{labId:int}/analyze` — `multipart/form-data`, field `file`, max 10 MB; returns `{ ok, resultJson, error, submissionId }` (returns 401 if no JWT)

Note: `[Authorize]` is commented out on `LabsController`; each endpoint manually calls `GetCurrentUserId()` and returns 401 if the claim is absent.

`AnalyzeLabCommand` fields: `FileBytes`, `MediaType` (file's `ContentType`), `StudentUserId`, `LaboratoryWorkId`, `OriginalFileName`, `FileSizeBytes`. `MediaType` is passed through to `ILabAnalyzer.AnalyzeAsync` to let the AI handle different file formats.

`AnalyzeLabCommandHandler` flow:
1. Opens a serializable transaction to atomically compute `AttemptNumber` and create a `LabSubmission` in `Processing` status.
2. Calls `ILabAnalyzer.AnalyzeAsync` (OpenAI) outside the transaction.
3. Parses the returned JSON via `ParseAndCreateResult`. If `JsonDocument.Parse` throws `JsonException` (malformed JSON), marks submission `Failed`. Field extraction inside the parser is tolerant (catches exceptions, logs warnings). On success saves `LabSubmissionResult` and marks submission `Completed`.
4. On AI exception → marks submission `Failed` via `submission.Fail(ex.Message)`.

**IChatClient** registered in `Program.cs` via `Microsoft.Extensions.AI.OpenAI` (`OpenAIClient.GetChatClient().AsIChatClient()`) with `ChatClientBuilder.UseLogging()`.

Config keys: `OpenAI:ApiKey`, `OpenAI:Model` (default `o4-mini`).

**Prompt schema version: 1.2** (task3.md). New vs v1.1: `meta` gets `assignment_hint`/`attempt_hint`; `scores` gains `testing`; old `metrics` block replaced by `code_metrics`/`report_metrics`/`testing_metrics`/`teacher_summary`.

**File format handling in `OpenAiLabAnalyzer`:**
- `application/pdf` → sent as `DataContent` (binary) directly to the model
- `application/vnd.openxmlformats-officedocument.wordprocessingml.document` → text extracted via `DocumentFormat.OpenXml` (`WordprocessingDocument.Open`)
- Anything else → decoded as UTF-8 text

## Education Structure Feature (Streams & Groups)

- Domain entities `Stream` and `StudentGroup` in `src/Domain/Education/`. `Stream` conflicts with `System.IO.Stream` — use `using AcademicStream = EducationAssistant.Domain.Education.Stream;` in files that reference it.
- **Invariants**: Student must have exactly one `StreamId` + `StudentGroupId`; non-students must have both null. Enforced in `User.Create()` (domain), `RegisterUserCommandHandler` (application), and DB CHECK constraints.
- DB CHECK constraints (role stored as int — Student=1): `role <> 1 OR (stream_id IS NOT NULL AND student_group_id IS NOT NULL)` and `role = 1 OR (stream_id IS NULL AND student_group_id IS NULL)`.
- Migration `20260315120000_AddStreamsAndGroups` backfills existing students with an `UNASSIGNED` stream + `UNASSIGNED-1` group.
- New interfaces: `IStreamRepository`, `IStudentGroupRepository` in `Application/Abstractions/`.
- New Application queries/commands in `Application/Education/`: `GetStreamsQuery`, `GetStreamGroupsQuery`, `CreateStreamCommand`, `CreateStudentGroupCommand`.
- `RegisterUserCommand` gains `int? StreamId` and `int? StudentGroupId`; handler validates group belongs to stream. Error reasons: `stream_and_group_required_for_student`, `stream_not_found`, `group_not_found`, `group_does_not_belong_to_stream`.
- `AuthUserDto` (Login + Register) and API `UserDto` extended with `StreamId`, `StreamCode`, `StudentGroupId`, `StudentGroupCode`. `UserRepository.FindByEmailAsync` now includes nav props so login returns codes.
- `EducationStructureController` at `api/education`: `GET /streams`, `GET /streams/{id}/groups` (all authenticated); `POST /streams`, `POST /groups` (Teacher/Admin only, checked in controller).
- Frontend: `UserDto`, `StreamDto`, `StudentGroupDto`, `StreamWithGroupsDto` in `api.types.ts`; `getStreams()`, `getStreamGroups()`, `createStream()`, `createGroup()` in `InternalApiService`. Topbar shows `streamCode · studentGroupCode` for students.

## Analytics Feature

- `GET /api/analytics/me` — aggregated analytics for the currently authenticated student; returns HTTP 200 with empty `labs`/`summary`/`insights` if no completed submissions exist.
- `AnalyticsController` uses `[Authorize]`; gets `userId` from `ClaimTypes.NameIdentifier` / `sub` claim.
- MediatR query: `GetMyAnalyticsQuery(StudentUserId)` → `GetMyAnalyticsQueryHandler` in `Application/Analytics/`.
- Repository method: `ILabSubmissionRepository.GetAllCompletedWithResultByStudentAsync` — filters `Status=Completed` + `LaboratoryWork.IsActive`, includes both nav props, `AsNoTracking`.
- Best-attempt picker (deterministic tie-break): max `ScoresOverall` → min `IssuesHigh` → min `IssuesTotal` → latest `CompletedAtUtc`. Missing `ScoresOverall` treated as `-1`.
- Insights parsed from `ResultJson`: `analytics.code_metrics.language_constructs`, `analytics.issue_items`, `analytics.teacher_summary.next_topics_to_reteach`. Parsing is tolerant — a bad record is logged and skipped; the endpoint never returns 500 for malformed JSON.
- Response shape: `StudentAnalyticsResponse` with `Labs` (per-lab best attempt), `Summary` (`LabsCompleted`, `AverageOverall`, `TrendDelta`, `TrendLabel`), `Insights` (`RareConstructs`, `TopCodeIssues`, `TopReportIssues`, `GeneralRecommendations`). DTOs defined in `GetMyAnalyticsQuery.cs`.
- Frontend: `AnalyticsComponent` — SVG line chart (progress) + CSS stacked bar (issues by severity) computed as regular methods from signal data; all text in Russian.

## Teacher Analytics Feature (task6.md)

- Domain entity `TeacherStudentGroupAssignment` (many-to-many Teacher ↔ StudentGroup) in `src/Domain/Education/`.
- Migration `20260321000000_AddTeacherGroupAssignments`: table `teacher_student_group_assignments` with unique index `(teacher_user_id, student_group_id)`.
- `ITeacherAssignmentRepository` in `Application/Abstractions/` with records `TeacherGroupInfo` and `TeacherStudentInfo`.
- `ILabSubmissionRepository` extended with `GetAllCompletedWithResultByStudentsAsync(IReadOnlyCollection<int>)` for bulk group queries.
- `AnalyticsHelper` static class in `Application/Analytics/` — shared logic: `PickBest`, `BuildSummary`, `BuildInsights`, `ParseReteachTopics`, `StripMarkdownFences`. `GetMyAnalyticsQueryHandler` refactored to use it.
- Teacher MediatR queries in `Application/Analytics/Teacher/`:
  - `GetTeacherGroupsQuery` → list of assigned groups with student counts
  - `GetTeacherGroupStudentsQuery` → students of a group (sorted Surname/Name/Patronymic), returns `Forbidden` flag
  - `GetTeacherGroupAnalyticsQuery` → aggregate analytics (per-lab averages, student risk rows, group insights with `ReteachTopics`)
  - `GetTeacherStudentAnalyticsQuery` → individual analytics + `TeacherStudentComparisonDto` vs group average
- `AnalyticsController` extended with 4 teacher endpoints (all under `[Authorize]`):
  - `GET /api/analytics/teacher/groups` — assigned groups with student counts
  - `GET /api/analytics/teacher/groups/{groupId}/students` — sorted student list (Surname/Name/Patronymic)
  - `GET /api/analytics/teacher/groups/{groupId}` — group aggregate analytics
  - `GET /api/analytics/teacher/groups/{groupId}/students/{studentId}` — individual student analytics with group comparison
  - All return 403 if teacher not assigned to the requested group.
- Risk level rule: `high` (score<5 OR many high issues OR down trend), `medium`, `low`, `none` (no submissions).
- `AnalyticsHelper` JSON parsing looks for `analytics` at root first; falls back to `student_view.analytics`. `StripMarkdownFences` handles AI responses that wrap JSON in ` ```json ` fences.
- Frontend: `TeacherAnalyticsComponent` (standalone) — filter panel with group selector, mode toggle (По группе / По студенту), searchable student dropdown. Group view: summary cards, SVG progress chart, score breakdown, issues bars, students table with risk badges, group insights. Student view: summary cards, progress chart with group-average overlay (dashed grey line), score breakdown, comparison table with delta coloring, individual insights.
- `InternalApiService` teacher methods: `getTeacherAnalyticsGroups()`, `getTeacherGroupStudents(groupId)`, `getTeacherGroupAnalytics(groupId)`, `getTeacherStudentAnalytics(groupId, studentId)`.
- `AnalyticsComponent` detects `AuthService.isTeacher()` and renders `<ea-teacher-analytics>` instead of personal analytics.
- Access control: all teacher endpoints verify `IsTeacherAssignedToGroupAsync`; student endpoint additionally checks student is in the group.

## Lab Deadlines & Deadline Analytics (task7.md)

- `LaboratoryWork` has an optional `DateTimeOffset? DeadlineUtc` field. Nullable = no deadline, no penalty applies.
- Migration `20260322000000_AddLabDeadline`: adds `deadline_utc` column to `laboratory_work`.
- `LabWorkDto` now includes `DeadlineUtc` (returned by `GET /api/labs`).
- **Penalty rule**: `ceil(daysLate / 7)` weeks late = penalty points deducted. `adjustedScore = max(0, rawScore - penalty)`. Raw score is unchanged.
- **Submission statuses**: `on_time`, `late_submitted`, `overdue_not_submitted`, `not_due_yet_not_submitted`, `no_deadline`. Logic in `DeadlineCalculator` static class (`Application/Analytics/Teacher/`).
- **Teacher analytics now accepts optional `?labId` query param** on both group and student endpoints:
  - `GET /api/analytics/teacher/groups/{groupId}?labId={labId}` — when `labId` provided, response includes `SelectedLab`, `DeadlineSummary`, `DeadlineStudents` blocks.
  - `GET /api/analytics/teacher/groups/{groupId}/students/{studentId}?labId={labId}` — when `labId` provided, response includes `SelectedLab`, `SelectedLabSubmission` block with student+lab deadline details.
- Without `labId`, all existing teacher analytics behavior is unchanged.
- **4 filter modes** — group only / group+lab / group+student / group+lab+student — all handled by the same endpoints.
- Frontend `TeacherAnalyticsComponent`: lab selector dropdown (loads from `GET /api/labs`), deadline summary cards + student table in group+lab mode, `TeacherStudentLabDeadlineDto` card in student+lab mode.
- `InternalApiService`: `getTeacherGroupAnalytics(groupId, labId?)` and `getTeacherStudentAnalytics(groupId, studentId, labId?)`.

## Async Lab Analysis via Hangfire (task8.md)

- `POST /api/labs/{labId}/analyze` now returns `202 Accepted` immediately: `{ ok, queued, error, submissionId }`. AI analysis runs in background.
- New domain entity `LabSubmissionFile` (1:1 with `LabSubmission`) — stores `byte[] Content` in `lab_submission_file` table for the background job.
- Migration: `20260322100000_AddLabSubmissionFile`.
- New abstraction: `ILabSubmissionFileRepository` in `Application/Abstractions/`.
- Application layer: `ILabAnalysisProcessor` / `LabAnalysisProcessor` — contains all AI-call + JSON-parsing logic (extracted from old handler). Includes idempotency guard (skips if submission already `Completed`/`Failed`).
- `ILabAnalysisJobScheduler` — abstracts Hangfire from Application layer. Implemented by `HangfireLabAnalysisJobScheduler` in Infrastructure.
- `LabAnalysisBackgroundJob` (Infrastructure) — thin Hangfire entry point, delegates to `ILabAnalysisProcessor`. Configured with `AutomaticRetry(Attempts = 3)`.
- Hangfire NuGet: `Hangfire.PostgreSql` in Infrastructure, `Hangfire.AspNetCore` in InternalApi.
- Hangfire Dashboard at `/Dashboard` (dev only). Server registered via `AddHangfireServer()`.
- `AddHangfire(...)` with `UsePostgreSqlStorage` is called in `Program.cs` (InternalApi), not in `DependencyInjection.cs`.
- Frontend: `AnalyzeLabResponse` no longer has `resultJson` — has `queued: boolean`. Polling via `setTimeout` every 7 s while any submission has `Processing` status. Stops on component destroy or navigation.

## Labs Management — Teacher Create/Edit (task9.md)

### Teacher endpoints

- `POST /api/labs` (Teacher/Admin) — `multipart/form-data`: `title`, `description`, `streamId`, `maxAttempts`, `deadlineUtc?`, `assignmentFile`. Returns `201 Created` + `{ ok, reason, labId }`.
- `GET /api/labs/teacher` (Teacher/Admin) — all labs with stream codes, attempt defaults, assignment-file flag.
- `GET /api/labs/{labId}/teacher-detail` (Teacher/Admin) — single lab for pre-filling the edit form; includes stream assignments.
- `PUT /api/labs/{labId}` (Teacher/Admin) — same form fields as POST; `assignmentFile` is optional (`null` = keep existing).
- `GET /api/labs/{labId}/assignment-file` — download the teacher's assignment file; student access requires lab assigned to their stream, teachers/admins always allowed.

### Student GET /api/labs changes

`GET /api/labs` now requires auth and is student-filtered: only labs whose `LaboratoryWorkStreamAssignment` matches the student's `StreamId`. Response includes per-lab attempt info: `attemptsUsed`, `attemptsAllowed`, `remainingAttempts`, `canSubmit`. Teacher/Admin role gets the full unfiltered list.

`GetStudentLabWorksQuery` computes `attemptsAllowed = lab.DefaultMaxAttempts + (LabAttemptAllowance.ExtraAttempts ?? 0)` for each lab.

### Attempt limit enforcement

In `AnalyzeLabCommandHandler` (inside the serializable transaction): if `attemptsUsed >= attemptsAllowed` → returns `attempt_limit_reached` immediately without creating a submission. Frontend shows a block message and disables the upload control.

### Rich text editor

`TeacherLabCreateComponent` uses **ngx-quill** (Quill) for the description field. Description is stored as HTML. The student view renders it via `[innerHTML]` with Angular's built-in DOM sanitization.

### MediatR commands/queries (Application/Labs/)

- `CreateLaboratoryWorkCommand` / `CreateLaboratoryWorkCommandHandler`
- `UpdateLaboratoryWorkCommand` / `UpdateLaboratoryWorkCommandHandler`
- `GetLabForTeacherQuery` / `GetLabForTeacherQueryHandler`
- `GetStudentLabWorksQuery` / `GetStudentLabWorksQueryHandler`
- `GetTeacherLabWorksQuery` / `GetTeacherLabWorksQueryHandler`

### Repository extensions

`ILaboratoryWorkRepository` gained: `GetByIdWithDetailsAsync` (tracked, includes StreamAssignments + AssignmentFile, for updates), `GetByIdForTeacherAsync` (AsNoTracking + Stream nav, for edit form), `GetAllActiveByStreamAsync`, `GetAllForTeacherAsync`, `RemoveStreamAssignments`, `AddStreamAssignment`, `AddAssignmentFile`.

## Task Specifications

`tz/` contains numbered task spec files (`task1.md`–`task9.md`) describing implemented and planned features. Consult these for context on design decisions.

- `task9.md` (**implemented**): Teacher create/edit labs with rich-text description (Quill), assignment file, deadline, stream assignment, `DefaultMaxAttempts`. New entities: `LaboratoryWorkStreamAssignment`, `LaboratoryWorkAssignmentFile`, `LabAttemptAllowance`. `GET /api/labs` student-filtered by stream with attempt counters. `attempt_limit_reached` enforced in analyze flow. Frontend: teacher list with "Редактировать" button, create+edit form (shared component), student view shows description/download/attempt counter. Not yet implemented: UI for granting extra attempts to individual students (domain/DB ready).

## Infrastructure Patterns

When adding a new domain entity, follow this checklist:
1. Add entity class in `src/Domain/<folder>/`.
2. Add `IEntityTypeConfiguration<T>` in `src/Infrastructure/Persistence/Configurations/` — snake_case column names, explicit FK/index constraints.
3. Add `DbSet<T>` to `EducationAssistantDbContext` and register the configuration via `modelBuilder.ApplyConfiguration(new TConfiguration())`.
4. Add repository interface in `src/Application/Abstractions/` and implement in `src/Infrastructure/Persistence/Repositories/`.
5. Register the repository in `src/Infrastructure/DependencyInjection.cs`.
6. Run `dotnet ef migrations add <Name> --project src/Infrastructure.Migrations --startup-project src/Infrastructure.Migrations`.

## Configuration

- **`src/InternalApi/appsettings.json`**: Empty placeholders for `Jwt:SigningKey` and `ConnectionStrings:Postgres`.
- **`src/InternalApi/appsettings.Development.json`**: Local dev overrides (committed).
- **`appsettings.Local.json`** (gitignored): Personal overrides — create this file to override DB/JWT locally without touching committed files.
- App validates at startup that `Jwt:SigningKey` is set and ≥ 32 characters.

Production env vars:
```
ConnectionStrings__Postgres=Host=...;Database=...;Username=...;Password=...
Jwt__SigningKey=<32+ char secret>
OpenAI__ApiKey=<key>
```

## Suspicious Fragments Detector (task12.md)

- Domain entity: `LabSubmissionSuspiciousFragment` in `src/Domain/Labs/` — stores fragment type, category, confidence, reason, excerpt, location, detector metadata.
- Migration: `20260422083257_AddSuspiciousFragments` — table `lab_submission_suspicious_fragment` with FK → `lab_submission` (cascade), indexes on `lab_submission_id` and `(lab_submission_id, confidence)`.
- Repository interface: `ILabSubmissionSuspiciousFragmentRepository` in `Application/Abstractions/` — `GetBySubmissionIdAsync`, `AddRange`.
- Config: `AiSuspicionDetectionOptions` (`AiSuspicionDetection` section in appsettings) — `Enabled`, `ConfidenceThreshold` (default 0.72), `MaxFragmentsPerSubmission` (default 20).
- Parser: `SuspiciousFragmentParser` static class in `Application/Labs/` — parses `teacher_view.suspicious_fragments` from AI JSON, filters by threshold, sorts by confidence desc, truncates to max count. Excerpt max 5000 chars, reason max 2000 chars.
- `LabAnalysisProcessor` calls `SuspiciousFragmentParser.Parse` after saving `LabSubmissionResult`; saves fragments via repository in same `SaveChangesAsync`.
- AI schema v1.3: `teacher_view.suspicious_fragments[]` with `type`, `category`, `confidence`, `reason`, `excerpt`, `location` (file/line_start/line_end/section/page). The `teacher_view` block is never shown to students.
- Query: `GetSubmissionSuspiciousFragmentsQuery` — Teacher/Admin only; Teacher must be assigned to the student's group (via `ITeacherAssignmentRepository.IsTeacherAssignedToStudentAsync`); Admin bypasses group check.
- `ITeacherAssignmentRepository` extended with `IsTeacherAssignedToStudentAsync(teacherUserId, studentUserId)` — joins TeacherStudentGroupAssignments with Users.StudentGroupId.
- Endpoint: `GET /api/labs/submissions/{submissionId}/suspicious-fragments` (Teacher/Admin only) → `401/403/404/200`.
- Frontend: `SuspiciousFragmentDto` in `api.types.ts`; `getSubmissionSuspiciousFragments(id)` in `InternalApiService`; collapsible "Подозрительные места" section in submission detail (teacher only) with risk badges (high/medium/low), excerpt in monospace, copy button.
- Tests: `SuspiciousFragmentParserTests` (13 cases) covering: valid parse, missing teacher_view, empty array, threshold filtering, max count, sort order, missing confidence, malformed JSON, location fields, truncation.

## NuGet Packages (confirmed versions)

- `Microsoft.Extensions.AI`: 10.3.0
- `Microsoft.Extensions.AI.OpenAI`: 10.3.0
- `Microsoft.Extensions.Logging.Abstractions`: 8.0.2
- `DocumentFormat.OpenXml`: used in `InternalApi` for DOCX text extraction in `OpenAiLabAnalyzer`
