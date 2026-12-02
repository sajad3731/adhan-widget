using Adhan.App.Services;
using Adhan.App.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Adhan.App;

public sealed partial class MainWindow : Window
{
    private readonly TodayView _today = new();
    private SettingsView? _settings;
    private string _page = "today";
    private string? _language;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"));
        Native.Resize(this, 900, 700);
        Native.SetMinimumSize(this, 380, 480);

        // Closing keeps the app in the tray so Adhan still plays.
        AppWindow.Closing += (_, e) =>
        {
            e.Cancel = true;
            AppWindow.Hide();
        };

        Navigation.SelectedItem = TodayItem;
    }

    /// <summary>Applies the current settings. The settings page is rebuilt only on language change.</summary>
    public void Render()
    {
        var text = AppState.Text;
        Ui.ApplyControlFont();
        TodayItem.FontFamily = SettingsItem.FontFamily = AppTitleBar.FontFamily = Ui.Font;
        Title = AppTitleBar.Title = text["AppName"];
        TodayItem.Content = text["Today"];
        SettingsItem.Content = text["Settings"];

        Root.FlowDirection = text.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        // The title bar stays left to right so it does not collide with the caption buttons.
        AppTitleBar.FlowDirection = FlowDirection.LeftToRight;

        if (_language != text.Language)
        {
            _language = text.Language;
            _settings = null;
            ShowPage();
        }
        _today.Render();
    }

    public void Refresh() => _today.Render();

    private void OnPaneToggleRequested(TitleBar sender, object args) =>
        Navigation.IsPaneOpen = !Navigation.IsPaneOpen;

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        _page = (args.SelectedItem as NavigationViewItem)?.Tag as string ?? "today";
        ShowPage();
    }

    private void ShowPage()
    {
        Host.Children.Clear();
        Host.Children.Add(_page == "settings" ? _settings ??= new SettingsView(this) : _today);
    }
}
