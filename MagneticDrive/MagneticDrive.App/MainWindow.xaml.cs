using System.Windows;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Input;
using MagneticDrive.Models;
using MagneticDrive.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace MagneticDrive;

/// <summary>
/// 主窗口代码隐藏文件。
/// 处理自定义标题栏交互（拖动、最小化、关闭）和导航事件的 View 层逻辑。
/// 导航逻辑通过 RadioButton.Checked 事件桥接到 ViewModel 的 NavigateToCommand，
/// 因为 WPF RadioButton 不直接支持 Command 绑定 Checked 事件。
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Closing += OnWindowClosing;
    }

    /// <summary>
    /// 自定义标题栏拖动支持：单击标题栏区域时启动窗口拖动。
    /// 使用自定义标题栏（WindowStyle=None）时必须手动实现此行为。
    /// </summary>
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1)
            DragMove();
    }

    /// <summary>最小化窗口</summary>
    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    /// <summary>关闭窗口（同时结束应用程序）</summary>
    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        if (!CanCloseApplication())
            return;

        Application.Current.Shutdown();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (CanCloseApplication())
            return;

        e.Cancel = true;
    }

    private bool CanCloseApplication()
    {
        if (DataContext is not MainViewModel { Session.IsOutputting: true })
            return true;

        Views.ThemedMessageBox.Show(
            this,
            "系统运行中，请先停止输出后再关闭。",
            "无法关闭",
            MessageBoxImage.Warning);
        return false;
    }

    /// <summary>显示关于/帮助信息</summary>
    private void OnHelpClick(object sender, RoutedEventArgs e)
    {
        const string message =
            "磁驱系统\n\n" +
            "版权归属：湖南立真寰宇科技有限公司\n" +
            "联系电话：19376978930\n" +
            "公司地址：湖南省长沙市岳麓区学士路\n" +
            "          湖南中医药大学科技园\n" +
            "公司邮箱：lizpace001@163.com\n" +
            "公司网址：www.hn-lizpace.com\n" +
            "版 本 号：V1.0.26.02.22\n\n" +
            "若您有任何问题，可随时联系本公司。";

        Views.ThemedMessageBox.Show(this, message, "关于/帮助", MessageBoxImage.Information);
    }

    /// <summary>
    /// 导航菜单 RadioButton 选中事件处理。
    /// 从 RadioButton.Tag 中读取运动模式字符串，解析为枚举后调用 ViewModel 的导航命令。
    /// 使用 Tag 属性传递模式信息，避免为每个按钮写单独的事件处理器。
    /// </summary>
    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string modeStr)
        {
            var mode = Enum.Parse<MotionMode>(modeStr);
            var vm = DataContext as MainViewModel;
            vm?.NavigateToCommand.Execute(mode);
        }
    }

    /// <summary>
    /// 打开参数设置窗口。从 DI 容器获取 SettingsViewModel 实例，
    /// 以模态对话框方式显示设置窗口，确保用户完成设置后才能继续操作主界面。
    /// </summary>
    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var settingsVm = App.Services.GetRequiredService<SettingsViewModel>();
        var settingsWindow = new Views.SettingsWindow { DataContext = settingsVm, Owner = this };
        settingsWindow.ShowDialog();
    }
}
