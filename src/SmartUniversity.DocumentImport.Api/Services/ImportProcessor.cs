using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartUniversity.DocumentImport.Api.Configuration;
using SmartUniversity.DocumentImport.Api.Data;
using SmartUniversity.DocumentImport.Api.Models;
using SmartUniversity.DocumentImport.Api.Services.DocumentReaders;
using SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;
using SmartUniversity.DocumentImport.Api.Services.Validation;

namespace SmartUniversity.DocumentImport.Api.Services;

public sealed class ImportProcessor(
    IServiceScopeFactory scopes,
    DocxDocumentReader docx,
    XlsxDocumentReader xlsx,
    ScheduleParserSet parsers,
    IOptions<DocumentImportOptions> options,
    ILogger<ImportProcessor> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task ProcessAsync(Guid jobId, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.Value.ProcessingTimeoutSeconds, 10, 600)));
        try
        {
            await ProcessCoreAsync(jobId, timeout.Token);
        }
        catch (OperationCanceledException)
        {
            await FailAsync(jobId, "Превышено время обработки документа.");
        }
        catch (DocumentReadException ex)
        {
            await FailAsync(jobId, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось обработать задание {JobId}", jobId);
            await FailAsync(jobId, "Не удалось обработать документ. " + ex.Message);
        }
    }

    private async Task ProcessCoreAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DocumentImportDbContext>();
        var job = await db.ImportJobs
            .Include(x => x.Document)
            .Include(x => x.Lessons)
            .Include(x => x.Warnings)
            .FirstOrDefaultAsync(x => x.Id == jobId, cancellationToken)
            ?? throw new DocumentReadException("Задание импорта не найдено.");
        if (job.Document is null || job.Document.IsDeleted || string.IsNullOrWhiteSpace(job.Document.StoragePath) || !File.Exists(job.Document.StoragePath))
        {
            throw new DocumentReadException("Файл документа не найден. Загрузите его снова.");
        }

        if (job.Lessons.Count > 0)
        {
            db.ExtractedLessons.RemoveRange(job.Lessons);
        }

        if (job.Warnings.Count > 0)
        {
            db.ImportWarnings.RemoveRange(job.Warnings);
        }

        await db.SaveChangesAsync(cancellationToken);
        await StageAsync(db, job, "Определение формата", cancellationToken);
        var reader = Reader(job.Document.FileFormat);
        await StageAsync(db, job, "Извлечение текста", cancellationToken);
        var content = reader.Read(job.Document.StoragePath, options.Value.MaxPages);
        await StageAsync(db, job, "Анализ таблиц", cancellationToken);
        var bells = string.IsNullOrWhiteSpace(job.BellsJson)
            ? []
            : JsonSerializer.Deserialize<List<BellPair>>(job.BellsJson, Json) ?? [];
        var outcome = parsers.Parse(content, new ParseContext
        {
            PeriodFrom = job.PeriodFrom,
            PeriodTo = job.PeriodTo,
            AcademicWeekStart = job.AcademicWeekStart,
            Bells = bells
        }, job.RequestedTemplate);
        job.TemplateType = outcome.TemplateType;
        await StageAsync(db, job, "Поиск преподавателя", cancellationToken);
        var spellings = string.IsNullOrWhiteSpace(job.SpellingsJson)
            ? new StoredSpellings()
            : JsonSerializer.Deserialize<StoredSpellings>(job.SpellingsJson, Json) ?? new StoredSpellings();
        var card = new TeacherCard
        {
            UserId = job.UserId,
            LastName = job.TeacherLastName,
            FirstName = job.TeacherFirstName,
            MiddleName = job.TeacherMiddleName,
            Aliases = spellings.Aliases
        };
        var namesakes = spellings.Namesakes.Select(x => new TeacherCard
        {
            LastName = x.LastName,
            FirstName = x.FirstName,
            MiddleName = x.MiddleName
        }).ToList();

        var entities = new List<ExtractedLesson>();
        foreach (var draft in outcome.Lessons)
        {
            var match = TeacherMatcher.Match(draft.TeacherRaw, card, namesakes);
            if (match.Level == MatchLevels.None && !string.IsNullOrWhiteSpace(draft.TeacherRaw))
            {
                continue;
            }

            var lesson = new ExtractedLesson
            {
                Id = Guid.NewGuid(),
                ImportJobId = job.Id,
                TeacherName = draft.TeacherRaw,
                TeacherId = match.UserId,
                TeacherMatch = match.Level,
                LessonDate = draft.Date,
                DayOfWeek = draft.DayOfWeek,
                PairNumber = draft.PairNumber,
                StartTime = draft.Start,
                EndTime = draft.End,
                Subject = draft.Subject,
                LessonType = draft.LessonType,
                Groups = draft.Groups.Count == 0 ? null : string.Join('\n', draft.Groups),
                Classroom = draft.Room,
                Building = draft.Building,
                Comment = draft.Comment,
                OriginalText = Trim(draft.OriginalText, 2000),
                PageNumber = draft.PageNumber,
                SourcePosition = draft.SourcePosition,
                WeekKind = draft.WeekKind,
                ExternalId = ExternalId(job.DocumentId, draft),
                OcrConfidence = draft.OcrConfidence
            };
            LessonValidator.Apply(lesson);
            if (job.PeriodFrom is DateOnly from && lesson.LessonDate is DateOnly lessonDate
                && (lessonDate < from || (job.PeriodTo is DateOnly to && lessonDate > to)))
            {
                if (lesson.RecognitionStatus == RecognitionStatuses.Recognized)
                {
                    lesson.RecognitionStatus = RecognitionStatuses.NeedsReview;
                }
            }

            entities.Add(lesson);
        }

        await StageAsync(db, job, "Проверка результатов", cancellationToken);
        var duplicateIds = MarkDuplicates(entities);
        db.ExtractedLessons.AddRange(entities);
        foreach (var lesson in entities)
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

            if (duplicateIds.Contains(lesson.Id))
            {
                db.ImportWarnings.Add(new ImportWarning
                {
                    Id = Guid.NewGuid(),
                    ImportJobId = job.Id,
                    ExtractedLessonId = lesson.Id,
                    Severity = "Warning",
                    ErrorCode = "Duplicate",
                    Message = "Повторяющееся занятие: та же дата, время, дисциплина и группа."
                });
            }
        }

        foreach (var warning in content.Warnings.Concat(outcome.Warnings))
        {
            db.ImportWarnings.Add(JobWarning(job.Id, "Parser", warning));
        }

        if (!string.IsNullOrWhiteSpace(job.ContextWarning))
        {
            db.ImportWarnings.Add(JobWarning(job.Id, "Schedule", job.ContextWarning));
        }

        if (entities.Count == 0)
        {
            db.ImportWarnings.Add(JobWarning(job.Id, "Teacher", "Занятия этого преподавателя не найдены."));
        }
        else if (entities.Count > 100)
        {
            db.ImportWarnings.Add(JobWarning(job.Id, "Parser", "Занятий этого преподавателя больше 100. Schedule принимает не больше 100 строк в одном пакете: перед отправкой оставьте не больше 100."));
        }

        job.Status = JobStatuses.Ready;
        job.Stage = "Проверка результатов";
        job.CompletedAt = DateTimeOffset.UtcNow;
        job.ErrorMessage = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private IDocumentReader Reader(string format) => format switch
    {
        "docx" => docx,
        "xlsx" => xlsx,
        _ => throw new DocumentReadException("Формат " + format + " не поддерживается. Нужны DOCX или XLSX.")
    };

    private static HashSet<Guid> MarkDuplicates(List<ExtractedLesson> lessons)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new HashSet<Guid>();
        foreach (var lesson in lessons.OrderBy(x => x.LessonDate).ThenBy(x => x.StartTime))
        {
            var key = $"{lesson.LessonDate:yyyy-MM-dd}|{lesson.PairNumber}|{lesson.StartTime}|{lesson.Subject}|{lesson.Groups}|{lesson.Comment}";
            if (!seen.Add(key))
            {
                duplicates.Add(lesson.Id);
                if (lesson.RecognitionStatus == RecognitionStatuses.Recognized)
                {
                    lesson.RecognitionStatus = RecognitionStatuses.NeedsReview;
                }
            }
        }

        return duplicates;
    }

    private async Task FailAsync(Guid jobId, string message)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<DocumentImportDbContext>();
            var job = await db.ImportJobs.FirstOrDefaultAsync(x => x.Id == jobId);
            if (job is null || job.Status is JobStatuses.Ready or JobStatuses.Sent)
            {
                return;
            }

            job.Status = JobStatuses.Failed;
            job.ErrorMessage = Trim(message, 2000);
            job.CompletedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Не удалось записать ошибку задания {JobId}", jobId);
        }
    }

    private static async Task StageAsync(DocumentImportDbContext db, ImportJob job, string stage, CancellationToken cancellationToken)
    {
        job.Stage = stage;
        if (job.Status == JobStatuses.Pending)
        {
            job.Status = JobStatuses.Running;
            job.StartedAt ??= DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static ImportWarning JobWarning(Guid jobId, string code, string message) => new()
    {
        Id = Guid.NewGuid(),
        ImportJobId = jobId,
        Severity = "Warning",
        ErrorCode = code,
        Message = Trim(message, 1000)
    };

    private static string ExternalId(Guid documentId, LessonDraft draft)
    {
        var raw = $"{documentId:N}|{draft.SourcePosition}|{draft.WeekKind}|{string.Join(',', draft.Groups)}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        return "di-" + hash[..32];
    }

    private static string Trim(string? value, int length)
    {
        var text = value ?? string.Empty;
        return text.Length <= length ? text : text[..length];
    }
}

public sealed class StoredSpellings
{
    public List<string> Aliases { get; set; } = [];
    public List<StoredNamesake> Namesakes { get; set; } = [];
}

public sealed class StoredNamesake
{
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? MiddleName { get; set; }
}

public sealed class ImportQueue(IServiceScopeFactory scopes)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<int> RecoverAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DocumentImportDbContext>();
        var stale = await db.ImportJobs.Where(x => x.Status == JobStatuses.Running).ToListAsync(cancellationToken);
        foreach (var job in stale)
        {
            job.Status = JobStatuses.Pending;
            job.Stage = "Ожидание после перезапуска";
            job.StartedAt = null;
        }

        await db.SaveChangesAsync(cancellationToken);
        return stale.Count;
    }

    public async Task<Guid?> ClaimAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<DocumentImportDbContext>();
            var job = await db.ImportJobs.Where(x => x.Status == JobStatuses.Pending)
                .OrderBy(x => x.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (job is null)
            {
                return null;
            }

            job.Status = JobStatuses.Running;
            job.StartedAt = DateTimeOffset.UtcNow;
            job.Stage = "Определение формата";
            await db.SaveChangesAsync(cancellationToken);
            return job.Id;
        }
        finally
        {
            _gate.Release();
        }
    }
}

public sealed class ImportJobWorker(ImportQueue queue, ImportProcessor processor, IOptions<DocumentImportOptions> options, ILogger<ImportJobWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var recovered = await queue.RecoverAsync(stoppingToken);
        if (recovered > 0)
        {
            logger.LogInformation("Возвращено в очередь незавершённых заданий: {Count}", recovered);
        }

        var slots = new SemaphoreSlim(Math.Clamp(options.Value.MaxConcurrentJobs, 1, 4));
        while (!stoppingToken.IsCancellationRequested)
        {
            await slots.WaitAsync(stoppingToken);
            var id = await queue.ClaimAsync(stoppingToken);
            if (id is null)
            {
                slots.Release();
                await Task.Delay(TimeSpan.FromMilliseconds(400), stoppingToken);
                continue;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await processor.ProcessAsync(id.Value, stoppingToken);
                }
                finally
                {
                    slots.Release();
                }
            }, stoppingToken);
        }
    }
}
