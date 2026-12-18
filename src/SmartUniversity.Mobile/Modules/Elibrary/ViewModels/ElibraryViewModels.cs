using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartUniversity.Mobile.Core.Networking;
using SmartUniversity.Mobile.Modules.Elibrary.Models;
using SmartUniversity.Mobile.Modules.Elibrary.Services;

namespace SmartUniversity.Mobile.Modules.Elibrary.ViewModels;

public partial class ElibraryHubViewModel : ObservableObject
{
    private readonly ElibraryApiService _api;

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isConnected;
    [ObservableProperty] private string login = "demo";
    [ObservableProperty] private string password = "demo";
    [ObservableProperty] private bool isPasswordHidden = true;
    [ObservableProperty] private string authorName = "—";
    [ObservableProperty] private string authorId = "—";
    [ObservableProperty] private string spinCode = "—";
    [ObservableProperty] private string organization = "—";
    [ObservableProperty] private string connectionStatus = "Не подключено";
    [ObservableProperty] private string publicationCount = "0";
    [ObservableProperty] private string lastSyncText = "—";
    [ObservableProperty] private string nextSyncText = "—";
    [ObservableProperty] private string stageText = "";
    [ObservableProperty] private string resultText = "";

    public ElibraryHubViewModel(ElibraryApiService api) => _api = api;

    [RelayCommand]
    private async Task AppearingAsync()
    {
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task ConnectAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var account = await _api.ConnectAsync(new ElibraryConnectBody
            {
                Login = Login.Trim(),
                Password = Password,
                ProviderType = "Mock",
                StoreCredentials = true
            });
            ApplyAccount(account);
            var author = await _api.GetAuthorAsync();
            ApplyAuthor(author);
            ResultText = $"Подключено. Получено публикаций: {account?.PublicationCount ?? 0}.";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void TogglePassword() => IsPasswordHidden = !IsPasswordHidden;

    [RelayCommand]
    private async Task SyncAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            StageText = "Проверка подключения";
            var job = await _api.SyncAsync();
            ApplyJob(job);
            await RefreshAsync();
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CheckAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var check = await _api.CheckAsync();
            ConnectionStatus = check?.ConnectionStatus ?? ConnectionStatus;
            if (check?.Author is not null)
            {
                ApplyAuthor(check.Author);
            }

            ResultText = check?.Ok == true ? "Подключение активно." : (check?.Message ?? "Проверка не пройдена.");
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DisconnectAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            await _api.DisconnectAsync();
            IsConnected = false;
            ConnectionStatus = "Отключено";
            ResultText = "Аккаунт отключён. Сохранённые данные авторизации удалены.";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private Task OpenHistoryAsync() => Shell.Current.GoToAsync(ElibraryRoutes.History);

    [RelayCommand]
    private Task OpenSettingsAsync() => Shell.Current.GoToAsync(ElibraryRoutes.Settings);

    [RelayCommand]
    private Task OpenImportAsync() => Shell.Current.GoToAsync(ElibraryRoutes.Import);

    [RelayCommand]
    private Task OpenScienceAsync() => Shell.Current.GoToAsync("//main/science");

    private async Task RefreshAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var account = await _api.GetAccountAsync();
            if (account is null)
            {
                IsConnected = false;
                ConnectionStatus = "Не подключено";
                return;
            }

            ApplyAccount(account);
            var author = await _api.GetAuthorAsync();
            ApplyAuthor(author);
        }
        catch (ApiException ex) when (ex.StatusCode == 404)
        {
            IsConnected = false;
            ConnectionStatus = "Не подключено";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyAccount(ElibraryAccount? account)
    {
        if (account is null)
        {
            IsConnected = false;
            return;
        }

        IsConnected = account.IsActive;
        Login = account.Login;
        ConnectionStatus = account.ConnectionStatus;
        PublicationCount = account.PublicationCount.ToString();
        LastSyncText = account.LastSyncAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "—";
        NextSyncText = account.NextSyncAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "—";
    }

    private void ApplyAuthor(ElibraryAuthor? author)
    {
        AuthorName = author?.FullName ?? "—";
        AuthorId = author?.AuthorId ?? "—";
        SpinCode = author?.SpinCode ?? "—";
        Organization = author?.Organization ?? "—";
    }

    private void ApplyJob(ElibrarySyncJob? job)
    {
        if (job is null)
        {
            return;
        }

        StageText = StageLabel(job.CurrentStage);
        if (job.History is not null)
        {
            ResultText =
                $"Получено: {job.History.ReceivedCount}\n" +
                $"Новых: {job.History.NewCount}\n" +
                $"Изменено: {job.History.ChangedCount}\n" +
                $"Без изменений: {job.History.UnchangedCount}\n" +
                $"Ошибок: {job.History.ErrorCount}\n" +
                $"Статус: {job.History.ResultStatus}";
        }
        else if (!string.IsNullOrWhiteSpace(job.ErrorMessage))
        {
            ResultText = job.ErrorMessage;
        }
    }

    public static string StageLabel(string? stage) => stage switch
    {
        "CheckingConnection" => "Проверка подключения",
        "FetchingPublications" => "Получение списка публикаций",
        "Processing" => "Обработка данных",
        "DetectingChanges" => "Поиск изменений",
        "DeliveringToScience" => "Передача в Science Service",
        "Completed" => "Завершение синхронизации",
        _ => stage ?? ""
    };
}

public partial class ElibraryHistoryViewModel : ObservableObject
{
    private readonly ElibraryApiService _api;

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string? errorMessage;
    public ObservableCollection<ElibraryHistory> Items { get; } = [];

