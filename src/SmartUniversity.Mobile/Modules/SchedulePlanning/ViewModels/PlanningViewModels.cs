using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartUniversity.Mobile.Core.Networking;
using SmartUniversity.Mobile.Modules.SchedulePlanning.Models;
using SmartUniversity.Mobile.Modules.SchedulePlanning.Services;

namespace SmartUniversity.Mobile.Modules.SchedulePlanning.ViewModels;

public partial class PlanningHomeViewModel(PlanningApiService api) : ObservableObject
{
    public ObservableCollection<PlanningRow> Rows { get; } = [];

    [ObservableProperty] private string summary = "Файл нагрузки ещё не загружен.";
    [ObservableProperty] private string? columnsText;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;

    [RelayCommand]
    public async Task AppearingAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var rows = await api.RowsAsync();
            Rows.Clear();
            foreach (var row in rows)
            {
                Rows.Add(row);
            }

            Summary = rows.Count == 0
                ? "Файл нагрузки ещё не загружен."
                : $"Строк нагрузки: {rows.Count}. Нечётный семестр — 17 недель, чётный — 18.";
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
    private async Task PickAsync()
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Файл учебной нагрузки XLSX",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, [".xlsx"] },
                { DevicePlatform.Android, ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] }
            })
        });
        if (file is null)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            await using var stream = await file.OpenReadAsync();
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            var imported = await api.ImportAsync(file.FileName, buffer.ToArray());
            Summary = $"{imported.TeacherName ?? "Преподаватель"}, {imported.AcademicYear ?? "год не указан"}, {imported.Department ?? "кафедра не указана"}. Строк нагрузки: {imported.RowCount}.";
            ColumnsText = imported.Columns.Count == 0 ? null : "Столбцы: " + string.Join(", ", imported.Columns);
            await AppearingAsync();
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
    private Task OpenAsync(PlanningRow? row) =>
        row is null ? Task.CompletedTask : Shell.Current.GoToAsync($"{SchedulePlanningRoutes.Edit}?rowId={row.Id:D}");
}

public partial class PlanEditViewModel(PlanningApiService api) : ObservableObject
{
    public IReadOnlyList<DayChoice> Days { get; } =
    [
        new() { Number = 1, Title = "Понедельник" },
        new() { Number = 2, Title = "Вторник" },
        new() { Number = 3, Title = "Среда" },
        new() { Number = 4, Title = "Четверг" },
        new() { Number = 5, Title = "Пятница" },
        new() { Number = 6, Title = "Суббота" }
    ];

    public IReadOnlyList<PairChoice> Pairs { get; } =
    [
        new() { Number = 1, Title = "1 пара" },
        new() { Number = 2, Title = "2 пара" },
        new() { Number = 3, Title = "3 пара" },
        new() { Number = 4, Title = "4 пара" },
        new() { Number = 5, Title = "5 пара" },
        new() { Number = 6, Title = "6 пара" },
        new() { Number = 7, Title = "7 пара" },
        new() { Number = 8, Title = "8 пара" }
    ];

    public ObservableCollection<PlanningActivity> Activities { get; } = [];
    public ObservableCollection<PlanningSlot> Slots { get; } = [];

    [ObservableProperty] private string? rowIdText;
    [ObservableProperty] private string title = "Занятие";
    [ObservableProperty] private string details = "";
    [ObservableProperty] private PlanningActivity? selectedActivity;
    [ObservableProperty] private DayChoice? selectedDay;
    [ObservableProperty] private PairChoice? selectedPair;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;

    public async Task LoadAsync()
    {
        if (!Guid.TryParse(RowIdText, out var id))
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var row = await api.RowAsync(id);
            if (row is null)
            {
                ErrorMessage = "Строка нагрузки не найдена.";
                return;
            }

            Title = row.Discipline;
            Details = $"{row.Section} · {row.StudyForm} · семестр {row.Semester} · {row.WeekRule} Студентов: {row.StudentCount}. Всего часов: {row.TotalHours}.";
            Activities.Clear();
            foreach (var activity in row.Activities)
            {
                Activities.Add(activity);
            }

            SelectedActivity = Activities.FirstOrDefault();
            Slots.Clear();
            foreach (var slot in row.Slots)
            {
                Slots.Add(slot);
            }

            SelectedDay ??= Days[0];
            SelectedPair ??= Pairs[0];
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
    private async Task PlaceAsync()
    {
        if (!Guid.TryParse(RowIdText, out var id) || SelectedActivity is null || SelectedDay is null || SelectedPair is null)
        {
            ErrorMessage = "Выберите вид занятия, день и номер пары.";
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            await api.CreateAsync(id, SelectedActivity.Code, SelectedDay.Number, SelectedPair.Number);
            await LoadAsync();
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
    private async Task DeleteAsync(PlanningSlot? slot)
    {
        if (slot is null)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            await api.DeleteAsync(slot.Id);
            await LoadAsync();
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
