using System.Windows;
using System.Windows.Input;

namespace MagneticDrive.Views;

public partial class SettingsWindow : Window
{
    public SettingsWindow() => InitializeComponent();

    private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1) DragMove();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
}
