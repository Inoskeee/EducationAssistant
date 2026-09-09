# Lab Evaluation Profile (task10.md)

- Domain entity `LaboratoryWorkEvaluationProfile` (1:1 with `LaboratoryWork`) in `src/Domain/Labs/` — stores `CompiledRubricJson`, `RubricCompileStatus` (enum: Pending/Ready/Failed), `Fingerprint`, `CompiledAtUtc`.
- `LaboratoryWorkAssignmentFile` gained `ContentHash` (SHA-256 hex, nullable) — used in fingerprinting without loading full file bytes.
- `FingerprintHelper.Compute(title, desc, teacherPrompt, fileHash)` → SHA-256 hex in `Application/Labs/`.
- Runtime context is now assembled inside the pipeline (`AgentContextBuilder` in `InternalApi/AI/`, fed by `LabRuntimeContext`) with priority rubric > teacherPrompt > lab title > description fallback. `LabAnalysisLimits` constants still cap each piece (rubric 12 000, teacher prompt 4 000, fallback description 4 000, total context 14 000).
- `LabRuntimeContext` record (in `Application/Labs/Pipeline/StageDtos.cs`): `(LabNumber, LabTitle, Component, CompiledRubricJson?, TeacherPrompt?, DescriptionFallback?)` — built by the pipeline, not by callers; passed to every agent.
- Interfaces: `ILabEvaluationProfileRepository`, `ILabRubricCompiler` (`CompileAsync(labId)`), `ILabRubricJobScheduler` (`Enqueue(labId)`).
- Infrastructure: `HangfireLabRubricJobScheduler` + `CompileLabRubricBackgroundJob` (retry 2×: 60s, 300s). `OpenAiLabRubricCompiler` sends lab title/desc/prompt/file-text to LLM, saves compact rubric JSON. Migration: `20260420171128_AddLabEvaluationProfile`.
- The compiled rubric JSON + `SourceFingerprint` from the profile feed `PipelineCacheKey.ForFinal` so a rubric change invalidates the final cache automatically.
- Lab create/update: `evaluationPrompt` (optional string, max 4000 chars) passed via `multipart/form-data`; triggers rubric re-compile on save. Frontend: `TeacherLabCreateComponent` has `evaluationPrompt` FormControl with char counter.
