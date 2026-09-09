# Infrastructure Patterns

## Adding a new domain entity

1. Add entity class in `src/Domain/<folder>/`.
2. Add `IEntityTypeConfiguration<T>` in `src/Infrastructure/Persistence/Configurations/` — snake_case column names, explicit FK/index constraints.
3. Add `DbSet<T>` to `EducationAssistantDbContext` and register the configuration via `modelBuilder.ApplyConfiguration(new TConfiguration())`.
4. Add repository interface in `src/Application/Abstractions/` and implement in `src/Infrastructure/Persistence/Repositories/`.
5. Register the repository in `src/Infrastructure/DependencyInjection.cs`.
6. Run `dotnet ef migrations add <Name> --project src/Infrastructure.Migrations --startup-project src/Infrastructure.Migrations`.

## Task specifications

`tz/` contains numbered task spec files describing implemented and planned features. Consult them for design rationale.

- `task9.md` (**implemented**): Teacher create/edit labs (Quill-based description, assignment file, deadline, stream assignment, `DefaultMaxAttempts`). `attempt_limit_reached` enforced in submit flow. UI for per-student attempt allowances (`LabAttemptAllowance`) is not yet built — domain/DB are ready.
- `task10.md` (**implemented**): Lab evaluation profile + teacher prompt + rubric compilation.
- `task11.md` (**implemented**): Two-layer student/teacher analytics with topic weakness.
- `task12.md` (**implemented**): Suspicious fragments detector base.
- `task13.md` (**implemented**): Reason-code diagnostics for suspicious-fragment extraction; UI state machine; tolerant parsing.
- `task14.md` / `task14-1.md` / `task14-2.md` (**implemented**): Component submission module — per-component Code/Report analysis. Component routing now happens inside `LabAnalysisPipeline` rather than via prompt profiles.
- `task15.md` (**implemented**): Stronger AI-fragment detection prompt + `teacher_questions[]` to give defense-time questions; `redetect-suspicious` endpoint.
- `task16-1.md` (**implemented**): AI contract v2 — score removal.
- `task16-2.md` (**partial**): Rewrite of analytics module to evidence-based aggregates (no scores). Helpers/DTOs are migrating; treat new analytics work as part of this task.
- `task17.md` (**implemented — current branch `refactor-prompts`**): Token-aware agentic pipeline replacing the one-shot analyzer; schema bumped to `3.0`; final + per-stage cache.
