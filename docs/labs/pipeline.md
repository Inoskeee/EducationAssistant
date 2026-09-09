# Token-Aware Agentic Pipeline (task17.md — implemented)

The legacy single-call `ILabAnalyzer` and its helpers (`OpenAiLabAnalyzer`, `ZipContentExtractor`, `ContextPacker`, `LabReviewMetricsExtractor`, `LabAnalysisContext`) are **removed**. Replaced by a deterministic, cache-aware, multi-stage pipeline orchestrated by `ILabAnalysisPipeline` (`Application/Labs/Pipeline/LabAnalysisPipeline.cs`).

## Stage flow

`LabAnalysisPipeline.AnalyzeAsync` runs:

1. **`ArtifactPreprocessor`** — deterministic. ZIP extraction (max files / max file size from options), DOCX text extraction via `IDocxTextExtractor`, PDF retained as binary, plain text decoded UTF-8. Computes both `RawArtifactHash` and `NormalizedArtifactHash`.
2. **Final cache lookup** — `ILabAnalysisFinalCacheRepository` keyed on `PipelineCacheKey.ForFinal(labId, component, normalizedArtifactHash, rubricFingerprint, teacherPromptHash, promptVersion, model, profile)`. Hit ⇒ return cached final JSON + metrics with a single stage report `("final_cache", "hit", version)`. All agent stages skipped.
3. **Component reviewers** — `ICodeReviewAgent` and/or `IReportReviewAgent` depending on `LabSubmission.Component` (`Code` → code only; `Report` → report only; `null` legacy → both, then aggregated). Each reviewer output cached via `ILabAnalysisStageCacheRepository` keyed on `PipelineCacheKey.ForStage(...)`.
4. **`ISuspicionAgent`** — runs only when `AiSuspicionDetectionOptions.Enabled` is true. Stage-cached.
5. **`DeterministicAggregator`** — pure function. Dedupes issues, assigns stable IDs, merges criteria across reviewers, computes `LabReviewDerivedMetrics` (`IssuesTotal/High/Medium/Low`, `CriteriaMet/Partial/Missing/Unknown`, categorical `ReviewStatus`), builds compact "review facts" for the recommendation stage.
6. **`IStudentRecommendationAgent`** — synthesizes `student_view` (strengths, priority actions, code/report feedback). **Never cached** — depends on aggregated output.
7. **`FinalResultBuilder.Build`** — assembles schema v3.0 JSON: `meta`, `student_view`, `review` (criterion_results + issue_items + observations), `teacher_view` (suspicious_fragments), `pipeline` (stage reports), enriches `RecommendationsTotal` on metrics.
8. **Final cache write** — persists final JSON + metrics + document title for future deduplication.

## Files

- `Application/Labs/Pipeline/`: `ILabAnalysisPipeline.cs`, `LabAnalysisPipeline.cs` (orchestrator), `Artifact.cs` (normalized artifact unit), `ArtifactPreprocessor.cs`, `DeterministicAggregator.cs`, `FinalResultBuilder.cs` (`SchemaVersion = "3.0"`, `PromptVersion = "lab-analysis-pipeline-2026-04"`), `LabAnalysisPipelineOptions.cs`, `LabAnalysisStageFailedException.cs`, `PipelineCacheKey.cs`, `StageDtos.cs` (all inter-stage records + the four agent interfaces).
- `Application/Labs/`: `LabAnalysisProcessor.cs` is the integration point — calls `_pipeline.AnalyzeAsync(...)`, maps `LabAnalysisStageFailedException` → `submission.Fail($"stage_failed:{stageName}")`, `JsonException` → `parse_error`, then persists `LabSubmissionResult` + suspicious fragments. `LabReviewDerivedMetrics.cs` carries the metrics record.
- `InternalApi/AI/`: `OpenAiAgentBase.cs` (shared agent base), `AgentContextBuilder.cs`, `OpenAiDocxTextExtractor.cs`, plus the four agents (`CodeReviewAgent`, `ReportReviewAgent`, `SuspicionAgent`, `StudentRecommendationAgent`) and `OpenAiLabRubricCompiler`.

## Caching keys

`PipelineCacheKey.ForFinal/ForStage` produce SHA-256 hex strings from pipe-joined components. `ForFinal` mixes `rubricFingerprint` (from `LaboratoryWorkEvaluationProfile.SourceFingerprint`, `"no_rubric"` fallback) and `teacherPromptHash`; `ForStage` instead mixes a per-stage `inputHash`. The same `LabAnalysisPipeline` instance computes both — never compute keys outside the pipeline.

## Configuration (`appsettings.json` → `LabAnalysisPipeline` section)

`Profile` (`standard | fast | deep` — fast/deep currently fall back to standard), `FinalCacheEnabled`, `StageCacheEnabled`, `MaxCodeArtifactChars` (default 120 000), `MaxReportTextChars` (80 000), `MaxReviewFactsCharsForRecommendations` (20 000), `MaxIssuesForRecommendations` (12), `MaxEvidenceQuoteChars` (500), `MaxFilesInZip` (60), `MaxFileSizeBytes` (200 KiB), `StageRetryAttempts` (1 — single repair retry on invalid JSON). `LabAnalysisPipelineOptions` is registered both as `IOptions<>` and as a singleton `LabAnalysisPipelineOptions` value (the latter for `ArtifactPreprocessor` which takes the value directly).

## Migration

`20260425163440_AddPipelineCachingAndSuspicionLevel`:

- Creates `lab_analysis_final_cache` and `lab_analysis_stage_cache` tables (unique index on `cache_key`, JSONB `result_json`).
- Adds `confidence_level` (varchar(16), NOT NULL, low|medium|high) and `signals_json` (text, nullable) to `lab_submission_suspicious_fragment`.

## DI registration

`Program.cs` registers, in order: `IDocxTextExtractor` (singleton), `IArtifactPreprocessor` (scoped), the four agents (scoped), `ILabAnalysisPipeline` (scoped). `Infrastructure/DependencyInjection.cs` registers `ILabAnalysisFinalCacheRepository` and `ILabAnalysisStageCacheRepository` (scoped). The OpenAI client setup moved into `Program.cs` as a singleton — agents resolve `IChatClient` from DI rather than constructing it.

## Tests

`tests/Application.Tests/Labs/Pipeline/`: `ArtifactPreprocessorTests`, `DeterministicAggregatorTests`, `FinalResultBuilderTests`, `PipelineCacheKeyTests`. Pure-function stage helpers are unit-testable without an LLM.
