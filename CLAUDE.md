# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository. It is an index — detailed docs live under [`docs/`](docs/).

## Quick orient

- **.NET 8 Clean Architecture API + Angular 17 standalone frontend.**
- Layer dependency: `InternalApi → Application → Infrastructure → Domain` (never cross).
- Application **owns interfaces**; outer layers implement them. Controllers call `_mediator.Send()` only — no business logic.
- Backend dev: `http://localhost:5033` · Frontend dev: `http://localhost:5034` (proxies `/api` → 5033).
- DB: PostgreSQL 12+ with **snake_case** column names. Migrations live in `src/Infrastructure.Migrations` and require `--startup-project src/Infrastructure.Migrations` (InternalApi lacks EF Design). Migrations are applied on API start (`Database:MigrateOnStartup`); Development also seeds demo accounts (`DemoDataSeeder`).
- Secrets: never in committed `appsettings*.json`. Local: `src/InternalApi/appsettings.Local.json` (gitignored) or user-secrets. Prod: env vars. See [Configuration](docs/configuration.md).
- Submissions are always per component (`LabSubmission.Component` is `Code` or `Report`, non-null). The legacy whole-lab path is gone.
- `Stream` (academic) conflicts with `System.IO.Stream` — alias as `using AcademicStream = EducationAssistant.Domain.Education.Stream;`.
- Pipeline schema version: **`3.0`**. AI never returns scores/counts — backend computes them deterministically. Do not add new score-based code paths.
- JWT in `localStorage` keys `ea.auth.token` / `ea.auth.user`. User ID claim = `ClaimTypes.NameIdentifier` / `sub` (parse via `int.TryParse`).

## Documentation index

### Foundations

- [Commands](docs/commands.md) — build, run, test, EF migrations, dev URLs.
- [Architecture](docs/architecture.md) — clean-arch layers, frontend structure, auth, DB conventions, NuGet versions.
- [Domain Model](docs/domain-model.md) — every entity and its key fields in one place.
- [Configuration](docs/configuration.md) — appsettings layering, Local.json secrets, prod env vars, `Database` section, feature config sections.
- [Strategy 2026-09](docs/strategy-2026-09.md) — rewrite-vs-refactor decision, review/analytics redesign, 6-phase roadmap.
- [Infrastructure Patterns](docs/patterns.md) — checklist for adding a new entity; status of each `tz/taskN.md` spec.

### Labs feature

- [Core](docs/labs/core.md) — read-only endpoints, schema version, `IChatClient` registration.
- [Management (teacher CRUD)](docs/labs/management.md) — task9: create/edit labs (no delete endpoint yet), deadlines, attempt limits, Quill editor.
- [Evaluation profile / rubric](docs/labs/evaluation.md) — task10: compiled rubric + teacher prompt + fingerprinting.
- [Async analysis (Hangfire)](docs/labs/async-analysis.md) — task8: 202-Accepted background processing.
- [Component submissions (Code/Report)](docs/labs/components.md) — task14: per-component endpoints; unique index on (student, lab, component, attempt).
- [Token-aware agentic pipeline](docs/labs/pipeline.md) — task17 (current branch): multi-stage pipeline + final/stage cache, schema v3.0.
- [AI contract: score removal](docs/labs/ai-contract.md) — task16-1 → task17: deterministic metrics, `LabReviewDerivedMetrics`.
- [Suspicious fragments detector](docs/labs/suspicious-fragments.md) — task12/13/15: `confidence_level`, `teacher_questions`, redetect.

### Analytics

- [Student analytics](docs/analytics/student.md) — `GET /api/analytics/me`, best-attempt picker, topic weakness.
- [Teacher analytics](docs/analytics/teacher.md) — task6 (group + per-student) and task7 (deadlines via `?labId`).

### Auth & users

- [Education structure (streams & groups)](docs/auth/education-structure.md) — task5: invariants, CHECK constraints, registration flow.
