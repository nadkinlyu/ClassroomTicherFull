using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartUniversity.DocumentImport.Api.Configuration;
using SmartUniversity.DocumentImport.Api.Data;
using SmartUniversity.DocumentImport.Api.DTOs;
using SmartUniversity.DocumentImport.Api.Models;
using SmartUniversity.DocumentImport.Api.Services;
using SmartUniversity.DocumentImport.Api.Services.Integration;
using SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;
using SmartUniversity.DocumentImport.Api.Services.Validation;

namespace SmartUniversity.DocumentImport.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/import")]
public sealed class ImportController(
    DocumentImportDbContext db,
    ITeacherProfileSource profiles,
    IScheduleGateway schedule,
    IOptions<DocumentImportOptions> options) : ControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpPost("start")]
    [ProducesResponseType(typeof(ImportStatusDto), StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Start([FromBody] StartImportRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        var bearer = Bearer();
        if (string.IsNullOrEmpty(userId) || bearer is null)
        {
            return Unauthorized();
        }

        if (request.TemplateType is not null && !TemplateTypes.All.Contains(request.TemplateType))
        {
            return Problem(title: "Некорректные данные", detail: "Неизвестный шаблон.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (request.PeriodFrom is DateOnly from && request.PeriodTo is DateOnly to && (to < from || to.DayNumber - from.DayNumber > 366))
        {
            return Problem(title: "Некорректные данные", detail: "Период пустой или длиннее 366 дней.", statusCode: StatusCodes.Status400BadRequest);
        }

        var document = await db.Documents.FirstOrDefaultAsync(x => x.Id == request.DocumentId && x.UserId == userId && !x.IsDeleted, cancellationToken);
        if (document is null)
        {
            return Problem(title: "Не найдено", detail: "Документ не найден.", statusCode: StatusCodes.Status404NotFound);
        }

        TeacherProfile profile;
        try
        {
            profile = await profiles.GetAsync(bearer, cancellationToken);
        }
        catch (ScheduleUnavailableException ex)
        {
            return Problem(title: "Identity недоступен", detail: ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (request.Aliases is not null || request.Namesakes is not null)
        {
            var old = await db.TeacherSpellings.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
            db.TeacherSpellings.RemoveRange(old);
            foreach (var alias in request.Aliases ?? [])
            {
                if (!string.IsNullOrWhiteSpace(alias))
                {
                    db.TeacherSpellings.Add(new TeacherSpelling { Id = Guid.NewGuid(), UserId = userId, Text = alias.Trim(), Kind = SpellingKinds.Alias });
                }
            }

            foreach (var namesake in request.Namesakes ?? [])
            {
                if (!string.IsNullOrWhiteSpace(namesake.LastName))
                {
                    db.TeacherSpellings.Add(new TeacherSpelling
                    {
                        Id = Guid.NewGuid(),
                        UserId = userId,
                        Text = JsonSerializer.Serialize(namesake, Json),
                        Kind = SpellingKinds.Namesake
                    });
                }
            }
        }

        var spellings = await SpellingsAsync(userId, request, cancellationToken);
        var context = await schedule.LoadContextAsync(bearer, cancellationToken);
        var job = NewJob(document, userId, profile, request.TemplateType, request.PeriodFrom, request.PeriodTo, spellings, context, previous: null, revision: 1);
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        return Accepted(StatusDto(job, document, 0, 0, 0, 0, 0));
    }

    [HttpGet("status/{id:guid}")]
    public async Task<IActionResult> Status(Guid id, CancellationToken cancellationToken)
    {
        var job = await OwnJobAsync(id, cancellationToken);
        return job is null ? NotFoundJob() : Ok(await StatusOfAsync(job, cancellationToken));
    }

    [HttpGet("result/{id:guid}")]
    public async Task<IActionResult> Result(Guid id, CancellationToken cancellationToken)
    {
        var job = await OwnJobAsync(id, cancellationToken);
        if (job is null)
        {
            return NotFoundJob();
        }

        var lessons = await db.ExtractedLessons.AsNoTracking().Where(x => x.ImportJobId == id).OrderBy(x => x.LessonDate).ThenBy(x => x.StartTime).ToListAsync(cancellationToken);
        var warnings = await db.ImportWarnings.AsNoTracking().Where(x => x.ImportJobId == id).ToListAsync(cancellationToken);
        return Ok(new ImportResultViewDto
        {
            Job = await StatusOfAsync(job, cancellationToken),
            Lessons = lessons.Select(x => ToLesson(x, warnings.Where(w => w.ExtractedLessonId == x.Id))).ToList(),
            Warnings = warnings.Where(x => x.ExtractedLessonId is null).Select(ToWarning).ToList()
        });
    }

    [HttpPut("result/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateLessonsRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var job = await db.ImportJobs.Include(x => x.Document).Include(x => x.Lessons).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
        if (job is null)
        {
            return NotFoundJob();
        }

        if (job.Status == JobStatuses.Sent)
        {
            var copy = await ReviseAsync(job, request.Lessons, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, await StatusOfAsync(copy, cancellationToken));
        }

        if (job.Status is not (JobStatuses.Ready or JobStatuses.SendFailed))
        {
            return Problem(title: "Рано править", detail: "Результат ещё не готов.", statusCode: StatusCodes.Status409Conflict);
        }

        ApplyEdits(job.Lessons, request.Lessons);
        await ReplaceLessonWarningsAsync(job, cancellationToken);
        return Ok(await StatusOfAsync(job, cancellationToken));
    }

    [HttpPost("validate/{id:guid}")]
    public async Task<IActionResult> Validate(Guid id, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var job = await db.ImportJobs.Include(x => x.Lessons).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
        if (job is null)
        {
            return NotFoundJob();
        }

        foreach (var lesson in job.Lessons)
        {
            LessonValidator.Apply(lesson);
        }

        await ReplaceLessonWarningsAsync(job, cancellationToken);
        return Ok(await StatusOfAsync(job, cancellationToken));
    }

    [HttpPost("confirm/{id:guid}")]
    public async Task<IActionResult> Confirm(Guid id, [FromBody] ConfirmRequest request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var job = await db.ImportJobs.Include(x => x.Lessons).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
        if (job is null)
        {
            return NotFoundJob();
        }

        if (job.Status is JobStatuses.Pending or JobStatuses.Running or JobStatuses.Failed)
        {
            return Problem(title: "Рано подтверждать", detail: "Распознавание ещё не завершено.", statusCode: StatusCodes.Status409Conflict);
        }

        var selected = request.LessonIds?.ToHashSet() ?? [];
        foreach (var lesson in job.Lessons)
        {
            if (lesson.IsExcluded)
            {
                lesson.IsConfirmed = false;
                continue;
            }

            if (selected.Contains(lesson.Id) || (request.ConfirmRecognized && lesson.RecognitionStatus == RecognitionStatuses.Recognized))
            {
                lesson.IsConfirmed = true;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return Ok(await StatusOfAsync(job, cancellationToken));
    }

    [HttpPost("send/{id:guid}")]
    public async Task<IActionResult> Send(Guid id, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        var bearer = Bearer();
        if (string.IsNullOrEmpty(userId) || bearer is null)
        {
            return Unauthorized();
        }

        var job = await db.ImportJobs.Include(x => x.Document).Include(x => x.Lessons).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
        if (job?.Document is null)
        {
            return NotFoundJob();
        }

        var chosen = job.Lessons.Where(x => x.IsConfirmed && !x.IsExcluded).ToList();
        if (chosen.Count == 0)
        {
            return Problem(title: "Нечего отправлять", detail: "Подтвердите хотя бы одно занятие.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (chosen.Count > 100)
        {
            return Problem(title: "Слишком много строк", detail: "Schedule принимает не больше 100 занятий в одном пакете.", statusCode: StatusCodes.Status400BadRequest);
        }

        var invalid = chosen.Select(x => (Lesson: x, Reason: SendBlock(x))).Where(x => x.Reason is not null).ToList();
        if (invalid.Count > 0)
        {
            return Problem(title: "Результат не готов к отправке", detail: string.Join(" ", invalid.Select(x => x.Reason)), statusCode: StatusCodes.Status400BadRequest);
        }

        var offset = TimeSpan.FromMinutes(job.UtcOffsetMinutes);
        var payload = new
        {
            batchId = job.ScheduleBatchId,
            idempotencyKey = job.IdempotencyKey,
            source = Trim(job.Document.OriginalFileName, 500),
            sourceType = "Json",
            confirmConflicts = false,
            overwriteManualEdits = false,
            lessons = chosen.Select(lesson => new
            {
                subjectName = lesson.Subject,
                lessonTypeCode = ScheduleText.LessonTypeCode(lesson.LessonType),
                room = lesson.Classroom,
                building = lesson.Building,
                groupNames = SplitGroups(lesson.Groups),
                pairNumber = lesson.PairNumber,
                lessonDate = lesson.LessonDate,
                startsAt = ToOffset(lesson.LessonDate, lesson.StartTime, offset),
                endsAt = ToOffset(lesson.LessonDate, lesson.EndTime, offset),
                utcOffsetMinutes = job.UtcOffsetMinutes,
                notes = string.IsNullOrWhiteSpace(lesson.Comment) ? null : lesson.Comment,
                externalId = lesson.ExternalId
            }).ToList()
        };

        var sent = await schedule.SendAsync(bearer, payload, cancellationToken);
        var record = new ImportResult
        {
            Id = Guid.NewGuid(),
            ImportJobId = job.Id,
            SentAt = DateTimeOffset.UtcNow,
            Delivered = sent.Delivered,
            ExternalBatchId = sent.Body?.BatchId,
            CreatedCount = sent.Body?.Created ?? 0,
            UpdatedCount = sent.Body?.Updated ?? 0,
            SkippedCount = sent.Body?.Skipped ?? 0,
            ErrorCount = sent.Body?.Errors ?? 0,
            AmbiguousCount = sent.Body?.Ambiguous ?? 0,
            ResponseData = sent.ResponseJson,
            ErrorMessage = sent.Error
        };
        db.ImportResults.Add(record);
        if (sent.Delivered)
        {
            job.Status = JobStatuses.Sent;
            job.ErrorMessage = null;
        }
        else if (job.Status != JobStatuses.Sent)
        {
            job.Status = JobStatuses.SendFailed;
            job.ErrorMessage = Trim(sent.Error, 2000);
        }

        await db.SaveChangesAsync(cancellationToken);
        var dto = new SendResultDto
        {
            ImportJobId = job.Id,
            Status = job.Status,
            ExternalBatchId = record.ExternalBatchId ?? job.ScheduleBatchId,
            Created = record.CreatedCount,
            Updated = record.UpdatedCount,
            Skipped = record.SkippedCount,
            Ambiguous = record.AmbiguousCount,
            Errors = record.ErrorCount,
            ErrorMessage = record.ErrorMessage
        };
        return sent.Delivered ? Ok(dto) : StatusCode(StatusCodes.Status503ServiceUnavailable, dto);
    }

    [HttpPost("retry/{id:guid}")]
    public async Task<IActionResult> Retry(Guid id, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var job = await db.ImportJobs.Include(x => x.Document).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
        if (job?.Document is null || job.Document.IsDeleted || !System.IO.File.Exists(job.Document.StoragePath))
        {
            return Problem(title: "Не найдено", detail: "Задание или файл не найдены.", statusCode: StatusCodes.Status404NotFound);
        }

        var copy = NewJob(job.Document, userId, new TeacherProfile
        {
            UserId = userId,
            LastName = job.TeacherLastName,
            FirstName = job.TeacherFirstName,
            MiddleName = job.TeacherMiddleName
        }, job.RequestedTemplate, job.PeriodFrom, job.PeriodTo, ToSpellings(Deserialize(job.SpellingsJson)), new ScheduleContext
        {
            AcademicWeekStart = job.AcademicWeekStart,
            Warning = job.ContextWarning
        }, job.Id, job.Revision + 1);
        copy.BellsJson = job.BellsJson;
        db.ImportJobs.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        return Accepted(await StatusOfAsync(copy, cancellationToken));
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var jobs = await db.ImportJobs.AsNoTracking().Include(x => x.Document)
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
        var list = new List<ImportStatusDto>();
        foreach (var job in jobs)
        {
            list.Add(await StatusOfAsync(job, cancellationToken));
        }

        return Ok(list);
    }

    [HttpGet("templates")]
    public async Task<IActionResult> Templates(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(CurrentUser.Id(User)))
        {
            return Unauthorized();
        }

        var templates = await db.RecognitionTemplates.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Id)
            .Select(x => new TemplateDto { Id = x.Id, Name = x.Name, Description = x.Description, ParserType = x.ParserType })
            .ToListAsync(cancellationToken);
        return Ok(templates);
    }

    [HttpGet("spellings")]
    public async Task<IActionResult> GetSpellings(CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        return Ok(await SpellingsAsync(userId, null, cancellationToken));
    }

    [HttpPut("spellings")]
    public async Task<IActionResult> PutSpellings([FromBody] SpellingsDto request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var old = await db.TeacherSpellings.Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        db.TeacherSpellings.RemoveRange(old);
        foreach (var alias in request.Aliases.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            db.TeacherSpellings.Add(new TeacherSpelling { Id = Guid.NewGuid(), UserId = userId, Text = alias.Trim(), Kind = SpellingKinds.Alias });
        }

        foreach (var namesake in request.Namesakes.Where(x => !string.IsNullOrWhiteSpace(x.LastName)))
        {
            db.TeacherSpellings.Add(new TeacherSpelling
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Text = JsonSerializer.Serialize(namesake, Json),
                Kind = SpellingKinds.Namesake
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return Ok(await SpellingsAsync(userId, null, cancellationToken));
    }

    private async Task<ImportJob> ReviseAsync(ImportJob job, List<LessonEditDto> edits, CancellationToken cancellationToken)
    {
        var copy = NewJob(job.Document!, job.UserId, new TeacherProfile
        {
            LastName = job.TeacherLastName,
            FirstName = job.TeacherFirstName,
            MiddleName = job.TeacherMiddleName
        }, job.RequestedTemplate, job.PeriodFrom, job.PeriodTo, ToSpellings(Deserialize(job.SpellingsJson)), new ScheduleContext
        {
            AcademicWeekStart = job.AcademicWeekStart,
            Warning = job.ContextWarning
        }, job.Id, job.Revision + 1);
        copy.BellsJson = job.BellsJson;
        copy.TemplateType = job.TemplateType;
        copy.Status = JobStatuses.Ready;
        copy.Stage = "Проверка результатов";
        copy.StartedAt = DateTimeOffset.UtcNow;
        copy.CompletedAt = DateTimeOffset.UtcNow;
        foreach (var lesson in job.Lessons)
        {
            copy.Lessons.Add(Clone(lesson, copy.Id));
        }

        ApplyEdits(copy.Lessons, edits);
        db.ImportJobs.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceLessonWarningsAsync(copy, cancellationToken);
        return copy;
    }

    private static void ApplyEdits(IEnumerable<ExtractedLesson> lessons, IReadOnlyList<LessonEditDto> edits)
    {
        var map = lessons.ToDictionary(x => x.Id);
        foreach (var edit in edits)
        {
            if (!map.TryGetValue(edit.Id, out var lesson))
            {
                continue;
            }

            lesson.LessonDate = ParseDate(edit.LessonDate) ?? lesson.LessonDate;
            lesson.DayOfWeek = edit.DayOfWeek ?? lesson.DayOfWeek;
            lesson.PairNumber = edit.PairNumber ?? lesson.PairNumber;
            lesson.StartTime = ParseTime(edit.StartTime) ?? lesson.StartTime;
            lesson.EndTime = ParseTime(edit.EndTime) ?? lesson.EndTime;
            lesson.Subject = edit.Subject ?? lesson.Subject;
            lesson.LessonType = edit.LessonType ?? lesson.LessonType;
            if (edit.Groups is not null)
            {
                lesson.Groups = edit.Groups.Count == 0 ? null : string.Join('\n', edit.Groups);
            }

            lesson.Classroom = edit.Classroom ?? lesson.Classroom;
            lesson.Building = edit.Building ?? lesson.Building;
            lesson.Comment = edit.Comment ?? lesson.Comment;
            lesson.IsConfirmed = edit.IsConfirmed;
            lesson.IsExcluded = edit.IsExcluded;
            LessonValidator.Apply(lesson);
        }
    }

    private async Task ReplaceLessonWarningsAsync(ImportJob job, CancellationToken cancellationToken)
    {
        var old = await db.ImportWarnings.Where(x => x.ImportJobId == job.Id && x.ExtractedLessonId != null).ToListAsync(cancellationToken);
        db.ImportWarnings.RemoveRange(old);
        foreach (var lesson in job.Lessons)
        {
            foreach (var problem in LessonValidator.Collect(lesson))
            {
                db.ImportWarnings.Add(new ImportWarning
                {
                    Id = Guid.NewGuid(),
                    ImportJobId = job.Id,
                    ExtractedLessonId = lesson.Id,
                    Severity = problem.Severity,
                    ErrorCode = problem.Code,
                    Message = problem.Message
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<SpellingsDto> SpellingsAsync(string userId, StartImportRequest? request, CancellationToken cancellationToken)
    {
        if (request?.Aliases is not null || request?.Namesakes is not null)
        {
            return new SpellingsDto
            {
                Aliases = request.Aliases?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList() ?? [],
                Namesakes = request.Namesakes?.Where(x => !string.IsNullOrWhiteSpace(x.LastName)).ToList() ?? []
            };
        }

        var rows = await db.TeacherSpellings.AsNoTracking().Where(x => x.UserId == userId).ToListAsync(cancellationToken);
        return new SpellingsDto
        {
            Aliases = rows.Where(x => x.Kind == SpellingKinds.Alias).Select(x => x.Text).ToList(),
            Namesakes = rows.Where(x => x.Kind == SpellingKinds.Namesake).Select(ParseNamesake).Where(x => x is not null).Cast<NamesakeDto>().ToList()
        };
    }

    private static NamesakeDto? ParseNamesake(TeacherSpelling row)
    {
        try
        {
            return JsonSerializer.Deserialize<NamesakeDto>(row.Text, Json);
        }
        catch
        {
            return new NamesakeDto { LastName = row.Text };
        }
    }

    private ImportJob NewJob(DocumentFile document, string userId, TeacherProfile profile, string? template, DateOnly? from, DateOnly? to, SpellingsDto spellings, ScheduleContext context, Guid? previous, int revision)
    {
        var id = Guid.NewGuid();
        return new ImportJob
        {
            Id = id,
            DocumentId = document.Id,
            Document = document,
            UserId = userId,
            Status = JobStatuses.Pending,
            Stage = "Загрузка файла",
            RequestedTemplate = template,
            PeriodFrom = from,
            PeriodTo = to,
            CreatedAt = DateTimeOffset.UtcNow,
            ParserVersion = "2",
            TeacherLastName = profile.LastName,
            TeacherFirstName = profile.FirstName,
            TeacherMiddleName = profile.MiddleName,
            AcademicWeekStart = context.AcademicWeekStart,
            BellsJson = context.Bells.Count == 0 ? null : JsonSerializer.Serialize(context.Bells, Json),
            SpellingsJson = JsonSerializer.Serialize(new StoredSpellings
            {
                Aliases = spellings.Aliases,
                Namesakes = spellings.Namesakes.Select(x => new StoredNamesake { LastName = x.LastName, FirstName = x.FirstName, MiddleName = x.MiddleName }).ToList()
            }, Json),
            ContextWarning = context.Warning,
            ScheduleBatchId = Guid.NewGuid(),
            IdempotencyKey = "di-" + id.ToString("N"),
            PreviousJobId = previous,
            Revision = revision,
            UtcOffsetMinutes = options.Value.DefaultUtcOffsetMinutes
        };
    }

    private async Task<ImportJob?> OwnJobAsync(Guid id, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.Id(User);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return await db.ImportJobs.Include(x => x.Document).FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId, cancellationToken);
    }

    private async Task<ImportStatusDto> StatusOfAsync(ImportJob job, CancellationToken cancellationToken)
    {
        var lessons = await db.ExtractedLessons.AsNoTracking().Where(x => x.ImportJobId == job.Id).Select(x => x.RecognitionStatus).ToListAsync(cancellationToken);
        var imported = await db.ImportResults.AsNoTracking().Where(x => x.ImportJobId == job.Id && x.Delivered).SumAsync(x => x.CreatedCount + x.UpdatedCount, cancellationToken);
        return StatusDto(job, job.Document, lessons.Count, lessons.Count(x => x == RecognitionStatuses.Recognized), lessons.Count(x => x == RecognitionStatuses.NeedsReview), lessons.Count(x => x == RecognitionStatuses.Error), imported);
    }

    private ObjectResult NotFoundJob() =>
        Problem(title: "Не найдено", detail: "Задание импорта не найдено.", statusCode: StatusCodes.Status404NotFound);

    private string? Bearer()
    {
        var header = Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? header[prefix.Length..].Trim() : null;
    }

    private static ImportStatusDto StatusDto(ImportJob job, DocumentFile? document, int lessons, int recognized, int review, int errors, int imported) => new()
    {
        Id = job.Id,
        DocumentId = job.DocumentId,
        DocumentName = document?.OriginalFileName,
        FileFormat = document?.FileFormat,
        Status = job.Status,
        Stage = job.Stage,
        TemplateType = job.TemplateType ?? job.RequestedTemplate,
        ErrorMessage = job.ErrorMessage,
        CreatedAt = job.CreatedAt,
        CompletedAt = job.CompletedAt,
        Revision = job.Revision,
        PreviousJobId = job.PreviousJobId,
        LessonCount = lessons,
        RecognizedCount = recognized,
        ReviewCount = review,
        ErrorCount = errors,
        ImportedCount = imported
    };

    private static LessonViewDto ToLesson(ExtractedLesson lesson, IEnumerable<ImportWarning> warnings) => new()
    {
        Id = lesson.Id,
        TeacherName = lesson.TeacherName,
        TeacherMatch = lesson.TeacherMatch,
        LessonDate = lesson.LessonDate,
        DayOfWeek = lesson.DayOfWeek,
        PairNumber = lesson.PairNumber,
        StartTime = lesson.StartTime,
        EndTime = lesson.EndTime,
        Subject = lesson.Subject,
        LessonType = lesson.LessonType,
        Groups = SplitGroups(lesson.Groups),
        Classroom = lesson.Classroom,
        Building = lesson.Building,
        Comment = lesson.Comment,
        OriginalText = lesson.OriginalText,
        PageNumber = lesson.PageNumber,
        SourcePosition = lesson.SourcePosition,
        RecognitionStatus = lesson.RecognitionStatus,
        IsConfirmed = lesson.IsConfirmed,
        IsExcluded = lesson.IsExcluded,
        ExternalId = lesson.ExternalId,
        OcrConfidence = lesson.OcrConfidence,
        Warnings = warnings.Select(ToWarning).ToList()
    };

    private static WarningDto ToWarning(ImportWarning warning) => new()
    {
        LessonId = warning.ExtractedLessonId,
        Severity = warning.Severity,
        ErrorCode = warning.ErrorCode,
        Message = warning.Message
    };

    private static ExtractedLesson Clone(ExtractedLesson lesson, Guid jobId) => new()
    {
        Id = Guid.NewGuid(),
        ImportJobId = jobId,
        TeacherName = lesson.TeacherName,
        TeacherId = lesson.TeacherId,
        TeacherMatch = lesson.TeacherMatch,
        LessonDate = lesson.LessonDate,
        DayOfWeek = lesson.DayOfWeek,
        PairNumber = lesson.PairNumber,
        StartTime = lesson.StartTime,
        EndTime = lesson.EndTime,
        Subject = lesson.Subject,
        LessonType = lesson.LessonType,
        Groups = lesson.Groups,
        Classroom = lesson.Classroom,
        Building = lesson.Building,
        Comment = lesson.Comment,
        OriginalText = lesson.OriginalText,
        PageNumber = lesson.PageNumber,
        SourcePosition = lesson.SourcePosition,
        RecognitionStatus = lesson.RecognitionStatus,
        IsConfirmed = lesson.IsConfirmed,
        IsExcluded = lesson.IsExcluded,
        WeekKind = lesson.WeekKind,
        ExternalId = lesson.ExternalId,
        OcrConfidence = lesson.OcrConfidence
    };

    private static string? SendBlock(ExtractedLesson lesson)
    {
        if (lesson.RecognitionStatus == RecognitionStatuses.Error)
        {
            return "Строка с ошибкой не отправляется: " + (lesson.Subject ?? "без дисциплины") + ".";
        }

        if (lesson.LessonDate is null || string.IsNullOrWhiteSpace(lesson.Subject) || SplitGroups(lesson.Groups).Count == 0)
        {
            return "Для отправки нужны дата, дисциплина и группа.";
        }

        if (ScheduleText.LessonTypeCode(lesson.LessonType) is null)
        {
            return "Укажите вид занятия.";
        }

        if (string.IsNullOrWhiteSpace(lesson.Classroom) && lesson.PairNumber is null)
        {
            return "Укажите аудиторию или номер пары.";
        }

        if (lesson.StartTime is TimeOnly start && lesson.EndTime is TimeOnly end && end <= start)
        {
            return "Время окончания должно быть позже начала.";
        }

        return null;
    }

    private static List<string> SplitGroups(string? groups) =>
        string.IsNullOrWhiteSpace(groups)
            ? []
            : groups.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    private static DateTimeOffset? ToOffset(DateOnly? date, TimeOnly? time, TimeSpan offset) =>
        date is DateOnly day && time is TimeOnly clock ? new DateTimeOffset(day.ToDateTime(clock), offset) : null;

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static TimeOnly? ParseTime(string? value) =>
        TimeOnly.TryParseExact(value, ["HH:mm", "H:mm", "HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    private static StoredSpellings Deserialize(string? json) =>
        string.IsNullOrWhiteSpace(json) ? new StoredSpellings() : JsonSerializer.Deserialize<StoredSpellings>(json, Json) ?? new StoredSpellings();

    private static SpellingsDto ToSpellings(StoredSpellings stored) => new()
    {
        Aliases = stored.Aliases,
        Namesakes = stored.Namesakes.Select(x => new NamesakeDto
        {
            LastName = x.LastName,
            FirstName = x.FirstName,
            MiddleName = x.MiddleName
        }).ToList()
    };

    private static string Trim(string? value, int length)
    {
        var text = value ?? string.Empty;
        return text.Length <= length ? text : text[..length];
    }
}
