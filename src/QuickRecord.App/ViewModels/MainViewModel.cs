using System.Linq;
using System.Windows;
using System.Windows.Input;
using QuickRecord.App.Localization;
using QuickRecord.Capture;

namespace QuickRecord.App.ViewModels;

/// <summary>
/// 主窗口视图模型：负责录制范围、音频开关、画质与主操作交互。
/// 当前阶段只实现 UI 交互与状态流转，不接入真实采集与编码（由 M1/M2 实现）。
/// </summary>
public sealed class MainViewModel : ViewModelBase
{
    private readonly LocalizationService _loc;
    private RecordState _state = RecordState.Idle;
    private string _scope = "Full";
    private bool _systemSound = true;
    private bool _microphone = true;
    private bool _mouseEffect = true;
    private string _resolution = "1080P";
    private string _fps = "30 FPS";
    private int _countdown = 3;
    private string _status = "";

    public MainViewModel(LocalizationService localization)
    {
        _loc = localization;
        _status = _loc["Idle"];
        StartCommand = new RelayCommand(OnStart, () => State == RecordState.Idle);
        ToggleLanguageCommand = new RelayCommand(() => _loc.ToggleLanguage());
        OpenSettingsCommand = new RelayCommand(() => OpenSettings?.Invoke());
        OpenHistoryCommand = new RelayCommand(() => MessageBox.Show(_loc["NoRecords"]));
    }

    public LocalizationService Loc => _loc;

    public RecordState State
    {
        get => _state;
        private set { SetProperty(ref _state, value); OnPropertyChanged(nameof(CanStart)); }
    }

    public bool CanStart => State == RecordState.Idle;

    public string Scope
    {
        get => _scope;
        set => SetProperty(ref _scope, value);
    }

    public bool SystemSound
    {
        get => _systemSound;
        set => SetProperty(ref _systemSound, value);
    }

    public bool Microphone
    {
        get => _microphone;
        set => SetProperty(ref _microphone, value);
    }

    public bool MouseEffect
    {
        get => _mouseEffect;
        set => SetProperty(ref _mouseEffect, value);
    }

    public string[] Resolutions { get; } = { "720P", "1080P", "1440P" };
    public string[] FpsList { get; } = { "30 FPS", "60 FPS" };

    public string Resolution
    {
        get => _resolution;
        set => SetProperty(ref _resolution, value);
    }

    public string Fps
    {
        get => _fps;
        set => SetProperty(ref _fps, value);
    }

    public int Countdown
    {
        get => _countdown;
        private set => SetProperty(ref _countdown, value);
    }

    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    private string _captureInfo = "WGC 未检测";
    public string CaptureInfo
    {
        get => _captureInfo;
        private set => SetProperty(ref _captureInfo, value);
    }

    /// <summary>采集诊断：枚举显示器并报告 WGC 支持情况（用户可在真实设备上验证）</summary>
    public void RunCaptureDiagnostics()
    {
        try
        {
            var supported = WgcScreenCapture.IsSupported();
            var monitors = DisplayEnumerator.EnumerateMonitors();
            CaptureInfo = supported
                ? $"WGC 可用 · 显示器 {monitors.Count} 台 · {string.Join(", ", monitors.Select(m => $"{m.Width}x{m.Height}{(m.IsPrimary ? "(主)" : "")}"))}"
                : "WGC 不可用（需 Win10 1809+）";
        }
        catch (Exception ex)
        {
            CaptureInfo = $"采集诊断失败: {ex.Message}";
        }
    }

    public ICommand StartCommand { get; }
    public ICommand ToggleLanguageCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand OpenHistoryCommand { get; }

    /// <summary>由窗口层注入，用于打开设置窗口，避免 ViewModel 依赖具体窗口类型。</summary>
    public Action? OpenSettings { get; set; }
    /// <summary>录制开始后由窗口层显示悬浮栏。</summary>
    public Action? OnRecordingStarted { get; set; }

    private async void OnStart()
    {
        State = RecordState.Countdown;
        for (var i = 3; i >= 1; i--)
        {
            Countdown = i;
            Status = $"{_loc["Countdown"]} {i}";
            await Task.Delay(1000);
        }
        State = RecordState.Recording;
        Countdown = 0;
        Status = _loc["Recording"];
        OnRecordingStarted?.Invoke();
    }

    public void Pause()
    {
        if (State == RecordState.Recording) { State = RecordState.Paused; Status = _loc["Paused"]; }
        else if (State == RecordState.Paused) { State = RecordState.Recording; Status = _loc["Recording"]; }
    }

    public void Stop()
    {
        State = RecordState.Idle;
        Status = _loc["Idle"];
        Countdown = 3;
    }
}

public enum RecordState { Idle, Countdown, Recording, Paused }

public sealed class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
