using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EducationAssistant.Application.Analytics;
using EducationAssistant.Application.Analytics.Teacher;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EducationAssistant.InternalApi.Controllers;

[ApiController]
[Route("api/analytics")]
[Authorize]
public sealed class AnalyticsController : ControllerBase
{
    private readonly IMediator _mediator;

    public AnalyticsController(IMediator mediator) => _mediator = mediator;

    // ── Student: personal analytics ──────────────────────────────────────────

    [HttpGet("me")]
    [ProducesResponseType(typeof(StudentAnalyticsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<StudentAnalyticsResponse>> GetMyAnalytics(CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _mediator.Send(new GetMyAnalyticsQuery(userId), ct);
        return Ok(result);
    }

    // ── Teacher: list of assigned groups ─────────────────────────────────────

    [HttpGet("teacher/groups")]
    [ProducesResponseType(typeof(IReadOnlyList<TeacherGroupDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TeacherGroupDto>>> GetTeacherGroups(CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _mediator.Send(new GetTeacherGroupsQuery(userId), ct);
        return Ok(result);
    }

    // ── Teacher: students of a group ─────────────────────────────────────────

    [HttpGet("teacher/groups/{groupId:int}/students")]
    [ProducesResponseType(typeof(IReadOnlyList<TeacherStudentListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTeacherGroupStudents(int groupId, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _mediator.Send(new GetTeacherGroupStudentsQuery(userId, groupId), ct);
        if (result.Forbidden)
            return Forbid();

        return Ok(result.Students);
    }

    // ── Teacher: group analytics ──────────────────────────────────────────────

    [HttpGet("teacher/groups/{groupId:int}")]
    [ProducesResponseType(typeof(TeacherGroupAnalyticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTeacherGroupAnalytics(int groupId, [FromQuery] int? labId, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _mediator.Send(new GetTeacherGroupAnalyticsQuery(userId, groupId, labId), ct);
        if (result.Forbidden)
            return Forbid();

        return Ok(result.Response);
    }

    // ── Teacher: individual student analytics ─────────────────────────────────

    [HttpGet("teacher/groups/{groupId:int}/students/{studentId:int}")]
    [ProducesResponseType(typeof(TeacherStudentAnalyticsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTeacherStudentAnalytics(int groupId, int studentId, [FromQuery] int? labId, CancellationToken ct)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var result = await _mediator.Send(new GetTeacherStudentAnalyticsQuery(userId, groupId, studentId, labId), ct);
        if (result.Forbidden)
            return Forbid();

        return Ok(result.Response);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private bool TryGetUserId(out int userId)
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return int.TryParse(raw, out userId);
    }
}
