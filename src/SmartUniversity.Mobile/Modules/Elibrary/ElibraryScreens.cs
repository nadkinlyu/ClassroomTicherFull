using Microsoft.Maui.Controls.Shapes;
using SmartUniversity.Mobile.Modules.Elibrary.Models;
using SmartUniversity.Mobile.Modules.Elibrary.ViewModels;

namespace SmartUniversity.Mobile.Modules.Elibrary;

public sealed class ElibraryHomePage : ContentPage
{
    private readonly ElibraryHubViewModel _viewModel = ElibraryPages.Resolve<ElibraryHubViewModel>();

    public ElibraryHomePage()
    {
        Title = "eLIBRARY";
        BindingContext = _viewModel;

        var password = new Entry { IsPassword = true, Placeholder = "Пароль eLIBRARY" };
        password.SetBinding(Entry.TextProperty, nameof(ElibraryHubViewModel.Password));
        password.SetBinding(Entry.IsPasswordProperty, nameof(ElibraryHubViewModel.IsPasswordHidden));

        var connectPanel = ElibraryUi.Column(
            ElibraryUi.Title("Подключение eLIBRARY"),
            new Label { Text = "Демонстрационный режим: логин demo / пароль demo. Живой eLIBRARY не вызывается." },
            ElibraryUi.TextField("Логин eLIBRARY", nameof(ElibraryHubViewModel.Login)),
            password,
            ElibraryUi.CommandButton("Показать / скрыть пароль", nameof(ElibraryHubViewModel.TogglePasswordCommand), secondary: true),
            new Label { Text = "Пароль сохраняется только в зашифрованном виде при согласии на хранение." },
            ElibraryUi.CommandButton("Подключить аккаунт", nameof(ElibraryHubViewModel.ConnectCommand)),
            ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.ErrorMessage), "ErrorLabel"),
            ElibraryUi.Busy());
        connectPanel.SetBinding(VisualElement.IsVisibleProperty, nameof(ElibraryHubViewModel.IsConnected), converter: new InvertedBoolConverter());

        var accountPanel = ElibraryUi.Column(
            ElibraryUi.Title("Подключённый аккаунт"),
            ElibraryUi.Card(
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.AuthorName)),
                new Label { Text = "AuthorID" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.AuthorId)),
                new Label { Text = "SPIN-код" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.SpinCode)),
                new Label { Text = "Организация" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.Organization)),
                new Label { Text = "Статус" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.ConnectionStatus)),
                new Label { Text = "Публикаций получено" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.PublicationCount)),
                new Label { Text = "Последняя синхронизация" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.LastSyncText)),
                new Label { Text = "Следующее обновление" },
                ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.NextSyncText))),
            new Label { Text = "Этап синхронизации" },
            ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.StageText), "Subtitle"),
            new Label { Text = "Результат" },
            ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.ResultText)),
            ElibraryUi.CommandButton("Синхронизировать", nameof(ElibraryHubViewModel.SyncCommand)),
            ElibraryUi.CommandButton("Проверить подключение", nameof(ElibraryHubViewModel.CheckCommand), secondary: true),
            ElibraryUi.CommandButton("Настройки", nameof(ElibraryHubViewModel.OpenSettingsCommand), secondary: true),
            ElibraryUi.CommandButton("История", nameof(ElibraryHubViewModel.OpenHistoryCommand), secondary: true),
            ElibraryUi.CommandButton("Импорт файла", nameof(ElibraryHubViewModel.OpenImportCommand), secondary: true),
            ElibraryUi.CommandButton("Мои научные труды", nameof(ElibraryHubViewModel.OpenScienceCommand), secondary: true),
            ElibraryUi.CommandButton("Отключить аккаунт", nameof(ElibraryHubViewModel.DisconnectCommand), secondary: true),
            ElibraryUi.BindLabel(nameof(ElibraryHubViewModel.ErrorMessage), "ErrorLabel"),
            ElibraryUi.Busy());
        accountPanel.SetBinding(VisualElement.IsVisibleProperty, nameof(ElibraryHubViewModel.IsConnected));

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Children = { connectPanel, accountPanel }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_viewModel.AppearingCommand.CanExecute(null))
        {
            await _viewModel.AppearingCommand.ExecuteAsync(null);
        }
    }
}

