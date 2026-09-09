# Component Submission Module (task14.md)

Labs are submitted per-component (`Code` or `Report`) instead of as a whole. The legacy combined submit is removed.

## Domain

- `LabComponentType` enum — `Code | Report` in `src/Domain/Labs/`.
- `LabComponentConfig` entity (1:1 with `LaboratoryWork`) — `CodeEnabled`, `ReportEnabled`; at least one must be true; domain guard in `Create()`/`Update()`.
- `LabSubmission.Component` — nullable `LabComponentType?`; `null` = legacy (read-only history), non-null = component submission.

## Data model

`LabSubmission` is a single table for both legacy and component submissions. Two partial unique indexes:

- `(student_user_id, lab_id, attempt_number) WHERE component IS NULL` — legacy
- `(student_user_id, lab_id, component, attempt_number) WHERE component IS NOT NULL` — per-component

Analytics queries filter `Component IS NULL` (legacy only). Teacher component queries filter `Component IS NOT NULL`.

Migrations applied: `20260422182840_AddComponentSubmissions`, `20260423081356_RefactorToExtendLabSubmission`.

## API endpoints (LabsController)

- `POST /api/labs/{labId}/analyze` — **410 Gone**. Replaced by component endpoint.
- `POST /api/labs/{labId}/components/{component}/analyze` — `multipart/form-data`, `file`, max **25 MB**; returns `202 Accepted` `{ ok, queued, error, submissionId }`.
- `GET /api/labs/{labId}/components/{component}/submissions` — student's component submissions for a lab.
- `GET /api/labs/components/submissions/{submissionId}` — component submission detail (student: own only; teacher/admin: any).
- `GET /api/labs/components/submissions/{submissionId}/teacher-detail` — teacher-only detail (requires Teacher/Admin role).
- `GET /api/labs/{labId}/teacher-component-submissions` — all component submissions for a lab (Teacher/Admin).
- `GET /api/labs/{labId}/teacher-submissions` — all *legacy* submissions for a lab (Teacher/Admin) — read-only history of pre-component submissions.
- `GET /api/labs/submissions/{submissionId}/teacher-detail` — legacy submission detail for teachers.

`GET /api/labs` student response includes `codeEnabled`, `reportEnabled`, `codeAttemptsUsed`, `reportsAttemptsUsed`.

## Application layer

- `SubmitLabComponentCommand` / `SubmitLabComponentCommandHandler` — enforces per-component attempt limits, saves `LabSubmission` + `LabSubmissionFile`, enqueues analysis job.
- `GetComponentSubmissionsQuery`, `GetComponentSubmissionDetailQuery`, `GetTeacherComponentSubmissionsQuery`.
- `ILabSubmissionRepository` extended: `GetByStudentLabComponentAsync`, `GetMaxAttemptNumberByComponentAsync`, `GetAttemptCountsByComponentAsync`, `GetAllComponentsByLabAsync`.
- `LabAnalysisProcessor` reads `submission.Component` and forwards it to `ILabAnalysisPipeline.AnalyzeAsync`. The pipeline routes per component: `Code` → only `ICodeReviewAgent`, `Report` → only `IReportReviewAgent`, `null` (legacy) → both, then `DeterministicAggregator` merges.

## Frontend

`LabsComponent` renders separate component-submission panels (Code / Report) per lab. Polling (7 s) watches for `Processing` submissions within each component panel. Legacy submission history is read-only.
