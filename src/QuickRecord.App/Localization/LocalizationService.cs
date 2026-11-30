using System.ComponentModel;
using System.Globalization;
using System.Resources;

namespace QuickRecord.App.Localization;

/// <summary>
/// 界面语言服务。默认简体中文，可切换到 English。
/// 通过 ResourceManager 读取 RESX 资源，不硬编码界面文案。
/// </summary>
public sealed class LocalizationService : INotifyPropertyChanged
{
    private static readonly ResourceManager Resources =
        new("QuickRecord.App.Resources.Strings", typeof(LocalizationService).Assembly);

    private CultureInfo _culture = new("zh-CN");

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentLanguage => _culture.Name.StartsWith("zh") ? "简体中文" : "English";

    public string this[string key] => Get(key);

    public string Get(string key) => Resources.GetString(key, _culture) ?? key;

    public void SetLanguage(string cultureName)
    {
        var next = new CultureInfo(cultureName);
        if (_culture.Name == next.Name) return;
        _culture = next;
        CultureInfo.CurrentUICulture = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
    }

    public void ToggleLanguage() =>
        SetLanguage(_culture.Name.StartsWith("zh") ? "en-US" : "zh-CN");
}
