using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace LicenseKeyGenerator;

public partial class MainWindow : Window
{
    private const int ClipboardCopyTimeoutMs = 1500;

    public MainWindow()
    {
        InitializeComponent();
        MachineCodeBox.Focus();
    }

    private void OnGenerateClick(object sender, RoutedEventArgs e)
    {
        GenerateActivationCode();
    }

    private async void OnCopyClick(object sender, RoutedEventArgs e)
    {
        var activationCode = ActivationCodeBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(activationCode))
        {
            StatusText.Text = "请先生成激活码。";
            return;
        }

        var copyButton = sender as System.Windows.Controls.Button;
        if (copyButton is not null)
            copyButton.IsEnabled = false;

        StatusText.Text = "正在复制激活码...";

        try
        {
            var copied = await TryCopyToClipboardAsync(activationCode);
            StatusText.Text = copied
                ? "激活码已复制。"
                : "剪贴板暂时不可用，请稍后重试或手动复制。";
        }
        finally
        {
            if (copyButton is not null)
                copyButton.IsEnabled = true;
        }
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        MachineCodeBox.Clear();
        ActivationCodeBox.Clear();
        StatusText.Text = "";
        MachineCodeBox.Focus();
    }

    private void OnMachineCodeChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        ActivationCodeBox.Clear();
        StatusText.Text = "";
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void GenerateActivationCode()
    {
        string machineCode = ActivationCodeGenerator.NormalizeMachineCode(MachineCodeBox.Text);
        MachineCodeBox.Text = machineCode;
        MachineCodeBox.CaretIndex = MachineCodeBox.Text.Length;

        if (!ActivationCodeGenerator.IsValidMachineCode(machineCode))
        {
            ActivationCodeBox.Clear();
            StatusText.Text = "机器码格式无效，应为 16 位十六进制字符。";
            return;
        }

        ActivationCodeBox.Text = ActivationCodeGenerator.Generate(machineCode);
        StatusText.Text = "正式版激活码已生成。";
    }

    private static async Task<bool> TryCopyToClipboardAsync(string text)
    {
        var copyTask = CopyOnStaThreadAsync(text);
        var timeoutTask = Task.Delay(ClipboardCopyTimeoutMs);
        var completed = await Task.WhenAny(copyTask, timeoutTask);

        return completed == copyTask && await copyTask;
    }

    private static Task<bool> CopyOnStaThreadAsync(string text)
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                Clipboard.SetDataObject(text, copy: true);
                result.TrySetResult(true);
            }
            catch
            {
                result.TrySetResult(false);
            }
        })
        {
            IsBackground = true,
            Name = "ClipboardCopyThread"
        };

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return result.Task;
    }
}
