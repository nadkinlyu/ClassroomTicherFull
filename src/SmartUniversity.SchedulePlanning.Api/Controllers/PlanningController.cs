using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartUniversity.SchedulePlanning.Api.Configuration;
using SmartUniversity.SchedulePlanning.Api.DTOs;
using SmartUniversity.SchedulePlanning.Api.Services.Planning;

namespace SmartUniversity.SchedulePlanning.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/planning")]
public sealed class PlanningController(PlanningService planning) : ControllerBase
{
    [HttpGet("weeks")]
    public IActionResult Weeks([FromQuery] int semester)
    {
        if (semester is < 1 or > 12)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Семестр не принят", detail: "Номер семестра от 1 до 12. Нечётный семестр — 17 недель, чётный — 18.");
        }

        return Ok(planning.Weeks(semester));
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? semester, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return Ok(await planning.ListAsync(teacherId, semester, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePlanSlotRequest? request, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        if (request is null || request.WorkloadRowId == Guid.Empty)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Пустой запрос", detail: "Укажите строку нагрузки, вид занятия, день и номер пары.");
        }

        return this.From(await planning.CreateAsync(teacherId, request, cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePlanSlotRequest? request, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        if (request is null)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Пустой запрос", detail: "Укажите день и номер пары.");
        }

        return this.From(await planning.UpdateAsync(teacherId, id, request, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return this.From(await planning.DeleteAsync(teacherId, id, cancellationToken));
    }
}
