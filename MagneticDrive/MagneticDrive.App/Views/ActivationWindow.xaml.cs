using System.Windows;
using System.Windows.Input;
using MagneticDrive.Models;
using MagneticDrive.Services;

namespace MagneticDrive.Views;

/// <summary>
/// 软件激活窗口。显示机器码，用户输入激活码进行验证。
/// </summary>
public partial class ActivationWindow : Window
{
    private readonly LicenseService _licenseService;

    public ActivationWindow(LicenseService licenseService, string? initialStatus = null)
    {
        InitializeComponent();
        _licenseService = licenseService;

        MachineCodeBox.Text = licenseService.GenerateMachineCode();
        StatusText.Text = initialStatus ?? "";
    }

    private void OnActivateClick(object sender, RoutedEventArgs e)
    {
        var key = ActivationKeyBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            StatusText.Text = "请输入激活码。";
            return;
        }

        if (_licenseService.ValidateKey(MachineCodeBox.Text, key))
        {
            _licenseService.Save(new LicenseInfo
            {
                IsActivated = true,
                MachineCode = MachineCodeBox.Text,
                ActivationKey = key,
                ActivatedAt = DateTime.Now
            });
            DialogResult = true;
            Close();
        }
        else
        {
            StatusText.Text = "激活码无效，请检查后重试。";
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
}
