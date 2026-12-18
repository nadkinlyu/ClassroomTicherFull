using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SmartUniversity.Mobile.Core.Configuration;
using SmartUniversity.Mobile.Core.Networking;
using SmartUniversity.Mobile.Modules.Identity.Services;
using SmartUniversity.Mobile.Modules.Science.Services;
using SmartUniversity.Mobile.Modules.Science.ViewModels;

namespace SmartUniversity.Mobile.Modules.Identity.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly IdentityApiService _identity;
    private readonly IServiceEndpoints _endpoints;
    private readonly ScienceFeed _science;

    [ObservableProperty] private string displayName = "Преподаватель";
    [ObservableProperty] private string department = string.Empty;
    [ObservableProperty] private string position = string.Empty;
    [ObservableProperty] private string? photoUrl;
    [ObservableProperty] private string? errorMessage;
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string scienceTotalText = "Всего: —";
    [ObservableProperty] private string scienceYearText = "За текущий год: —";
    [ObservableProperty] private string scienceHirschText = "Индекс Хирша: —";
    [ObservableProperty] private string scienceUpdatedText = "Обновление: —";
    [ObservableProperty] private string? scienceNotice;

    public HomeViewModel(IdentityApiService identity, IServiceEndpoints endpoints, ScienceFeed science)
    {
        _identity = identity;
        _endpoints = endpoints;
        _science = science;
    }

    [RelayCommand]
    private async Task AppearingAsync()
    {
        try
        {
            IsBusy = true;
            ErrorMessage = null;
            var profile = await _identity.GetProfileAsync();
            if (profile is not null)
            {
                DisplayName = profile.ShortName;
                Department = profile.Department ?? "Кафедра не указана";
                Position = profile.Position ?? "Должность не указана";
                PhotoUrl = string.IsNullOrWhiteSpace(profile.PhotoUrl)
                    ? null
                    : new Uri(_endpoints.GetBaseAddress(ServiceNames.Identity), profile.PhotoUrl.TrimStart('/')).ToString();
            }
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        try
        {
            var snapshot = await _science.SummaryAsync();
            ScienceNotice = snapshot.Notice;
            var statistics = snapshot.Value;
            ScienceTotalText = "Всего: " + (statistics is null ? "—" : statistics.TotalPublications.ToString());
            ScienceYearText = "За текущий год: " + (statistics is null ? "—" : statistics.CurrentYearPublications.ToString());
            ScienceHirschText = ScienceHomeViewModel.HirschLine(statistics?.Hirsch);
            ScienceUpdatedText = statistics?.DataUpdatedAt is DateTime updated
                ? "Обновление: " + updated.ToLocalTime().ToString("dd.MM.yyyy HH:mm")
                : "Обновление: нет данных";
        }
        catch (Exception)
        {
            ScienceNotice = "Научная деятельность сейчас недоступна.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand] private Task OpenScheduleAsync() => Shell.Current.GoToAsync("//main/schedule");
    [RelayCommand] private Task OpenImportAsync() => Shell.Current.GoToAsync("document-import");
    [RelayCommand] private Task OpenScienceAsync() => Shell.Current.GoToAsync("//main/science");
    [RelayCommand] private Task OpenElibraryAsync() => Shell.Current.GoToAsync("elibrary");
    [RelayCommand] private Task OpenProfileAsync() => Shell.Current.GoToAsync("//main/profile");
    [RelayCommand] private Task OpenSettingsAsync() => Shell.Current.GoToAsync("settings");
    [RelayCommand] private Task OpenPlanningAsync() => Shell.Current.GoToAsync("schedule-planning");
}
