# Domain Model

## User & Education

- `User` — `int` PK, `UserRole` enum (Student, Teacher, Admin, None).
- `Stream` (academic) — conflicts with `System.IO.Stream`; use `using AcademicStream = EducationAssistant.Domain.Education.Stream;` in files that reference it. See [Education Structure](auth/education-structure.md).
- `StudentGroup` — many-to-one with `Stream`. Student has exactly one `StreamId` + `StudentGroupId`; non-students have both null (enforced at domain, application and DB CHECK levels).
- `TeacherStudentGroupAssignment` — many-to-many Teacher ↔ StudentGroup (`src/Domain/Education/`). Used for teacher analytics access control.

## Laboratory Work

- `LaboratoryWork` — `int` PK (identity), `Number` (unique int), `Title`, optional `Description` (HTML rich text), `IsActive`, `DeadlineUtc` (nullable), `DefaultMaxAttempts` (int > 0, default 3), nav → `StreamAssignments` (list of `LaboratoryWorkStreamAssignment`), optional nav → `AssignmentFile`. Domain methods: `Update(title, description, deadlineUtc, maxAttempts)`.
- `LaboratoryWorkStreamAssignment` — many-to-many lab↔stream; `LaboratoryWorkId` + `StreamId` + `AssignedAtUtc`; unique index on pair.
- `LaboratoryWorkAssignmentFile` — 1:1 with `LaboratoryWork`; `FileName`, `ContentType`, `SizeBytes`, `Content` (`byte[]`), `UploadedAtUtc`, `ContentHash` (SHA-256 hex, nullable). Domain method: `Replace(...)`.
- `LabAttemptAllowance` — per-student extra attempts override; `LaboratoryWorkId` + `StudentUserId` + `ExtraAttempts` + `Reason` + `CreatedByUserId`; unique on (lab, student). No UI yet — domain/DB ready for future.
- `LaboratoryWorkEvaluationProfile` — 1:1 with `LaboratoryWork`; stores `CompiledRubricJson`, `RubricCompileStatus` (Pending/Ready/Failed), `Fingerprint`, `CompiledAtUtc`. See [Lab Evaluation](labs/evaluation.md).
- `LabComponentConfig` — 1:1 with `LaboratoryWork`; `CodeEnabled`, `ReportEnabled`; at least one must be true (domain guard in `Create()`/`Update()`).

## Submissions

- `LabSubmission` — `int` PK (identity), FK to `LaboratoryWork` (int) and `StudentUserId` (int), nullable `Component` (`Code`/`Report`, NULL = legacy), `AttemptNumber`, `OriginalFileName`, `ContentType`, `FileSizeBytes`, `Status` (enum: Processing/Completed/Failed stored as string), `ErrorMessage`, `CreatedAtUtc`, `CompletedAtUtc` (nullable), optional nav → `LabSubmissionResult`. Domain methods: `Complete(completedAt)`, `Fail(errorMessage)`.
- `LabSubmissionFile` — 1:1 with `LabSubmission`; stores `byte[] Content` so background analysis job can re-read the upload.
- `LabSubmissionResult` — `int` PK (identity), 1-to-1 with `LabSubmission`, stores `ResultJson` as `jsonb`. **No AI scores** (removed in task16-1). Backend-derived columns: `SchemaVersion` (currently `3.0`), `Language`, `DocumentTitle`, `AnalyzedAtUtc`, issue counts (`IssuesTotal/High/Medium/Low`), `RecommendationsTotal`, criterion counts (`CriteriaMet/Partial/Missing/Unknown`), categorical `ReviewStatus` (`ok|has_remarks|needs_attention|critical|unknown`), and `SuspiciousDetectionReason` (diagnostic reason code from suspicious-fragment extraction).
- `LabSubmissionSuspiciousFragment` — see [Suspicious Fragments](labs/suspicious-fragments.md).

## Pipeline Caching

- `LabAnalysisFinalCache` — pipeline final-result cache; row per unique `(labId, component, artifactHash, rubricFingerprint, teacherPromptHash, promptVersion, model, profile)` tuple hashed into `cache_key`. Stores `result_json` plus denormalized metrics (issues/criteria counts, `review_status`, `document_title`, `analyzed_at_utc`). A hit lets `LabAnalysisPipeline` skip every agent stage.
- `LabAnalysisStageCache` — per-agent cache; row per unique `(stageName, labId, component, artifactHash, inputHash, promptVersion, model, profile)`. Stores raw stage `result_json`. Used by `code_review`, `report_review`, and `suspicion` stages — `recommendation_writer` is never cached because it depends on aggregated review output.
