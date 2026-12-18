namespace SmartUniversity.Elibrary.Api.DTOs;

public sealed class ConnectRequest
{
    public string? Login { get; set; }
    public string? Password { get; set; }
    public string? ProviderType { get; set; }
    public bool StoreCredentials { get; set; } = true;
}

public sealed class AccountDto
{
    public Guid AccountId { get; set; }
    public string Login { get; set; } = "";
    public string ProviderType { get; set; } = "";
    public string ConnectionStatus { get; set; } = "";
    public bool IsActive { get; set; }
    public DateTime ConnectedAt { get; set; }
    public DateTime? LastSuccessfulLoginAt { get; set; }
    public string? LastError { get; set; }
    public int PublicationCount { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public DateTime? NextSyncAt { get; set; }
}

public sealed class AuthorDto
{
    public string? AuthorId { get; set; }
    public string? SpinCode { get; set; }
    public string? Orcid { get; set; }
    public string? FullName { get; set; }
    public string? Organization { get; set; }
    public string? ProfileUrl { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class MetricDto
{
    public string Name { get; set; } = "";
    public string? Value { get; set; }
    public string Source { get; set; } = "";
    public DateTime ObtainedAt { get; set; }
}

public sealed class CheckConnectionDto
{
    public bool Ok { get; set; }
    public string ConnectionStatus { get; set; } = "";
    public string? Message { get; set; }
    public AuthorDto? Author { get; set; }
}

public sealed class SyncRequest
{
    public string? TriggerType { get; set; }
}

public sealed class SyncJobDto
{
    public Guid Id { get; set; }
    public string TriggerType { get; set; } = "";
    public string Status { get; set; } = "";
    public string? CurrentStage { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public SyncHistoryDto? History { get; set; }
}

public sealed class SyncHistoryDto
{
    public Guid Id { get; set; }
    public Guid SyncJobId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int ReceivedCount { get; set; }
    public int NewCount { get; set; }
    public int ChangedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int ErrorCount { get; set; }
    public string ResultStatus { get; set; } = "";
    public string? TriggerType { get; set; }
    public string? DeliveryStatus { get; set; }
}

public sealed class SyncSettingsDto
{
    public bool AutoSyncEnabled { get; set; }
    public string SyncInterval { get; set; } = "Manual";
    public DateTime? NextSyncAt { get; set; }
    public DateTime? LastSyncAt { get; set; }
}

public sealed class UpdateSyncSettingsRequest
{
    public bool AutoSyncEnabled { get; set; }
    public string? SyncInterval { get; set; }
}

public sealed class DeliveryBatchDto
{
    public Guid Id { get; set; }
    public Guid SyncJobId { get; set; }
    public string ExternalBatchId { get; set; } = "";
    public string DeliveryStatus { get; set; } = "";
    public int AttemptCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? LastError { get; set; }
}

public sealed class ImportFileResultDto
{
    public Guid SyncJobId { get; set; }
    public int ReceivedCount { get; set; }
    public string Message { get; set; } = "";
}

public sealed class ScienceImportAuthorDto
{
    public string? FullName { get; set; }
    public int? AuthorOrder { get; set; }
    public string? Orcid { get; set; }
    public string? ElibraryAuthorId { get; set; }
    public string? SpinCode { get; set; }
    public string? Affiliation { get; set; }
}

public sealed class ScienceImportIndexingDto
{
    public string? Type { get; set; }
    public string? Status { get; set; }
    public string? Source { get; set; }
}

public sealed class ScienceImportPublicationDto
{
    public string? ExternalId { get; set; }
    public string? Title { get; set; }
    public string? AlternativeTitle { get; set; }
    public int? Year { get; set; }
    public DateOnly? PublicationDate { get; set; }
    public string? PublicationType { get; set; }
    public string? Journal { get; set; }
    public string? JournalIssn { get; set; }
    public string? Publisher { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? Volume { get; set; }
    public string? Issue { get; set; }
    public string? PagesFrom { get; set; }
    public string? PagesTo { get; set; }
    public int? PageCount { get; set; }
    public string? Doi { get; set; }
    public string? Edn { get; set; }
    public string? Isbn { get; set; }
    public string? Issn { get; set; }
    public string? Language { get; set; }
    public string? Abstract { get; set; }
    public string? Keywords { get; set; }
    public int? CitationCount { get; set; }
    public List<ScienceImportAuthorDto>? Authors { get; set; }
    public List<ScienceImportIndexingDto>? Indexing { get; set; }
    public string? Url { get; set; }
}

public sealed class ScienceImportBatchDto
{
    public string SchemaVersion { get; set; } = "1.0";
    public string ImportBatchId { get; set; } = "";
    public string Source { get; set; } = "eLibrary";
    public string? TeacherId { get; set; }
    public DateTime ImportedAt { get; set; }
    public List<ScienceImportPublicationDto> Publications { get; set; } = [];
}

public sealed class ScienceImportResultDto
{
    public string ImportBatchId { get; set; } = "";
    public Guid? BatchId { get; set; }
    public int Received { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Linked { get; set; }
    public int Skipped { get; set; }
    public int RequiresReview { get; set; }
    public int ErrorCount { get; set; }
    public string Status { get; set; } = "";
}
