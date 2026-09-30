namespace WardlineAI.Maui.Services.Education;

public sealed class EducationSelection
{
    public EducationItem? Current { get; private set; }

    public void Select(EducationItem item) => Current = item;
}
