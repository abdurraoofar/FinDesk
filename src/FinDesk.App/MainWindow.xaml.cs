using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace FinDesk.App;

public partial class MainWindow : Window
{
    public const double CompactSidebarBreakpoint = 920d;

    public bool IsCompactMode { get; private set; }
    public bool IsDrawerOpen { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyResponsiveShell(ActualWidth > 0 ? ActualWidth : Width);
        SizeChanged += (_, e) => ApplyResponsiveShell(e.NewSize.Width);
        PreviewKeyDown += OnWindowPreviewKeyDown;
    }

    public void ApplyResponsiveShell(double width)
    {
        var compact = width < CompactSidebarBreakpoint;
        if (compact == IsCompactMode && width > 0)
        {
            UpdateDrawerVisibility();
            return;
        }

        IsCompactMode = compact;
        if (compact)
        {
            IsDrawerOpen = false;
            SidebarColumn.Width = new GridLength(0);
            Grid.SetColumn(MainShell, 0);
            Grid.SetColumnSpan(MainShell, 2);
            Grid.SetColumnSpan(SidebarBorder, 2);
            MenuToggleButton.Visibility = Visibility.Visible;
            DrawerCloseButton.Visibility = Visibility.Visible;
        }
        else
        {
            IsDrawerOpen = false;
            SidebarColumn.Width = new GridLength(248);
            Grid.SetColumn(MainShell, 1);
            Grid.SetColumnSpan(MainShell, 1);
            Grid.SetColumnSpan(SidebarBorder, 1);
            MenuToggleButton.Visibility = Visibility.Collapsed;
            DrawerCloseButton.Visibility = Visibility.Collapsed;
        }

        UpdateDrawerVisibility();
    }

    public void ToggleDrawer(bool open)
    {
        if (!IsCompactMode) return;
        IsDrawerOpen = open;
        UpdateDrawerVisibility();
    }

    private void UpdateDrawerVisibility()
    {
        if (IsCompactMode)
        {
            var vis = IsDrawerOpen ? Visibility.Visible : Visibility.Collapsed;
            SidebarBorder.Visibility = vis;
            DrawerBackdrop.Visibility = vis;
        }
        else
        {
            SidebarBorder.Visibility = Visibility.Visible;
            DrawerBackdrop.Visibility = Visibility.Collapsed;
        }
    }

    private void OnMenuToggleClick(object sender, RoutedEventArgs e) => ToggleDrawer(!IsDrawerOpen);
    private void OnCloseDrawerClick(object sender, RoutedEventArgs e) => ToggleDrawer(false);
    private void OnBackdropClick(object sender, MouseButtonEventArgs e) => ToggleDrawer(false);
    private void OnNavButtonClick(object sender, RoutedEventArgs e) => ToggleDrawer(false);

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsCompactMode && IsDrawerOpen)
        {
            ToggleDrawer(false);
            MenuToggleButton.Focus();
            e.Handled = true;
        }
    }
}
