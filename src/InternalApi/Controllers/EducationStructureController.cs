using EducationAssistant.Application.Education;
using EducationAssistant.Domain.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EducationAssistant.InternalApi.Controllers;

[ApiController]
[Route("api/education")]
[Authorize]
public sealed class EducationStructureController : ControllerBase
{
    private readonly IMediator _mediator;

    public EducationStructureController(IMediator mediator) => _mediator = mediator;

    [HttpGet("streams")]
    [ProducesResponseType(typeof(IReadOnlyList<StreamWithGroupsDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StreamWithGroupsDto>>> GetStreams(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetStreamsQuery(), ct);
        return Ok(result);
    }

    [HttpGet("streams/{streamId:int}/groups")]
    [ProducesResponseType(typeof(IReadOnlyList<StudentGroupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudentGroupDto>>> GetGroups(int streamId, CancellationToken ct)
    {
        var result = await _mediator.Send(new GetStreamGroupsQuery(streamId), ct);
        return Ok(result);
    }

    [HttpPost("streams")]
    [ProducesResponseType(typeof(CreateStreamResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreateStreamResponse>> CreateStream(
        [FromBody] CreateStreamRequest request,
        CancellationToken ct)
    {
        if (!IsTeacherOrAdmin())
            return Forbid();

        var result = await _mediator.Send(new CreateStreamCommand(request.Code), ct);
        return Ok(new CreateStreamResponse(result.Ok, result.Reason, result.Stream));
    }

    [HttpPost("groups")]
    [ProducesResponseType(typeof(CreateGroupResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CreateGroupResponse>> CreateGroup(
        [FromBody] CreateGroupRequest request,
        CancellationToken ct)
    {
        if (!IsTeacherOrAdmin())
            return Forbid();

        var result = await _mediator.Send(new CreateStudentGroupCommand(request.StreamId, request.Code), ct);
        return Ok(new CreateGroupResponse(result.Ok, result.Reason, result.Group));
    }

    private bool IsTeacherOrAdmin()
    {
        var roleClaim = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value
                     ?? User.FindFirst("role")?.Value;

        if (roleClaim is null) return false;

        if (int.TryParse(roleClaim, out var roleInt))
            return roleInt == (int)UserRole.Teacher || roleInt == (int)UserRole.Administrator;

        return roleClaim.Equals("Teacher", StringComparison.OrdinalIgnoreCase)
            || roleClaim.Equals("Administrator", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record CreateStreamRequest(string Code);
public sealed record CreateStreamResponse(bool Ok, string? Reason, StreamDto? Stream);

public sealed record CreateGroupRequest(int StreamId, string Code);
public sealed record CreateGroupResponse(bool Ok, string? Reason, StudentGroupDto? Group);
