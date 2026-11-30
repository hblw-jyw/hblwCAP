using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using QuickRecord.Encoder;

namespace QuickRecord.App;

public partial class HistoryWindow : Window
{
    public HistoryWindow()
    {
        InitializeComponent();
        Refresh();
    }

    private void Refresh()
    {
        var files = RecordingService.ListRecordings();
        FilesList.ItemsSource = files;
        if (files.Count > 0) FilesList.SelectedIndex = 0;
    }

    private void OpenSelected()
    {
        if (FilesList.SelectedItem is not RecordingFile file) return;
        try
        {
            Process.Start(new ProcessStartInfo(file.Path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"无法打开文件：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void FilesList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelected();

    private void OpenFile_Click(object sender, RoutedEventArgs e) => OpenSelected();

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => RecordingService.OpenFolder();

    private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();
}
