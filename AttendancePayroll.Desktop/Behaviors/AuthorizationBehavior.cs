using System.Windows;
using AttendancePayroll.Application.Interfaces;

namespace AttendancePayroll.Desktop.Behaviors;

/// <summary>
/// Reusable WPF attached behavior that automatically hides or disables controls based on the
/// logged-in user's permissions from ISessionContext.
/// </summary>
public static class AuthorizationBehavior
{
    public static ISessionContext? SessionContext { get; set; }

    public static readonly DependencyProperty RequiredPermissionProperty =
        DependencyProperty.RegisterAttached(
            "RequiredPermission",
            typeof(string),
            typeof(AuthorizationBehavior),
            new PropertyMetadata(null, OnPermissionPropertyChanged));

    public static readonly DependencyProperty HideWhenUnauthorizedProperty =
        DependencyProperty.RegisterAttached(
            "HideWhenUnauthorized",
            typeof(bool),
            typeof(AuthorizationBehavior),
            new PropertyMetadata(true, OnPermissionPropertyChanged));

    public static string? GetRequiredPermission(DependencyObject obj) =>
        (string?)obj.GetValue(RequiredPermissionProperty);

    public static void SetRequiredPermission(DependencyObject obj, string? value) =>
        obj.SetValue(RequiredPermissionProperty, value);

    public static bool GetHideWhenUnauthorized(DependencyObject obj) =>
        (bool)obj.GetValue(HideWhenUnauthorizedProperty);

    public static void SetHideWhenUnauthorized(DependencyObject obj, bool value) =>
        obj.SetValue(HideWhenUnauthorizedProperty, value);

    private static void OnPermissionPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;

        UpdateElementState(element);

        element.Loaded -= OnElementLoaded;
        element.Loaded += OnElementLoaded;
    }

    private static void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            UpdateElementState(element);
        }
    }

    public static void UpdateElementState(FrameworkElement element)
    {
        var code = GetRequiredPermission(element);
        if (string.IsNullOrWhiteSpace(code)) return;

        var user = SessionContext?.CurrentUser;
        var allowed = user is not null && (user.IsDeveloperAdmin || user.Permissions.Contains(code));

        if (GetHideWhenUnauthorized(element))
        {
            element.Visibility = allowed ? Visibility.Visible : Visibility.Collapsed;
        }
        else
        {
            element.IsEnabled = allowed;
        }
    }
}
