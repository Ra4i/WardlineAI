using System.ComponentModel;

namespace WardlineAI.Maui.Services.Safety;

// The one piece of Safe Mode state every screen needs to know about: whether
// it is on right now. A single shared instance rather than one per page,
// because the status indicator lives in App.xaml's shared ControlTemplate —
// the same place the SOS button does, and for the same reason: "visible
// whenever Safe Mode is on" must hold for every screen, including ones added
// after this task, and a per-page flag could not reach a page that never
// opted in.
//
// Free of Microsoft.Maui types: only System.ComponentModel, so the flag this
// class holds is testable off a device even though the banner that reads it
// is not.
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
