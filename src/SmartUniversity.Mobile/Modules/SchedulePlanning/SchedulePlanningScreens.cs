using SmartUniversity.Mobile.Modules.SchedulePlanning.Models;
using SmartUniversity.Mobile.Modules.SchedulePlanning.ViewModels;

namespace SmartUniversity.Mobile.Modules.SchedulePlanning;

public sealed class PlanningHomePage : ContentPage
{
    private readonly PlanningHomeViewModel _viewModel = SchedulePlanningPages.Resolve<PlanningHomeViewModel>();

    public PlanningHomePage()
    {
        Title = "Нагрузка";
        BindingContext = _viewModel;
        var summary = Bind(nameof(PlanningHomeViewModel.Summary));
        var columns = Bind(nameof(PlanningHomeViewModel.ColumnsText));
        var error = Bind(nameof(PlanningHomeViewModel.ErrorMessage));
        error.TextColor = Colors.DarkRed;
        var busy = new ActivityIndicator();
        busy.SetBinding(ActivityIndicator.IsRunningProperty, nameof(PlanningHomeViewModel.IsBusy));
        busy.SetBinding(ActivityIndicator.IsVisibleProperty, nameof(PlanningHomeViewModel.IsBusy));

        var list = new VerticalStackLayout { Spacing = 8 };
        BindableLayout.SetItemsSource(list, _viewModel.Rows);
        BindableLayout.SetItemTemplate(list, new DataTemplate(() =>
        {
            var button = new Button();
            button.SetBinding(Button.TextProperty, nameof(PlanningRow.Discipline));
            button.Clicked += async (_, _) =>
            {
                if (button.BindingContext is PlanningRow row)
                {
                    await _viewModel.OpenCommand.ExecuteAsync(row);
                }
            };
            return button;
        }));

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Планирование нагрузки", FontSize = 24, FontAttributes = FontAttributes.Bold },
                    new Label { Text = "Нечётный семестр — 17 недель, чётный — 18. Пара занимает 2 часа." },
                    summary,
                    columns,
                    error,
                    busy,
                    new Button { Text = "Загрузить Excel", Command = _viewModel.PickCommand },
                    list
                }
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

    private static Label Bind(string property)
    {
        var label = new Label();
        label.SetBinding(Label.TextProperty, property);
        return label;
    }
}

[QueryProperty(nameof(RowId), "rowId")]
public sealed class PlanEditPage : ContentPage
{
    private readonly PlanEditViewModel _viewModel = SchedulePlanningPages.Resolve<PlanEditViewModel>();

    public PlanEditPage()
    {
        Title = "Пара";
        BindingContext = _viewModel;
        var title = new Label { FontSize = 22, FontAttributes = FontAttributes.Bold };
        title.SetBinding(Label.TextProperty, nameof(PlanEditViewModel.Title));
        var details = new Label();
        details.SetBinding(Label.TextProperty, nameof(PlanEditViewModel.Details));
        var error = new Label { TextColor = Colors.DarkRed };
        error.SetBinding(Label.TextProperty, nameof(PlanEditViewModel.ErrorMessage));
        var busy = new ActivityIndicator();
        busy.SetBinding(ActivityIndicator.IsRunningProperty, nameof(PlanEditViewModel.IsBusy));

        var activities = new Picker { Title = "Вид занятия" };
        activities.ItemDisplayBinding = new Binding(nameof(PlanningActivity.Display));
        activities.SetBinding(Picker.ItemsSourceProperty, nameof(PlanEditViewModel.Activities));
        activities.SetBinding(Picker.SelectedItemProperty, nameof(PlanEditViewModel.SelectedActivity));
        var days = new Picker { Title = "День" };
        days.ItemDisplayBinding = new Binding(nameof(DayChoice.Title));
        days.SetBinding(Picker.ItemsSourceProperty, nameof(PlanEditViewModel.Days));
        days.SetBinding(Picker.SelectedItemProperty, nameof(PlanEditViewModel.SelectedDay));
        var pairs = new Picker { Title = "Пара" };
        pairs.ItemDisplayBinding = new Binding(nameof(PairChoice.Title));
        pairs.SetBinding(Picker.ItemsSourceProperty, nameof(PlanEditViewModel.Pairs));
        pairs.SetBinding(Picker.SelectedItemProperty, nameof(PlanEditViewModel.SelectedPair));

        var slots = new CollectionView();
        slots.SetBinding(ItemsView.ItemsSourceProperty, nameof(PlanEditViewModel.Slots));
        slots.ItemTemplate = new DataTemplate(() =>
        {
            var text = new Label { VerticalOptions = LayoutOptions.Center };
            text.SetBinding(Label.TextProperty, nameof(PlanningSlot.Line));
            var remove = new Button { Text = "Убрать" };
            remove.Clicked += async (_, _) =>
            {
                if (remove.BindingContext is PlanningSlot slot)
                {
                    await _viewModel.DeleteCommand.ExecuteAsync(slot);
                }
            };
            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            grid.Add(text, 0, 0);
            grid.Add(remove, 1, 0);
            return grid;
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    title,
                    details,
                    error,
                    busy,
                    activities,
                    days,
                    pairs,
                    new Button { Text = "Поставить пару", Command = _viewModel.PlaceCommand },
                    slots
                }
            }
        };
    }

    public string? RowId
    {
        set => _viewModel.RowIdText = value;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
