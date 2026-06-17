using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using Microsoft.Extensions.Logging;

namespace MagneticDrive.Services.Logging;

public sealed class ApplicationLogStore : INotifyPropertyChanged
{
    private string _latestMessage = "就绪";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string LatestMessage
    {
        get => _latestMessage;
        private set
        {
            if (_latestMessage == value)
                return;

            _latestMessage = value;
            OnPropertyChanged();
        }
    }

    public void Add(LogLevel level, string category, string message)
    {
        var text = $"{DateTime.Now:HH:mm:ss} {message}";
        var dispatcher = Application.Current?.Dispatcher;

        if (dispatcher is null || dispatcher.CheckAccess())
        {
            LatestMessage = text;
            return;
        }

        dispatcher.BeginInvoke(() => LatestMessage = text);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
