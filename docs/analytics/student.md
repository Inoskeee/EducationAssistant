# Student Analytics

## Endpoint

- `GET /api/analytics/me` — aggregated analytics for the currently authenticated student; returns HTTP 200 with empty `labs`/`summary`/`insights` if no completed submissions exist.
- `AnalyticsController` uses `[Authorize]`; gets `userId` from `ClaimTypes.NameIdentifier` / `sub` claim.

## Application layer

- MediatR query: `GetMyAnalyticsQuery(StudentUserId)` → `GetMyAnalyticsQueryHandler` in `Application/Analytics/`.
- Repository method: `ILabSubmissionRepository.GetAllCompletedWithResultByStudentAsync` — filters `Status=Completed` + `LaboratoryWork.IsActive`, includes both nav props, `AsNoTracking`.
- Best-attempt picker — `SubmissionAttemptRanker.PickBest`: min `IssuesHigh` → min `IssuesMedium` → min `IssuesLow` → max `CriteriaMet` → min `CriteriaMissing` → latest `CompletedAtUtc`. Scores are no longer used (removed in task16-1).
- Insights parsed from `ResultJson`: `analytics.code_metrics.language_constructs`, `analytics.issue_items`, `analytics.teacher_summary.next_topics_to_reteach`. Parsing is tolerant — a bad record is logged and skipped; the endpoint never returns 500 for malformed JSON.
- Response shape: `StudentAnalyticsResponse` with `Labs` (per-lab best attempt), `Summary` (`LabsCompleted`, `AverageOverall`, `TrendDelta`, `TrendLabel`), `Insights` (`RareConstructs`, `TopCodeIssues`, `TopReportIssues`, `GeneralRecommendations`). DTOs defined in `GetMyAnalyticsQuery.cs`.

## Frontend

`AnalyticsComponent` — SVG line chart (progress) + CSS stacked bar (issues by severity) computed as regular methods from signal data; all text in Russian.

## Topic Weakness Analytics (task11.md)

Two-layer analytics: progress (existing) + causes (topics & recurring errors). Reteach/recommendation suggestions are filtered to topics the student has actually been exposed to.

- `TopicWeaknessCalculator` (static, `Application/Analytics/`) — pure functions, ~29 unit tests in `tests/Application.Tests/Analytics/`. Parses `issue_items[].severity` from `ResultJson` (falls back to `low` if absent).
- Topic coverage filter: `LabTopicOptions` (appsettings `LabTopics:Map` — lab number → list of topic keys). Empty map = allow all observed topics (safe default).
- Weights configurable via `TopicWeaknessWeightsOptions` (`TopicWeaknessWeights` section): `Severity` (default 0.5), `Recurrence` (0.3), `RecentTrend` (0.2).
- New DTOs in `GetMyAnalyticsQuery.cs`: `TopicWeaknessDto`, `TopicRecommendationDto`, `GroupTopicWeaknessDto`, `ReteachRecommendationDto`.
- `StudentAnalyticsResponse` extended with optional `WeakTopics`, `Recommendations`. `TeacherGroupAnalyticsResponse` adds `GroupWeakTopics`, `ReteachRecommendations`. `TeacherStudentAnalyticsResponse` adds per-student `WeakTopics`, `Recommendations`.
- All handlers inject `IOptions<LabTopicOptions>` + `IOptions<TopicWeaknessWeightsOptions>`. `Microsoft.Extensions.Options 8.0.2` is referenced from `Application.csproj`.
- Frontend: `api.types.ts` extended with the four new interfaces; analytics HTML renders `weak-topics-grid`, `recommendations-grid`, and `reteach-list` sections.
- `TopicWeaknessCalculator.ParseTopicIssues` is `public` so unit tests can target it directly.
