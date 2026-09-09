# Async Lab Analysis via Hangfire (task8.md)

Component-submit endpoints (see [Component Submission](components.md)) return `202 Accepted` — analysis runs as a Hangfire background job.

- New domain entity `LabSubmissionFile` (1:1 with `LabSubmission`) — stores `byte[] Content` in `lab_submission_file` table so the background job can re-read the upload.
- Migration: `20260322100000_AddLabSubmissionFile`.
- New abstraction: `ILabSubmissionFileRepository` in `Application/Abstractions/`.
- `ILabAnalysisProcessor` / `LabAnalysisProcessor` (Application) — owns the AI call + JSON parsing + suspicious-fragment extraction + criterion/issue counts. Idempotent: skips if submission is already `Completed`/`Failed`.
- `ILabAnalysisJobScheduler` (Application) — abstracts Hangfire; implemented by `HangfireLabAnalysisJobScheduler` (Infrastructure).
- `LabAnalysisBackgroundJob` (Infrastructure) — thin Hangfire entry point that delegates to `ILabAnalysisProcessor`. `AutomaticRetry(Attempts = 3)`.
- Hangfire NuGet: `Hangfire.PostgreSql` in Infrastructure, `Hangfire.AspNetCore` in InternalApi.
- `AddHangfire(...)` with `UsePostgreSqlStorage` is called in `Program.cs` (InternalApi), not in `DependencyInjection.cs`. Server registered via `AddHangfireServer()`. Dashboard at `/Dashboard` (dev only).
- Frontend: `AnalyzeLabResponse` is `{ ok, queued, error, submissionId }`. `LabsComponent` polls every 7 s while any submission is `Processing`; polling stops on component destroy or navigation.