public sealed class ElibraryHistoryPage : ContentPage
{
    private readonly ElibraryHistoryViewModel _viewModel = ElibraryPages.Resolve<ElibraryHistoryViewModel>();

    public ElibraryHistoryPage()
    {
        Title = "История синхронизаций";
        BindingContext = _viewModel;
        var list = new CollectionView { SelectionMode = SelectionMode.None };
        list.SetBinding(ItemsView.ItemsSourceProperty, nameof(ElibraryHistoryViewModel.Items));
        list.ItemTemplate = new DataTemplate(() =>
        {
            var label = new Label();
            label.SetBinding(Label.TextProperty, nameof(ElibraryHistory.Summary));
            return new Border
            {
                Padding = 12,
                Margin = new Thickness(0, 0, 0, 8),
                StrokeThickness = 0,
                BackgroundColor = ElibraryUi.CardColor(),
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                Content = label
            };
        });

        Content = new Grid
        {
            Padding = 16,
            RowDefinitions = [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)],
            Children =
            {
                ElibraryUi.Column(
                    ElibraryUi.Title("История"),
                    ElibraryUi.BindLabel(nameof(ElibraryHistoryViewModel.ErrorMessage), "ErrorLabel"),
                    ElibraryUi.Busy()).WithRow(0),
                list.WithRow(1)
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_viewModel.AppearingCommand.CanExecute(null))
        {
            await _viewModel.AppearingCommand.ExecuteAsync(null);
        }
    }
}

public sealed class ElibrarySettingsPage : ContentPage
{
    private readonly ElibrarySettingsViewModel _viewModel = ElibraryPages.Resolve<ElibrarySettingsViewModel>();

    public ElibrarySettingsPage()
    {
        Title = "Настройки eLIBRARY";
        BindingContext = _viewModel;
        var picker = new Picker { Title = "Периодичность" };
        picker.SetBinding(Picker.ItemsSourceProperty, nameof(ElibrarySettingsViewModel.IntervalOptions));
        picker.SetBinding(Picker.SelectedItemProperty, nameof(ElibrarySettingsViewModel.SelectedInterval));

        Content = new ScrollView
        {
            Content = ElibraryUi.Column(
                ElibraryUi.Title("Настройки синхронизации"),
                ElibraryUi.Toggle("Автоматическая синхронизация", nameof(ElibrarySettingsViewModel.AutoSyncEnabled)),
                picker,
                new Label { Text = "Следующее обновление" },
                ElibraryUi.BindLabel(nameof(ElibrarySettingsViewModel.NextSyncText)),
                ElibraryUi.BindLabel(nameof(ElibrarySettingsViewModel.Notice), "Subtitle"),
                ElibraryUi.CommandButton("Сохранить", nameof(ElibrarySettingsViewModel.SaveCommand)),
                ElibraryUi.CommandButton("Удалить данные авторизации", nameof(ElibrarySettingsViewModel.ClearAuthCommand), secondary: true),
                ElibraryUi.BindLabel(nameof(ElibrarySettingsViewModel.ErrorMessage), "ErrorLabel"),
                ElibraryUi.Busy())
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_viewModel.AppearingCommand.CanExecute(null))
        {
            await _viewModel.AppearingCommand.ExecuteAsync(null);
        }
    }
}

public sealed class ElibraryImportPage : ContentPage
{
    private readonly ElibraryImportViewModel _viewModel = ElibraryPages.Resolve<ElibraryImportViewModel>();

