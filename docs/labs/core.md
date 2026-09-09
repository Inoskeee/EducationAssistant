# Labs — Core

The legacy combined-submit flow has been replaced by per-component (`Code`/`Report`) endpoints — see [Component Submission Module](components.md). The remaining lab endpoints are read-only history + metadata.

## Endpoints

- `GET /api/labs` — list labs (auth required). Student: filtered to their stream + per-lab attempt counters and `codeEnabled/reportEnabled/codeAttemptsUsed/reportAttemptsUsed`. Teacher/Admin: full unfiltered list.
- `GET /api/labs/{labId:int}/submissions` — legacy submissions for current user + lab (read-only history).
- `GET /api/labs/submissions/{submissionId:int}` — legacy submission detail with full result JSON.
- `POST /api/labs/{labId:int}/analyze` — **410 Gone**. Use `POST /api/labs/{labId}/components/{component}/analyze` instead.

`LabsController` does not put `[Authorize]` on every endpoint; each method manually calls `GetCurrentUserId()` (and `GetCurrentUserRole()` where needed) and returns 401/403 if the claim is missing or the role does not match. Some teacher-only endpoints are explicitly marked `[Authorize]`.

## Pipeline schema version

**`3.0`** (task17). The single one-shot `ILabAnalyzer` is gone — AI analysis is now a backend-orchestrated multi-stage pipeline (`ILabAnalysisPipeline`) with two-layer caching. See [Agentic Pipeline](pipeline.md). The AI never returns scores or counts; the backend computes them deterministically from criteria + issues.

## IChatClient registration

`IChatClient` is registered as a singleton in `Program.cs` via `Microsoft.Extensions.AI.OpenAI` (`OpenAIClient.GetChatClient().AsIChatClient()`) with `ChatClientBuilder.UseLogging()`. All four agents share that single client. Config keys: `OpenAI:ApiKey`, `OpenAI:Model` (`gpt-4o` per `appsettings.json`).
