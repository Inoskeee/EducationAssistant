# AI Contract — Score Removal & Schema Evolution (task16-1.md → task17.md)

The AI never returns numeric quality metrics; the backend computes everything that used to be reported by the model.

- **Removed from AI schema** (and DB): `analytics.scores.*` (overall/report/code/readability/correctness/architecture/testing), `analytics.counts.*` (issues_total/high/medium/low, recommendations_total), and any per-issue numeric `confidence` for non-suspicious issues. Schema bumped to `2.0` in task16-1, then to **`3.0`** in task17 alongside the pipeline rewrite (constant: `FinalResultBuilder.SchemaVersion`).
- Migration `20260424121219_RemoveScoresAddCriteriaAndReviewStatus`: drops `scores_*` columns from `lab_submission_result`; adds `criteria_met/partial/missing/unknown` and `review_status`.
- The score-replacement extractor (`LabReviewMetricsExtractor`) is **gone**. Its job moved into `DeterministicAggregator.Aggregate` + `FinalResultBuilder.Build` inside the pipeline, and the result is the immutable `LabReviewDerivedMetrics` record:
  - issue counts by severity;
  - recommendation count from `student_view.priority_actions` + `code_feedback.recommendations` + `report_feedback.recommendations` (filled in `FinalResultBuilder` after the recommendation stage);
  - categorical `ReviewStatus`: `critical` (high>0 or any required criterion missing) → `needs_attention` (medium>0 or any missing/partial) → `has_remarks` (only low>0) → `ok` → `unknown`.
- `LabAnalysisProcessor` reads `LabReviewDerivedMetrics` straight off `LabAnalysisPipelineResult` and stores them on `LabSubmissionResult`. AI-supplied counts/scores are never read as source of truth.
- DTOs (`LabSubmissionResultDto`, `LabSubmissionDto`, `ComponentSubmissionApiDto`, `TeacherSubmissionRowApiDto`, …) expose `ReviewStatus` + issue/criterion counts; no score fields.
- `task16-2.md` (analytics rewrite to remove all score-based aggregates) is **partially in flight**: `SubmissionAttemptRanker` already ranks without scores, but `AnalyticsHelper.BuildSummary` and the legacy `AnalyticsScoresDto` still exist and will be removed there. Treat any new analytics work as the task16-2 rewrite — do not add new score-based code paths.