    public ElibraryImportPage()
    {
        Title = "Импорт выгрузки";
        BindingContext = _viewModel;
        Content = new ScrollView
        {
            Content = ElibraryUi.Column(
                ElibraryUi.Title("Штатная выгрузка"),
                new Label { Text = "Поддерживаются JSON, XML, RIS и BibTeX. PDF не используется." },
                ElibraryUi.BindLabel(nameof(ElibraryImportViewModel.FileName), "Subtitle"),
                ElibraryUi.CommandButton("Выбрать файл", nameof(ElibraryImportViewModel.PickCommand), secondary: true),
                ElibraryUi.CommandButton("Загрузить и обработать", nameof(ElibraryImportViewModel.UploadCommand)),
                ElibraryUi.BindLabel(nameof(ElibraryImportViewModel.ResultText)),
                ElibraryUi.BindLabel(nameof(ElibraryImportViewModel.ErrorMessage), "ErrorLabel"),
                ElibraryUi.Busy())
        };
    }
}

internal static class ElibraryPages
{
    public static T Resolve<T>() where T : class
        => IPlatformApplication.Current?.Services.GetService<T>()
           ?? throw new InvalidOperationException($"Сервис {typeof(T).Name} не зарегистрирован.");
}

internal static class ElibraryUi
{
    public static Label Title(string text) => new() { Text = text, Style = Style("PageTitle") };

    public static Label BindLabel(string path, string? style = null)
    {
        var label = new Label();
        if (style is not null)
        {
            label.Style = Style(style);
        }

        label.SetBinding(Label.TextProperty, path);
        return label;
    }

    public static Button CommandButton(string text, string command, bool secondary = false)
    {
        var button = new Button
        {
            Text = text,
            Style = Style(secondary ? "SecondaryButton" : "PrimaryButton")
        };
        button.SetBinding(Button.CommandProperty, command);
        return button;
    }

    public static Entry TextField(string placeholder, string path)
    {
        var entry = new Entry { Placeholder = placeholder };
        entry.SetBinding(Entry.TextProperty, path);
        return entry;
    }

    public static ActivityIndicator Busy()
    {
        var indicator = new ActivityIndicator();
        indicator.SetBinding(ActivityIndicator.IsRunningProperty, "IsBusy");
        indicator.SetBinding(VisualElement.IsVisibleProperty, "IsBusy");
        return indicator;
    }

    public static VerticalStackLayout Column(params IView[] views)
    {
        var layout = new VerticalStackLayout { Padding = 16, Spacing = 10 };
        foreach (var view in views)
        {
            layout.Children.Add(view);
        }

        return layout;
    }

    public static Border Card(params IView[] views)
    {
        var layout = new VerticalStackLayout { Spacing = 4 };
        foreach (var view in views)
        {
            layout.Children.Add(view);
        }

        return new Border
        {
            Padding = 12,
            StrokeThickness = 0,
            BackgroundColor = CardColor(),
            StrokeShape = new RoundRectangle { CornerRadius = 12 },
            Content = layout
        };
    }

    public static HorizontalStackLayout Toggle(string text, string path)
    {
        var toggle = new Switch();
        toggle.SetBinding(Switch.IsToggledProperty, path);
        return new HorizontalStackLayout
        {
            Spacing = 8,
            Children = { toggle, new Label { Text = text, VerticalOptions = LayoutOptions.Center } }
        };
    }

    public static Color CardColor()
        => Application.Current?.Resources.TryGetValue("BrandPrimarySoft", out var value) == true && value is Color color
            ? color
            : Colors.WhiteSmoke;

    private static Style? Style(string key)
        => Application.Current?.Resources.TryGetValue(key, out var value) == true ? value as Style : null;
}

internal static class ElibraryLayout
{
    public static T WithRow<T>(this T view, int row) where T : BindableObject
    {
        Grid.SetRow(view, row);
        return view;
    }
}

internal sealed class InvertedBoolConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => value is bool flag ? !flag : true;

    public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
        => value is bool flag ? !flag : false;
}
