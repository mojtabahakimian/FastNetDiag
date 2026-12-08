using System.Windows;

namespace FastNetDiag.Infrastructure;

public static class Localize
{
    public static readonly DependencyProperty IsEnglishProperty = DependencyProperty.RegisterAttached(
        "IsEnglish",
        typeof(bool),
        typeof(Localize),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty IsRtlProperty = DependencyProperty.RegisterAttached(
        "IsRtl",
        typeof(bool),
        typeof(Localize),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    public static bool GetIsEnglish(DependencyObject element) => (bool)element.GetValue(IsEnglishProperty);
    public static void SetIsEnglish(DependencyObject element, bool value) => element.SetValue(IsEnglishProperty, value);

    public static bool GetIsRtl(DependencyObject element) => (bool)element.GetValue(IsRtlProperty);
    public static void SetIsRtl(DependencyObject element, bool value) => element.SetValue(IsRtlProperty, value);
}
