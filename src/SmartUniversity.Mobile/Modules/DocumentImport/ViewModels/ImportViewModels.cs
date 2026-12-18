using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartUniversity.Mobile.Core.Networking;
using SmartUniversity.Mobile.Modules.DocumentImport.Models;
using SmartUniversity.Mobile.Modules.DocumentImport.Services;

namespace SmartUniversity.Mobile.Modules.DocumentImport.ViewModels;

public partial class ImportHomeViewModel(DocumentImportApiService api) : ObservableObject
{
    public IReadOnlyList<TemplateChoice> Templates { get; } =
    [
        new() { Title = "Сессия факультета", ParserType = "FacultySession" }
    ];

    [ObservableProperty] private TemplateChoice? selectedTemplate;
    [ObservableProperty] private DateTime periodFrom = DateTime.Today;
    [ObservableProperty] private DateTime periodTo = DateTime.Today.AddDays(13);
    [ObservableProperty] private string? alias;
    [ObservableProperty] private string fileName = "Файл не выбран";
    [ObservableProperty] private string fileSize = string.Empty;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;
    private byte[]? _bytes;
    private string _contentType = "application/octet-stream";

    public void SetFile(string name, byte[] bytes, string contentType)
    {
        _bytes = bytes;
        _contentType = contentType;
        FileName = name;
        FileSize = bytes.Length + " байт";
        ErrorMessage = null;
    }

    [RelayCommand]
    private async Task PickFileAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Документ расписания DOCX или XLSX",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, [".docx", ".xlsx"] },
                { DevicePlatform.Android, ["application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] }
            })
        });
        if (file is null)
        {
            return;
        }

        await using var stream = await file.OpenReadAsync();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer);
        SetFile(file.FileName, buffer.ToArray(), file.ContentType ?? "application/octet-stream");
    }

    [RelayCommand]
    private async Task RecognizeAsync()
    {
        if (_bytes is null)
        {
            ErrorMessage = "Сначала выберите файл DOCX или XLSX.";
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var document = await UploadAsync();
            var job = await api.StartAsync(document.Id, SelectedTemplate?.ParserType, DateOnly.FromDateTime(PeriodFrom), DateOnly.FromDateTime(PeriodTo), Alias);
            if (job is null)
            {
                return;
            }

            await Shell.Current.GoToAsync($"{DocumentImportRoutes.Processing}?jobId={job.Id}");
        }
        catch (ApiException ex) when (DocumentImportApiService.TryReadDuplicate(ex, out var documentId, out var jobId))
        {
            await AskDuplicateAsync(documentId, jobId, ex.Message);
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
    private Task OpenHistoryAsync() => Shell.Current.GoToAsync(DocumentImportRoutes.History);

    private async Task<DocumentItem> UploadAsync() =>
        await api.UploadAsync(FileName, _bytes!, _contentType);

    private async Task AskDuplicateAsync(Guid documentId, Guid? jobId, string message)
    {
        var page = Shell.Current.CurrentPage;
        if (page is null)
        {
            ErrorMessage = message;
            return;
        }

        var choice = await page.DisplayActionSheet(message, "Отменить загрузку", null, "Просмотреть прежний результат", "Повторить распознавание");
        if (choice == "Просмотреть прежний результат")
        {
            if (jobId is Guid existing)
            {
                await Shell.Current.GoToAsync($"{DocumentImportRoutes.Result}?jobId={existing}");
            }
            else
            {
                ErrorMessage = "Прежний результат ещё не создан. Можно повторить распознавание.";
            }
        }
        else if (choice == "Повторить распознавание")
        {
            var job = await api.StartAsync(documentId, SelectedTemplate?.ParserType, DateOnly.FromDateTime(PeriodFrom), DateOnly.FromDateTime(PeriodTo), Alias);
            if (job is not null)
            {
                await Shell.Current.GoToAsync($"{DocumentImportRoutes.Processing}?jobId={job.Id}");
            }
        }
    }
}

public partial class ImportProcessingViewModel(DocumentImportApiService api) : ObservableObject
{
    public IReadOnlyList<string> Stages { get; } =
    [
        "Загрузка файла",
        "Определение формата",
        "Извлечение текста",
        "Анализ таблиц",
        "Поиск преподавателя",
        "Проверка результатов"
    ];

    [ObservableProperty] private string jobIdText = string.Empty;
    [ObservableProperty] private string stage = "Загрузка файла";
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy = true;
    private CancellationTokenSource? _poll;

    public async Task StartAsync()
    {
        _poll?.Cancel();
        _poll = new CancellationTokenSource();
        var token = _poll.Token;
        if (!Guid.TryParse(JobIdText, out var jobId))
        {
            ErrorMessage = "Не передан идентификатор задания.";
            IsBusy = false;
            return;
        }

        try
        {
            while (!token.IsCancellationRequested)
            {
                var status = await api.StatusAsync(jobId, token);
                if (status is null)
                {
                    return;
                }

                Stage = string.IsNullOrWhiteSpace(status.Stage) ? status.StatusTitle : status.Stage;
                if (status.Status is "Ready" or "Failed" or "Sent" or "SendFailed")
                {
                    IsBusy = false;
                    if (status.Status == "Failed")
                    {
                        ErrorMessage = status.ErrorMessage;
                        return;
                    }

                    await Shell.Current.GoToAsync($"{DocumentImportRoutes.Result}?jobId={jobId}");
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(1), token);
            }
        }
        catch (OperationCanceledException)
        {
            // экран закрыт
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
            IsBusy = false;
        }
    }

    public void Stop() => _poll?.Cancel();
}

public partial class ImportResultViewModel(DocumentImportApiService api) : ObservableObject
{
    public ObservableCollection<ImportedLessonItem> VisibleLessons { get; } = [];
    private List<ImportedLessonItem> _all = [];

    [ObservableProperty] private string jobIdText = string.Empty;
    [ObservableProperty] private string title = "Результат";
    [ObservableProperty] private string counts = string.Empty;
    [ObservableProperty] private string filter = "Все";
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;

    public IReadOnlyList<string> Filters { get; } = ["Все", "Распознано", "Требуется проверка", "Ошибки"];

    partial void OnFilterChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!Guid.TryParse(JobIdText, out var jobId))
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var result = await api.ResultAsync(jobId);
            if (result is null)
            {
                return;
            }

            Title = result.Job.Title;
            Counts = $"Найдено {result.Job.LessonCount}. Распознано {result.Job.RecognizedCount}. Требуется проверка {result.Job.ReviewCount}. Ошибки {result.Job.ErrorCount}.";
            _all = result.Lessons;
            ApplyFilter();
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
    private Task OpenLessonAsync(ImportedLessonItem? lesson) =>
        lesson is null || !Guid.TryParse(JobIdText, out var jobId)
            ? Task.CompletedTask
            : Shell.Current.GoToAsync($"{DocumentImportRoutes.Edit}?jobId={jobId}&lessonId={lesson.Id}");

    [RelayCommand]
    private Task OpenConfirmAsync() =>
        Guid.TryParse(JobIdText, out var jobId)
            ? Shell.Current.GoToAsync($"{DocumentImportRoutes.Confirm}?jobId={jobId}")
            : Task.CompletedTask;

    private void ApplyFilter()
    {
        VisibleLessons.Clear();
        foreach (var lesson in _all.Where(Matches))
        {
            VisibleLessons.Add(lesson);
        }
    }

    private bool Matches(ImportedLessonItem lesson) => Filter switch
    {
        "Распознано" => lesson.RecognitionStatus == "Recognized",
        "Требуется проверка" => lesson.RecognitionStatus == "NeedsReview",
        "Ошибки" => lesson.RecognitionStatus == "Error",
        _ => true
    };
}

