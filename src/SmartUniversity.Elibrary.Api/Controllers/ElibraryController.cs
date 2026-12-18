using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartUniversity.Elibrary.Api.Configuration;
using SmartUniversity.Elibrary.Api.DTOs;
using SmartUniversity.Elibrary.Api.Services;
using SmartUniversity.Elibrary.Api.Services.Authentication;

namespace SmartUniversity.Elibrary.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/elibrary")]
public sealed class ElibraryController : ControllerBase
{
    private readonly ElibraryAccountService _service;
    private readonly ElibraryOptions _options;

    public ElibraryController(ElibraryAccountService service, IOptions<ElibraryOptions> options)
    {
        _service = service;
        _options = options.Value;
    }

    [HttpPost("connect")]
    public async Task<IActionResult> Connect([FromBody] ConnectRequest request, CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var (status, account, title, detail) = await _service.ConnectAsync(teacherId, request, cancellationToken);
        return status switch
        {
            200 => Ok(account),
            _ => Problem(statusCode: status, title: title, detail: detail)
        };
    }

    [HttpGet("account")]
    public async Task<IActionResult> GetAccount(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var account = await _service.GetAccountAsync(teacherId, cancellationToken);
        return account is null
            ? Problem(statusCode: 404, title: "Не найдено", detail: "Подключённый аккаунт eLIBRARY не найден.")
            : Ok(account);
    }

    [HttpDelete("account")]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var (status, title, detail) = await _service.DisconnectAsync(teacherId, cancellationToken);
        return status == 204 ? NoContent() : Problem(statusCode: status, title: title, detail: detail);
    }

    [HttpPost("check")]
    public async Task<IActionResult> Check(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        return Ok(await _service.CheckAsync(teacherId, cancellationToken));
    }

    [HttpGet("author")]
    public async Task<IActionResult> Author(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var author = await _service.GetAuthorAsync(teacherId, cancellationToken);
        return author is null
            ? Problem(statusCode: 404, title: "Не найдено", detail: "Сведения об авторе отсутствуют.")
            : Ok(author);
    }

    [HttpGet("metrics")]
    public async Task<IActionResult> Metrics(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        return Ok(await _service.GetMetricsAsync(teacherId, cancellationToken));
    }

    [HttpPost("sync")]
    public async Task<IActionResult> Sync([FromBody] SyncRequest? request, CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var (status, job, title, detail) = await _service.StartSyncAsync(
            teacherId,
            string.IsNullOrWhiteSpace(request?.TriggerType) ? "Manual" : request!.TriggerType!,
            cancellationToken);
        return status switch
        {
            202 => Accepted(job),
            _ => Problem(statusCode: status, title: title, detail: detail)
        };
    }

    [HttpGet("sync/{id:guid}")]
    public async Task<IActionResult> SyncStatus(Guid id, CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var job = await _service.GetJobAsync(teacherId, id, cancellationToken);
        return job is null
            ? Problem(statusCode: 404, title: "Не найдено", detail: "Задание синхронизации не найдено.")
            : Ok(job);
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        return Ok(await _service.GetHistoryAsync(teacherId, cancellationToken));
    }

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        return Ok(await _service.GetSettingsAsync(teacherId, cancellationToken));
    }

    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateSyncSettingsRequest request, CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        return Ok(await _service.UpdateSettingsAsync(teacherId, request, cancellationToken));
    }

    [HttpPost("import-file")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> ImportFile(IFormFile file, CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        if (file is null || file.Length == 0)
        {
            return Problem(statusCode: 400, title: "Некорректный запрос", detail: "Файл не передан.");
        }

        if (file.Length > _options.MaxImportFileBytes)
        {
            return Problem(statusCode: 400, title: "Слишком большой файл", detail: $"Максимальный размер: {_options.MaxImportFileBytes} байт.");
        }

        await using var stream = file.OpenReadStream();
        var (status, result, title, detail) = await _service.ImportFileAsync(teacherId, stream, file.FileName, cancellationToken);
        return status == 200 ? Ok(result) : Problem(statusCode: status, title: title, detail: detail);
    }

    [HttpGet("deliveries")]
    public async Task<IActionResult> Deliveries(CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        return Ok(await _service.GetDeliveriesAsync(teacherId, cancellationToken));
    }

    [HttpPost("deliveries/{id:guid}/retry")]
    public async Task<IActionResult> RetryDelivery(Guid id, CancellationToken cancellationToken)
    {
        if (!TeacherContext.TryGetTeacherId(User, out var teacherId))
        {
            return Unauthorized();
        }

        var (status, batch, title, detail) = await _service.RetryDeliveryAsync(teacherId, id, cancellationToken);
        return status == 200 ? Ok(batch) : Problem(statusCode: status, title: title, detail: detail);
    }
}
