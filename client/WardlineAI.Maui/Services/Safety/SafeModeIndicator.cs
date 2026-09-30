using System.ComponentModel;

namespace WardlineAI.Maui.Services.Safety;

public sealed class SafeModeIndicator : INotifyPropertyChanged
{
    public static SafeModeIndicator Instance { get; } = new();

    private bool _isActive;

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (_isActive == value)
            {
                return;
            }

            _isActive = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsActive)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
