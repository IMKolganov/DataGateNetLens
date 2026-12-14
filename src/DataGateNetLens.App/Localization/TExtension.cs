using Avalonia.Markup.Xaml;

namespace DataGateNetLens.App.Localization;

/// <summary>
/// Text by key in markup. The value is taken once, a language change rebuilds the window.
/// </summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => Strings.T(key);
}
