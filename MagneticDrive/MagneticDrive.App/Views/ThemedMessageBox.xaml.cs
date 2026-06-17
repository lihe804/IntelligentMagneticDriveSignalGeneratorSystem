using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MagneticDrive.Views;

public partial class ThemedMessageBox : Window
{
    private ThemedMessageBox(string title, string message, MessageBoxImage image)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ApplyIcon(image);
    }

    public static void Show(string message, string title = "提示", MessageBoxImage image = MessageBoxImage.Information)
    {
        Show(Application.Current?.MainWindow, message, title, image);
    }

    public static void Show(Window? owner, string message, string title = "提示", MessageBoxImage image = MessageBoxImage.Information)
    {
        var dialog = new ThemedMessageBox(title, message, image);
        if (owner is not null && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
    }

    private void ApplyIcon(MessageBoxImage image)
    {
        var (text, foreground, background) = image switch
        {
            MessageBoxImage.Warning => ("!", "#FFB800", "#332F25"),
            MessageBoxImage.Error => ("×", "#E53935", "#3A2024"),
            MessageBoxImage.Question => ("?", "#4FC3F7", "#1F3440"),
            _ => ("i", "#FF9500", "#332F25")
        };

        IconText.Text = text;
        IconText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(foreground));

        if (IconText.Parent is Border border)
        {
            border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(background));
            border.BorderBrush = IconText.Foreground;
        }
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
}
