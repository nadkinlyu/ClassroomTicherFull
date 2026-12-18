namespace SmartUniversity.Elibrary.Api.Models;

public static class ConnectionStatuses
{
    public const string Connected = "Connected";
    public const string Disconnected = "Disconnected";
    public const string AuthExpired = "AuthExpired";
    public const string CaptchaRequired = "CaptchaRequired";
    public const string Error = "Error";
    public const string Pending = "Pending";
}

public static class ProviderTypes
{
    public const string Mock = "Mock";
    public const string File = "File";
    public const string Browser = "Browser";
    public const string Api = "Api";
}

public static class SyncIntervals
{
    public const string Manual = "Manual";
    public const string Weekly = "Weekly";
    public const string Monthly = "Monthly";
}

public static class SyncJobStatuses
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";
}

public static class SyncStages
{
    public const string CheckingConnection = "CheckingConnection";
    public const string FetchingPublications = "FetchingPublications";
    public const string Processing = "Processing";
    public const string DetectingChanges = "DetectingChanges";
    public const string DeliveringToScience = "DeliveringToScience";
    public const string Completed = "Completed";
}

public static class TriggerTypes
{
    public const string Manual = "Manual";
    public const string Scheduled = "Scheduled";
    public const string FileImport = "FileImport";
    public const string Connect = "Connect";
}

public static class DeliveryStatuses
{
    public const string Pending = "Pending";
    public const string Delivered = "Delivered";
    public const string Failed = "Failed";
}

public sealed class ExternalAccount
{
    public Guid Id { get; set; }
    public string TeacherId { get; set; } = "";
    public string Login { get; set; } = "";
    public string? EncryptedCredentials { get; set; }
    public string ProviderType { get; set; } = ProviderTypes.Mock;
    public string ConnectionStatus { get; set; } = ConnectionStatuses.Pending;
    public bool IsActive { get; set; }
    public DateTime ConnectedAt { get; set; }
    public DateTime? LastSuccessfulLoginAt { get; set; }
    public string? LastError { get; set; }

    public AuthorProfile? AuthorProfile { get; set; }
    public ICollection<AuthSession> AuthSessions { get; set; } = [];
    public ICollection<ImportedPublication> Publications { get; set; } = [];
    public ICollection<SyncJob> SyncJobs { get; set; } = [];
}

public sealed class AuthorProfile
{
    public Guid Id { get; set; }
    public Guid ExternalAccountId { get; set; }
    public string? AuthorId { get; set; }
    public string? SpinCode { get; set; }
    public string? Orcid { get; set; }
    public string? FullName { get; set; }
    public string? Organization { get; set; }
    public string? ProfileUrl { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ExternalAccount? ExternalAccount { get; set; }
}

public sealed class AuthSession
{
    public Guid Id { get; set; }
    public Guid ExternalAccountId { get; set; }
    public string EncryptedSessionData { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public bool IsRevoked { get; set; }

    public ExternalAccount? ExternalAccount { get; set; }
}

public sealed class SyncSetting
{
    public Guid Id { get; set; }
    public string TeacherId { get; set; } = "";
    public bool AutoSyncEnabled { get; set; }
    public string SyncInterval { get; set; } = SyncIntervals.Manual;
    public DateTime? NextSyncAt { get; set; }
    public DateTime? LastSyncAt { get; set; }
}

public sealed class SyncJob
{
    public Guid Id { get; set; }
    public string TeacherId { get; set; } = "";
    public Guid ExternalAccountId { get; set; }
    public string TriggerType { get; set; } = TriggerTypes.Manual;
    public string Status { get; set; } = SyncJobStatuses.Queued;
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CurrentStage { get; set; }
    public string? ErrorMessage { get; set; }

    public ExternalAccount? ExternalAccount { get; set; }
    public SyncHistory? History { get; set; }
    public ICollection<DeliveryBatch> DeliveryBatches { get; set; } = [];
}

public sealed class ImportedPublication
{
    public Guid Id { get; set; }
    public Guid ExternalAccountId { get; set; }
    public string ExternalPublicationId { get; set; } = "";
    public string? DOI { get; set; }
    public string? EDN { get; set; }
    public string Title { get; set; } = "";
    public int? PublicationYear { get; set; }
    public string? PublicationType { get; set; }
    public string? RawData { get; set; }
    public string NormalizedData { get; set; } = "";
    public string ContentHash { get; set; } = "";
    public DateTime FirstImportedAt { get; set; }
    public DateTime LastImportedAt { get; set; }

    public ExternalAccount? ExternalAccount { get; set; }
}

public sealed class SyncHistory
{
    public Guid Id { get; set; }
    public Guid SyncJobId { get; set; }
    public string TeacherId { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int ReceivedCount { get; set; }
    public int NewCount { get; set; }
    public int ChangedCount { get; set; }
    public int UnchangedCount { get; set; }
    public int ErrorCount { get; set; }
    public string ResultStatus { get; set; } = "";

    public SyncJob? SyncJob { get; set; }
}

public sealed class DeliveryBatch
{
    public Guid Id { get; set; }
    public Guid SyncJobId { get; set; }
    public string ExternalBatchId { get; set; } = "";
    public string Payload { get; set; } = "";
    public string DeliveryStatus { get; set; } = DeliveryStatuses.Pending;
    public int AttemptCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? LastError { get; set; }
    public string? ResponseData { get; set; }

    public SyncJob? SyncJob { get; set; }
}

public sealed class AuthorMetricSnapshot
{
    public Guid Id { get; set; }
    public Guid ExternalAccountId { get; set; }
    public string Name { get; set; } = "";
    public string? Value { get; set; }
    public string Source { get; set; } = "eLibrary";
    public DateTime ObtainedAt { get; set; }
}
