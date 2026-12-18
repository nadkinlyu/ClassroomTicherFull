namespace SmartUniversity.Mobile.Modules.Elibrary.Models;

public sealed class ElibraryAccount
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

public sealed class ElibraryAuthor
{
    public string? AuthorId { get; set; }
    public string? SpinCode { get; set; }
    public string? Orcid { get; set; }
    public string? FullName { get; set; }
    public string? Organization { get; set; }
    public string? ProfileUrl { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class ElibraryMetric
{
    public string Name { get; set; } = "";
    public string? Value { get; set; }
    public string Source { get; set; } = "";
    public DateTime ObtainedAt { get; set; }
}

public sealed class ElibraryCheck
{
    public bool Ok { get; set; }
    public string ConnectionStatus { get; set; } = "";
    public string? Message { get; set; }
    public ElibraryAuthor? Author { get; set; }
}

public sealed class ElibrarySyncJob
{
    public Guid Id { get; set; }
    public string TriggerType { get; set; } = "";
    public string Status { get; set; } = "";
    public string? CurrentStage { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ElibraryHistory? History { get; set; }
}

public sealed class ElibraryHistory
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

    public string Summary =>
        $"{StartedAt.ToLocalTime():dd.MM.yyyy HH:mm} · получено {ReceivedCount}, новых {NewCount}, изменено {ChangedCount} · {ResultStatus}";
}

public sealed class ElibrarySettings
{
    public bool AutoSyncEnabled { get; set; }
    public string SyncInterval { get; set; } = "Manual";
    public DateTime? NextSyncAt { get; set; }
    public DateTime? LastSyncAt { get; set; }
}

public sealed class ElibraryImportResult
{
    public Guid SyncJobId { get; set; }
    public int ReceivedCount { get; set; }
    public string Message { get; set; } = "";
}

public sealed class ElibraryConnectBody
{
    public string Login { get; set; } = "";
    public string Password { get; set; } = "";
    public string ProviderType { get; set; } = "Mock";
    public bool StoreCredentials { get; set; } = true;
}

public sealed class ElibrarySettingsBody
{
    public bool AutoSyncEnabled { get; set; }
    public string SyncInterval { get; set; } = "Manual";
}
