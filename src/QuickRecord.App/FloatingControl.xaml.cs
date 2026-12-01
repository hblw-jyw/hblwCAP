using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using QuickRecord.App.Localization;
using QuickRecord.App.ViewModels;

namespace QuickRecord.App;

/// <summary>
/// 录制中悬浮控制栏：可拖动、显示计时、暂停/截图/结束。
/// 注意：真正录制时需设置 WDA_EXCLUDEFROMCAPTURE 防止进入画面（M4 验证）。
/// </summary>
public partial class FloatingControl : Window, INotifyPropertyChanged
{
    private readonly LocalizationService _loc;
    private readonly MainViewModel _vm;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _elapsedWatch = new();

    public FloatingControl(LocalizationService loc, MainViewModel vm)
    {
        InitializeComponent();
        _loc = loc;
        _vm = vm;
        DataContext = this;

        _elapsedWatch.Start();
        // 250ms 刷新，计时更顺滑；暂停时不累计（由 _vm.State 控制）
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) =>
        {
            OnPropertyChanged(nameof(Elapsed));
            OnPropertyChanged(nameof(FrameInfo));
        };
        _timer.Start();
    }

    // 用 Stopwatch 实际经过时间，不再依赖 tick 累加，避免丢 tick 导致计时不准
    public string Elapsed => $"{_elapsedWatch.Elapsed:hh\\:mm\\:ss}";
    public string PauseLabel => _vm.State == RecordState.Paused ? _loc["Resume"] : _loc["Pause"];
    public string FrameInfo => $"{_vm.CurrentFps:F0} FPS · {_vm.CapturedFrames} 帧";

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        _vm.Pause();
        if (_vm.State == RecordState.Paused) _elapsedWatch.Stop();
        else _elapsedWatch.Start();
        OnPropertyChanged(nameof(PauseLabel));
    }

    private void Screenshot_Click(object sender, RoutedEventArgs e) =>
        MessageBox.Show(_loc["Screenshot"] + " (M4)");

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _vm.Stop();
        _timer.Stop();
        Close();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged(string name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
