using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartUniversity.SchedulePlanning.Api.Configuration;
using SmartUniversity.SchedulePlanning.Api.Services.Workload;

namespace SmartUniversity.SchedulePlanning.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/workload")]
public sealed class WorkloadController(WorkloadService workload) : ControllerBase
{
    [HttpPost("import")]
    [RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        if (file is null || file.Length == 0)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Файл не передан", detail: "Приложите файл Excel (.xlsx).");
        }

        if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Неверный формат", detail: "Нужен файл Excel .xlsx. PDF и другие форматы не принимаются.");
        }

        await using var stream = file.OpenReadStream();
        var result = await workload.ImportAsync(teacherId, file.FileName, stream, cancellationToken);
        return this.From(result);
    }

    [HttpGet("imports")]
    public async Task<IActionResult> Imports(CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return Ok(await workload.ListImportsAsync(teacherId, cancellationToken));
    }

    [HttpGet("imports/{id:guid}")]
    public async Task<IActionResult> ImportById(Guid id, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return this.From(await workload.GetImportAsync(teacherId, id, cancellationToken));
    }

    [HttpDelete("imports/{id:guid}")]
    public async Task<IActionResult> DeleteImport(Guid id, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return this.From(await workload.DeleteImportAsync(teacherId, id, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Rows([FromQuery] Guid? importId, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return Ok(await workload.ListRowsAsync(teacherId, importId, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Row(Guid id, CancellationToken cancellationToken)
    {
        if (CurrentUser.Id(User) is not string teacherId)
        {
            return Unauthorized();
        }

        return this.From(await workload.GetRowAsync(teacherId, id, cancellationToken));
    }
}