public partial class ImportEditViewModel(DocumentImportApiService api) : ObservableObject
{
    [ObservableProperty] private string jobIdText = string.Empty;
    [ObservableProperty] private string lessonIdText = string.Empty;
    [ObservableProperty] private string lessonDate = string.Empty;
    [ObservableProperty] private string pairNumber = string.Empty;
    [ObservableProperty] private string startTime = string.Empty;
    [ObservableProperty] private string endTime = string.Empty;
    [ObservableProperty] private string subject = string.Empty;
    [ObservableProperty] private string lessonType = string.Empty;
    [ObservableProperty] private string groups = string.Empty;
    [ObservableProperty] private string classroom = string.Empty;
    [ObservableProperty] private string building = string.Empty;
    [ObservableProperty] private string comment = string.Empty;
    [ObservableProperty] private string originalText = string.Empty;
    [ObservableProperty] private string sourceLabel = string.Empty;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!Guid.TryParse(JobIdText, out var jobId) || !Guid.TryParse(LessonIdText, out var lessonId))
        {
            return;
        }

        try
        {
            IsBusy = true;
            var result = await api.ResultAsync(jobId);
            var lesson = result?.Lessons.FirstOrDefault(x => x.Id == lessonId);
            if (lesson is null)
            {
                ErrorMessage = "Занятие не найдено.";
                return;
            }

            LessonDate = lesson.LessonDate?.ToString("yyyy-MM-dd") ?? string.Empty;
            PairNumber = lesson.PairNumber?.ToString() ?? string.Empty;
            StartTime = lesson.StartTime?.ToString("HH:mm") ?? string.Empty;
            EndTime = lesson.EndTime?.ToString("HH:mm") ?? string.Empty;
            Subject = lesson.Subject ?? string.Empty;
            LessonType = lesson.LessonType ?? string.Empty;
            Groups = string.Join(", ", lesson.Groups);
            Classroom = lesson.Classroom ?? string.Empty;
            Building = lesson.Building ?? string.Empty;
            Comment = lesson.Comment ?? string.Empty;
            OriginalText = lesson.OriginalText ?? string.Empty;
            SourceLabel = lesson.PageNumber is int page
                ? $"Страница {page}. Фрагмент: {lesson.SourcePosition}. Просмотр изображения страницы в этой версии не подключён."
                : "Координаты страницы для этого документа не извлекались.";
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
        if (!Guid.TryParse(JobIdText, out var jobId) || !Guid.TryParse(LessonIdText, out var lessonId))
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            short? pair = short.TryParse(PairNumber, out var parsed) ? parsed : null;
            var updated = await api.UpdateAsync(jobId, new
            {
                lessons = new[]
                {
                    new
                    {
                        id = lessonId,
                        lessonDate = string.IsNullOrWhiteSpace(LessonDate) ? null : LessonDate,
                        pairNumber = pair,
                        startTime = string.IsNullOrWhiteSpace(StartTime) ? null : StartTime,
                        endTime = string.IsNullOrWhiteSpace(EndTime) ? null : EndTime,
                        subject = Subject,
                        lessonType = LessonType,
                        groups = Groups.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                        classroom = Classroom,
                        building = Building,
                        comment = Comment,
                        isConfirmed = false,
                        isExcluded = false
                    }
                }
            });
            if (updated is not null && updated.Id != jobId)
            {
                await Shell.Current.GoToAsync($"{DocumentImportRoutes.Result}?jobId={updated.Id}");
                return;
            }

            await Shell.Current.GoToAsync("..");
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

public partial class ImportConfirmViewModel(DocumentImportApiService api) : ObservableObject
{
    public ObservableCollection<LessonChoice> Lessons { get; } = [];

    [ObservableProperty] private string jobIdText = string.Empty;
    [ObservableProperty] private string? resultMessage;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (!Guid.TryParse(JobIdText, out var jobId))
        {
            return;
        }

        try
        {
            IsBusy = true;
            var result = await api.ResultAsync(jobId);
            Lessons.Clear();
            foreach (var lesson in result?.Lessons ?? [])
            {
                Lessons.Add(new LessonChoice { Lesson = lesson, Selected = lesson.RecognitionStatus == "Recognized" && !lesson.IsExcluded });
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

    [RelayCommand]
    private async Task ConfirmRecognizedAsync() => await ConfirmAsync(onlyRecognized: true);

    [RelayCommand]
    private async Task ConfirmSelectedAsync() => await ConfirmAsync(onlyRecognized: false);

    [RelayCommand]
    private async Task SendAsync()
    {
        if (!Guid.TryParse(JobIdText, out var jobId))
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var sent = await api.SendAsync(jobId);
            if (sent is null)
            {
                return;
            }

            ResultMessage = sent.ErrorMessage
                ?? $"Добавлено {sent.Created}, обновлено {sent.Updated}, пропущено {sent.Skipped}, неоднозначно {sent.Ambiguous}, ошибки строк {sent.Errors}.";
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
    private Task OpenScheduleAsync() => Shell.Current.GoToAsync("//main/schedule");

    private async Task ConfirmAsync(bool onlyRecognized)
    {
        if (!Guid.TryParse(JobIdText, out var jobId))
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var ids = Lessons.Where(x => x.Selected).Select(x => x.Lesson.Id).ToArray();
            await api.ConfirmAsync(jobId, ids, onlyRecognized);
            ResultMessage = onlyRecognized ? "Корректные записи подтверждены." : "Выбранные записи подтверждены.";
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

public partial class LessonChoice : ObservableObject
{
    public ImportedLessonItem Lesson { get; set; } = new();
    [ObservableProperty] private bool selected;
}

public partial class ImportHistoryViewModel(DocumentImportApiService api) : ObservableObject
{
    public ObservableCollection<ImportJobItem> Jobs { get; } = [];
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            Jobs.Clear();
            foreach (var job in await api.HistoryAsync() ?? [])
            {
                Jobs.Add(job);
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

    [RelayCommand]
    private async Task OpenAsync(ImportJobItem? job)
    {
        if (job is null)
        {
            return;
        }

        var route = job.Status is "Pending" or "Running"
            ? DocumentImportRoutes.Processing
            : DocumentImportRoutes.Result;
        await Shell.Current.GoToAsync($"{route}?jobId={job.Id}");
    }

    [RelayCommand]
    private async Task RetryAsync(ImportJobItem? job)
    {
        if (job is null)
        {
            return;
        }

        try
        {
            var started = await api.RetryAsync(job.Id);
            if (started is not null)
            {
                await Shell.Current.GoToAsync($"{DocumentImportRoutes.Processing}?jobId={started.Id}");
            }
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
