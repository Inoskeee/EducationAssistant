# Education Structure (Streams & Groups)

- Domain entities `Stream` and `StudentGroup` in `src/Domain/Education/`. `Stream` conflicts with `System.IO.Stream` — use `using AcademicStream = EducationAssistant.Domain.Education.Stream;` in files that reference it.
- **Invariants**: Student must have exactly one `StreamId` + `StudentGroupId`; non-students must have both null. Enforced in `User.Create()` (domain), `RegisterUserCommandHandler` (application), and DB CHECK constraints.
- DB CHECK constraints (role stored as int — Student=1): `role <> 1 OR (stream_id IS NOT NULL AND student_group_id IS NOT NULL)` and `role = 1 OR (stream_id IS NULL AND student_group_id IS NULL)`.
- Migration `20260315120000_AddStreamsAndGroups` backfills existing students with an `UNASSIGNED` stream + `UNASSIGNED-1` group.
- New interfaces: `IStreamRepository`, `IStudentGroupRepository` in `Application/Abstractions/`.
- New Application queries/commands in `Application/Education/`: `GetStreamsQuery`, `GetStreamGroupsQuery`, `CreateStreamCommand`, `CreateStudentGroupCommand`.
- `RegisterUserCommand` gains `int? StreamId` and `int? StudentGroupId`; handler validates group belongs to stream. Error reasons: `stream_and_group_required_for_student`, `stream_not_found`, `group_not_found`, `group_does_not_belong_to_stream`.
- `AuthUserDto` (Login + Register) and API `UserDto` extended with `StreamId`, `StreamCode`, `StudentGroupId`, `StudentGroupCode`. `UserRepository.FindByEmailAsync` now includes nav props so login returns codes.
- `EducationStructureController` at `api/education`: `GET /streams`, `GET /streams/{id}/groups` (all authenticated); `POST /streams`, `POST /groups` (Teacher/Admin only, checked in controller).
- Frontend: `UserDto`, `StreamDto`, `StudentGroupDto`, `StreamWithGroupsDto` in `api.types.ts`; `getStreams()`, `getStreamGroups()`, `createStream()`, `createGroup()` in `InternalApiService`. Topbar shows `streamCode · studentGroupCode` for students.
