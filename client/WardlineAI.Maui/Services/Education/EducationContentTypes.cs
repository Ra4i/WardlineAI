namespace WardlineAI.Maui.Services.Education;

// Mirrors WardlineAI.Api.Entities.Education.EducationalContentTypes' wire
// spelling. A closed set: the browsing screen labels a card by these, and
// the detail screen picks a viewer by switching on them.
public static class EducationContentTypes
{
    public const string Video = "video";
    public const string Story = "story";
    public const string Simulation = "simulation";
    public const string Quiz = "quiz";
    public const string Testimonial = "testimonial";
}
