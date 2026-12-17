using System.Windows;
using System.Windows.Controls;

namespace AttendancePayroll.Desktop.Behaviors;

/// <summary>
/// Attached property providing clean Fluent watermark placeholders for both TextBox and PasswordBox.
/// </summary>
public static class PlaceholderHelper
{
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.RegisterAttached(
            "Placeholder",
            typeof(string),
            typeof(PlaceholderHelper),
            new PropertyMetadata(string.Empty, OnPlaceholderChanged));

    public static readonly DependencyProperty IsEmptyProperty =
        DependencyProperty.RegisterAttached(
            "IsEmpty",
            typeof(bool),
            typeof(PlaceholderHelper),
            new PropertyMetadata(true));

    public static string GetPlaceholder(DependencyObject obj) => (string)obj.GetValue(PlaceholderProperty);
    public static void SetPlaceholder(DependencyObject obj, string value) => obj.SetValue(PlaceholderProperty, value);

    public static bool GetIsEmpty(DependencyObject obj) => (bool)obj.GetValue(IsEmptyProperty);
    private static void SetIsEmpty(DependencyObject obj, bool value) => obj.SetValue(IsEmptyProperty, value);

    private static void OnPlaceholderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TextBox tb)
        {
            tb.TextChanged -= OnTextBoxChanged;
            tb.Loaded -= OnTextBoxLoaded;
            tb.TextChanged += OnTextBoxChanged;
            tb.Loaded += OnTextBoxLoaded;
            SetIsEmpty(tb, string.IsNullOrEmpty(tb.Text));
        }
        else if (d is PasswordBox pb)
        {
            pb.PasswordChanged -= OnPasswordBoxChanged;
            pb.Loaded -= OnPasswordBoxLoaded;
            pb.PasswordChanged += OnPasswordBoxChanged;
            pb.Loaded += OnPasswordBoxLoaded;
            SetIsEmpty(pb, string.IsNullOrEmpty(pb.Password));
        }
    }

    private static void OnTextBoxLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) SetIsEmpty(tb, string.IsNullOrEmpty(tb.Text));
    }

    private static void OnTextBoxChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox tb) SetIsEmpty(tb, string.IsNullOrEmpty(tb.Text));
    }

    private static void OnPasswordBoxLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb) SetIsEmpty(pb, string.IsNullOrEmpty(pb.Password));
    }

    private static void OnPasswordBoxChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb) SetIsEmpty(pb, string.IsNullOrEmpty(pb.Password));
    }
}
