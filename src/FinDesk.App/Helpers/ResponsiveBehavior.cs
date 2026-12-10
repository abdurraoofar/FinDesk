using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace FinDesk.App.Helpers;

/// <summary>
/// Attached layout behaviors that adapt WPF Grids and UniformGrids across wide, medium, and narrow window widths.
/// </summary>
public static class ResponsiveBehavior
{
    public static readonly DependencyProperty AdaptiveColumnsProperty =
        DependencyProperty.RegisterAttached(
            "AdaptiveColumns",
            typeof(bool),
            typeof(ResponsiveBehavior),
            new PropertyMetadata(false, OnAdaptiveColumnsChanged));

    public static readonly DependencyProperty WideColumnsProperty =
        DependencyProperty.RegisterAttached("WideColumns", typeof(int), typeof(ResponsiveBehavior), new PropertyMetadata(4));

    public static readonly DependencyProperty MediumColumnsProperty =
        DependencyProperty.RegisterAttached("MediumColumns", typeof(int), typeof(ResponsiveBehavior), new PropertyMetadata(2));

    public static readonly DependencyProperty NarrowColumnsProperty =
        DependencyProperty.RegisterAttached("NarrowColumns", typeof(int), typeof(ResponsiveBehavior), new PropertyMetadata(1));

    public static readonly DependencyProperty MediumBreakpointProperty =
        DependencyProperty.RegisterAttached("MediumBreakpoint", typeof(double), typeof(ResponsiveBehavior), new PropertyMetadata(880d));

    public static readonly DependencyProperty NarrowBreakpointProperty =
        DependencyProperty.RegisterAttached("NarrowBreakpoint", typeof(double), typeof(ResponsiveBehavior), new PropertyMetadata(500d));

    public static readonly DependencyProperty StackBelowWidthProperty =
        DependencyProperty.RegisterAttached(
            "StackBelowWidth",
            typeof(double),
            typeof(ResponsiveBehavior),
            new PropertyMetadata(0d, OnStackBelowWidthChanged));

    public static bool GetAdaptiveColumns(DependencyObject obj) => (bool)obj.GetValue(AdaptiveColumnsProperty);
    public static void SetAdaptiveColumns(DependencyObject obj, bool value) => obj.SetValue(AdaptiveColumnsProperty, value);

    public static int GetWideColumns(DependencyObject obj) => (int)obj.GetValue(WideColumnsProperty);
    public static void SetWideColumns(DependencyObject obj, int value) => obj.SetValue(WideColumnsProperty, value);

    public static int GetMediumColumns(DependencyObject obj) => (int)obj.GetValue(MediumColumnsProperty);
    public static void SetMediumColumns(DependencyObject obj, int value) => obj.SetValue(MediumColumnsProperty, value);

    public static int GetNarrowColumns(DependencyObject obj) => (int)obj.GetValue(NarrowColumnsProperty);
    public static void SetNarrowColumns(DependencyObject obj, int value) => obj.SetValue(NarrowColumnsProperty, value);

    public static double GetMediumBreakpoint(DependencyObject obj) => (double)obj.GetValue(MediumBreakpointProperty);
    public static void SetMediumBreakpoint(DependencyObject obj, double value) => obj.SetValue(MediumBreakpointProperty, value);

    public static double GetNarrowBreakpoint(DependencyObject obj) => (double)obj.GetValue(NarrowBreakpointProperty);
    public static void SetNarrowBreakpoint(DependencyObject obj, double value) => obj.SetValue(NarrowBreakpointProperty, value);

    public static double GetStackBelowWidth(DependencyObject obj) => (double)obj.GetValue(StackBelowWidthProperty);
    public static void SetStackBelowWidth(DependencyObject obj, double value) => obj.SetValue(StackBelowWidthProperty, value);

