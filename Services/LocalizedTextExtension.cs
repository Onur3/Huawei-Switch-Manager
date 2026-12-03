using System.Windows.Markup;

namespace HuaweiSwitchManager.Services;

[MarkupExtensionReturnType(typeof(string))]
public sealed class LocalizedTextExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => LocalizationService.T(key);
}
