namespace SmartUniversity.DocumentImport.Api.Models;

public sealed class DocumentFile
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string FileFormat { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public DateTimeOffset UploadedAt { get; set; }
    public string StoragePath { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }

    public List<ImportJob> Jobs { get; set; } = [];
}

public sealed class ImportJob
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Status { get; set; } = JobStatuses.Pending;
    public string? Stage { get; set; }
    public string? TemplateType { get; set; }
    public string? RequestedTemplate { get; set; }
    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string ParserVersion { get; set; } = "1";
    public string TeacherLastName { get; set; } = string.Empty;
    public string TeacherFirstName { get; set; } = string.Empty;
    public string? TeacherMiddleName { get; set; }
    public DateOnly? AcademicWeekStart { get; set; }
    public string? BellsJson { get; set; }
    public string? SpellingsJson { get; set; }
    public string? ContextWarning { get; set; }
    public Guid ScheduleBatchId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? PreviousJobId { get; set; }
    public int Revision { get; set; } = 1;
    public int UtcOffsetMinutes { get; set; } = 120;

    public DocumentFile? Document { get; set; }
    public List<ExtractedLesson> Lessons { get; set; } = [];
    public List<ImportWarning> Warnings { get; set; } = [];
    public List<ImportResult> Results { get; set; } = [];
}

public sealed class ExtractedLesson
{
    public Guid Id { get; set; }
    public Guid ImportJobId { get; set; }
    public string? TeacherName { get; set; }
    public string? TeacherId { get; set; }
    public string TeacherMatch { get; set; } = MatchLevels.None;
    public DateOnly? LessonDate { get; set; }
    public int? DayOfWeek { get; set; }
    public short? PairNumber { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Subject { get; set; }
    public string? LessonType { get; set; }
    public string? Groups { get; set; }
    public string? Classroom { get; set; }
    public string? Building { get; set; }
    public string? Comment { get; set; }
    public string? OriginalText { get; set; }
    public int? PageNumber { get; set; }
    public string? SourcePosition { get; set; }
    public string RecognitionStatus { get; set; } = RecognitionStatuses.NeedsReview;
    public bool IsConfirmed { get; set; }
    public bool IsExcluded { get; set; }
    public string? WeekKind { get; set; }
    public string ExternalId { get; set; } = string.Empty;
    public double? OcrConfidence { get; set; }

    public ImportJob? Job { get; set; }
    public List<ImportWarning> Warnings { get; set; } = [];
}

public sealed class ImportWarning
{
    public Guid Id { get; set; }
    public Guid ImportJobId { get; set; }
    public Guid? ExtractedLessonId { get; set; }
    public string Severity { get; set; } = "Warning";
    public string ErrorCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public ImportJob? Job { get; set; }
    public ExtractedLesson? Lesson { get; set; }
}

public sealed class RecognitionTemplate
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ParserType { get; set; } = string.Empty;
    public string Configuration { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
}

public sealed class ImportResult
{
    public Guid Id { get; set; }
    public Guid ImportJobId { get; set; }
    public Guid? ExternalBatchId { get; set; }
    public DateTimeOffset SentAt { get; set; }
    public int CreatedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int SkippedCount { get; set; }
    public int ErrorCount { get; set; }
    public int AmbiguousCount { get; set; }
    public string? ResponseData { get; set; }
    public string? ErrorMessage { get; set; }
    public bool Delivered { get; set; }

    public ImportJob? Job { get; set; }
}

public sealed class TeacherSpelling
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public string Kind { get; set; } = SpellingKinds.Alias;
}

public static class JobStatuses
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Ready = "Ready";
    public const string Failed = "Failed";
    public const string Sent = "Sent";
    public const string SendFailed = "SendFailed";
}

public static class RecognitionStatuses
{
    public const string Recognized = "Recognized";
    public const string NeedsReview = "NeedsReview";
    public const string Error = "Error";
}

public static class MatchLevels
{
    public const string Exact = "Exact";
    public const string Probable = "Probable";
    public const string None = "None";
    public const string Ambiguous = "Ambiguous";
}

public static class SpellingKinds
{
    public const string Alias = "Alias";
    public const string Namesake = "Namesake";
}

public static class TemplateTypes
{
    public const string FacultySession = "FacultySession";

    public static readonly string[] All = [FacultySession];
}