    public ElibraryHistoryViewModel(ElibraryApiService api) => _api = api;

    [RelayCommand]
    private async Task AppearingAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            Items.Clear();
            var rows = await _api.GetHistoryAsync() ?? [];
            foreach (var row in rows)
            {
                Items.Add(row);
            }
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public partial class ElibrarySettingsViewModel : ObservableObject
{
    private readonly ElibraryApiService _api;
    private static readonly string[] Intervals = ["Manual", "Weekly", "Monthly"];

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool autoSyncEnabled;
    [ObservableProperty] private string selectedInterval = "Manual";
    [ObservableProperty] private string nextSyncText = "—";
    [ObservableProperty] private string notice = "Пароль хранится только в зашифрованном виде при вашем согласии.";

    public IReadOnlyList<string> IntervalOptions => Intervals;

    public ElibrarySettingsViewModel(ElibraryApiService api) => _api = api;

    [RelayCommand]
    private async Task AppearingAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var settings = await _api.GetSettingsAsync();
            if (settings is null)
            {
                return;
            }

            AutoSyncEnabled = settings.AutoSyncEnabled;
            SelectedInterval = settings.SyncInterval;
            NextSyncText = settings.NextSyncAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "—";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var settings = await _api.UpdateSettingsAsync(new ElibrarySettingsBody
            {
                AutoSyncEnabled = AutoSyncEnabled,
                SyncInterval = SelectedInterval
            });
            NextSyncText = settings?.NextSyncAt?.ToLocalTime().ToString("dd.MM.yyyy HH:mm") ?? "—";
            Notice = "Настройки сохранены.";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClearAuthAsync()
    {
        try
        {
            IsBusy = true;
            await _api.DisconnectAsync();
            Notice = "Сохранённые данные авторизации удалены.";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public partial class ElibraryImportViewModel : ObservableObject
{
    private readonly ElibraryApiService _api;

    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private string fileName = "Файл не выбран";
    [ObservableProperty] private string resultText = "";
    private byte[]? _bytes;

    public ElibraryImportViewModel(ElibraryApiService api) => _api = api;

    [RelayCommand]
    private async Task PickAsync()
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Выберите штатную выгрузку",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.WinUI] = [".json", ".xml", ".ris", ".bib"],
                    [DevicePlatform.Android] = ["application/json", "text/xml", "application/xml", "*/*"],
                    [DevicePlatform.iOS] = ["public.json", "public.xml", "public.text"],
                    [DevicePlatform.MacCatalyst] = ["public.json", "public.xml", "public.text"]
                })
            });
            if (file is null)
            {
                return;
            }

            await using var stream = await file.OpenReadAsync();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            _bytes = memory.ToArray();
            FileName = file.FileName;
            ErrorMessage = null;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task UploadAsync()
    {
        if (_bytes is null)
        {
            ErrorMessage = "Сначала выберите файл.";
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            using var content = new MultipartFormDataContent();
            content.Add(new ByteArrayContent(_bytes), "file", FileName);
            var result = await _api.ImportFileAsync(content);
            ResultText = result is null
                ? "Импорт завершён."
                : $"{result.Message} Получено: {result.ReceivedCount}. Задание: {result.SyncJobId:D}";
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
