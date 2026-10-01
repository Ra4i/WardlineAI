namespace WardlineAI.Maui.Controls;

// A large tappable card: icon, title, one-line description.
public partial class ModeCard : ContentView
{
    public static readonly BindableProperty TitleProperty =
        BindableProperty.Create(nameof(Title), typeof(string), typeof(ModeCard), string.Empty);

    public static readonly BindableProperty DescriptionProperty =
        BindableProperty.Create(nameof(Description), typeof(string), typeof(ModeCard), string.Empty);

    public static readonly BindableProperty IconProperty =
        BindableProperty.Create(nameof(Icon), typeof(string), typeof(ModeCard), string.Empty);

    public ModeCard()
    {
        InitializeComponent();
    }

    public event EventHandler? Clicked;

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);

        // Runs during InitializeComponent, before the parts below exist.
        if (TapTarget is null)
        {
            return;
        }

        switch (propertyName)
        {
            case nameof(Title):
                TitleLabel.Text = Title;
                UpdateDescription();
                break;
            case nameof(Description):
                DescriptionLabel.Text = Description;
                UpdateDescription();
                break;
            case nameof(Icon):
                IconImage.Source = Icon;
                break;
            case nameof(AutomationId):
                TapTarget.AutomationId = AutomationId;
                break;
            case nameof(IsEnabled):
                TapTarget.IsEnabled = IsEnabled;
                break;
        }
    }

    private void UpdateDescription() =>
        SemanticProperties.SetDescription(TapTarget, $"{Title}. {Description}");

    private void OnTapped(object? sender, EventArgs e) => Clicked?.Invoke(this, EventArgs.Empty);
}
