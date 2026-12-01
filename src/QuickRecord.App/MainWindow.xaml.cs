using System.Windows;
using System.Windows.Controls.Primitives;
using QuickRecord.App.Localization;
using QuickRecord.App.ViewModels;

namespace QuickRecord.App;

/// <summary>
/// 主窗口：横向长条主界面。
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly LocalizationService _loc;

    public MainWindow()
    {
        InitializeComponent();

        // 窗口图标：从程序目录加载（exe 图标由 ApplicationIcon 设置）
        try
        {
            var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "app-icon.ico");
            if (System.IO.File.Exists(iconPath))
                Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri(iconPath));
        }
        catch { /* 图标加载失败不影响运行 */ }

        _loc = new LocalizationService();
        _vm = new MainViewModel(_loc);
        _vm.OpenSettings = () => new SettingsWindow(_loc, _vm.Capabilities) { Owner = this }.ShowDialog();
        _vm.OpenHistory = () => new HistoryWindow { Owner = this }.ShowDialog();
        _vm.OnRecordingStarted = () => new FloatingControl(_loc, _vm).Show();
        DataContext = _vm;
        Loaded += (_, _) => _vm.RunCaptureDiagnostics();
    }

    private void Scope_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton tb && tb.Tag is string tag)
            _vm.Scope = tag;
    }
}
