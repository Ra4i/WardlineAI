namespace WardlineAI.Maui.Controls;

// A row (or a few rows) of equal choices where exactly one can be picked.
// The chosen one is filled and bold, the others outlined, so the state does
// not depend on colour alone. Presentation only: the caller owns the value.
internal sealed class SegmentedControl : Grid
{
    private const double CellHeight = 52;

    private readonly List<Button> _cells = [];
    private readonly Func<int, string> _description;
    private readonly string _selectedSuffix;

    public SegmentedControl(
        IReadOnlyList<string> texts,
        Func<int, string> description,
        string selectedSuffix,
        int columns,
        Action<int> picked)
    {
        _description = description;
        _selectedSuffix = selectedSuffix;

        ColumnSpacing = 6;
        RowSpacing = 6;

        for (var column = 0; column < columns; column++)
        {
            ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        }

        for (var index = 0; index < texts.Count; index++)
        {
            var chosen = index;
            var cell = new Button
            {
                Text = texts[index],
                Padding = 0,
                MinimumWidthRequest = 0,
                HeightRequest = CellHeight,
                CornerRadius = 12,
            };

            cell.Clicked += (_, _) => picked(chosen);

            _cells.Add(cell);

            this.Add(cell, index % columns, index / columns);
        }

        Select(null);
    }

    public void Select(int? index)
    {
        for (var cell = 0; cell < _cells.Count; cell++)
        {
            var selected = cell == index;
            var button = _cells[cell];

            button.Style = AppResources.StyleOf(selected ? "PrimaryButton" : "SecondaryButton");
            button.FontAttributes = selected ? FontAttributes.Bold : FontAttributes.None;

            SemanticProperties.SetDescription(
                button,
                selected ? $"{_description(cell)}, {_selectedSuffix}" : _description(cell));
        }
    }
}