    private static void OnAdaptiveColumnsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UniformGrid grid) return;

        grid.SizeChanged -= OnUniformGridSizeChanged;
        grid.Loaded -= OnUniformGridLoaded;
        if ((bool)e.NewValue)
        {
            grid.SizeChanged += OnUniformGridSizeChanged;
            grid.Loaded += OnUniformGridLoaded;
            UpdateUniformGridColumns(grid);
        }
    }

    private static void OnUniformGridLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is UniformGrid grid)
            UpdateUniformGridColumns(grid);
    }

    private static void OnUniformGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is UniformGrid grid)
            UpdateUniformGridColumns(grid);
    }

    private static void UpdateUniformGridColumns(UniformGrid grid)
    {
        var width = grid.ActualWidth;
        if (width <= 0) return;

        var narrowBp = GetNarrowBreakpoint(grid);
        var mediumBp = GetMediumBreakpoint(grid);

        int target = width < narrowBp
            ? GetNarrowColumns(grid)
            : width < mediumBp
                ? GetMediumColumns(grid)
                : GetWideColumns(grid);

        if (grid.Columns != target)
            grid.Columns = Math.Max(1, target);

        // Adjust card margins cleanly so stacked/wrapped cards keep uniform vertical gaps without trailing right-edge offset.
        for (var i = 0; i < grid.Children.Count; i++)
        {
            if (grid.Children[i] is not FrameworkElement child) continue;
            var col = i % target;
            var isLastInRow = col == target - 1 || i == grid.Children.Count - 1;
            var isLastRow = i >= grid.Children.Count - ((grid.Children.Count - 1) % target + 1);
            child.Margin = new Thickness(
                0,
                0,
                isLastInRow ? 0 : 12,
                isLastRow ? 0 : 12);
        }
    }

    private static void OnStackBelowWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Grid grid) return;

        grid.SizeChanged -= OnSplitGridSizeChanged;
        grid.Loaded -= OnSplitGridLoaded;
        if ((double)e.NewValue > 0)
        {
            grid.SizeChanged += OnSplitGridSizeChanged;
            grid.Loaded += OnSplitGridLoaded;
            UpdateSplitGrid(grid);
        }
    }

    private static void OnSplitGridLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Grid grid)
            UpdateSplitGrid(grid);
    }

    private static void OnSplitGridSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Grid grid)
            UpdateSplitGrid(grid);
    }

    private static readonly DependencyProperty SavedColumnWidthsProperty =
        DependencyProperty.RegisterAttached("SavedColumnWidths", typeof(GridLength[]), typeof(ResponsiveBehavior), new PropertyMetadata(null));

    private static readonly DependencyProperty IsSecondaryColumnProperty =
        DependencyProperty.RegisterAttached("IsSecondaryColumn", typeof(bool), typeof(ResponsiveBehavior), new PropertyMetadata(false));

    private static void UpdateSplitGrid(Grid grid)
    {
        var width = grid.ActualWidth;
        if (width <= 0 || grid.ColumnDefinitions.Count < 3) return;

        var threshold = GetStackBelowWidth(grid);
        var stacked = width < threshold;

        if (grid.RowDefinitions.Count < 3)
        {
            grid.RowDefinitions.Clear();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(0) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        if (grid.GetValue(SavedColumnWidthsProperty) is not GridLength[] savedCols)
        {
            savedCols = [grid.ColumnDefinitions[0].Width, grid.ColumnDefinitions[1].Width, grid.ColumnDefinitions[2].Width];
            grid.SetValue(SavedColumnWidthsProperty, savedCols);
        }

        if (stacked)
        {
            grid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            grid.ColumnDefinitions[1].Width = new GridLength(0);
            grid.ColumnDefinitions[2].Width = new GridLength(0);
            grid.RowDefinitions[1].Height = new GridLength(16);

            foreach (UIElement child in grid.Children)
            {
                if (child is not FrameworkElement fe) continue;
                if (!(bool)fe.GetValue(IsSecondaryColumnProperty) && Grid.GetColumn(fe) == 2)
                    fe.SetValue(IsSecondaryColumnProperty, true);

                if ((bool)fe.GetValue(IsSecondaryColumnProperty))
                {
                    Grid.SetColumn(fe, 0);
                    Grid.SetRow(fe, 2);
                }
            }
        }
        else
        {
            grid.ColumnDefinitions[0].Width = savedCols[0];
            grid.ColumnDefinitions[1].Width = savedCols[1];
            grid.ColumnDefinitions[2].Width = savedCols[2];
            grid.RowDefinitions[1].Height = new GridLength(0);

            foreach (UIElement child in grid.Children)
            {
                if (child is not FrameworkElement fe) continue;
                if ((bool)fe.GetValue(IsSecondaryColumnProperty))
                {
                    Grid.SetRow(fe, 0);
                    Grid.SetColumn(fe, 2);
                }
            }
        }
    }
}
