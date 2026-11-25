using System.Net;
using System.Text;
using WardlineAI.Maui.Services;

namespace WardlineAI.Maui.Tests;

// The app against the JSON GET /risk-predictions actually sends. The other
// dashboard tests build the model in code, which cannot notice the two sides
// disagreeing about its shape.
public class RiskPredictionContractTests
{
    // Captured from the API (WardlineAI.Api.Tests, a stored forecast).
    private const string Forecast = """
        {"status":"ok","prediction":"elevated_risk","confidence":0.81,"strategy":"Довърши поне една малка задача днес.","daysProvided":21,"minimumDays":14,"generatedAt":"2026-11-25T19:44:30.626757+00:00"}
        """;

    // What a person with too short a diary, or none, gets.
    private const string NotEnough = """
        {"status":"not_enough_data","prediction":null,"confidence":null,"strategy":null,"daysProvided":5,"minimumDays":14,"generatedAt":"2026-11-25T19:44:30.626757+00:00"}
        """;

    [Fact]
    public async Task A_forecast_from_the_api_is_shown_on_the_dashboard_card()
    {
        var card = await CardForAsync(Forecast);

        Assert.Equal(CardState.Loaded, card.State);
        Assert.Equal("Довърши поне една малка задача днес.", card.Value);
    }

    [Fact]
    public async Task Not_enough_data_from_the_api_leaves_the_card_empty()
    {
        var card = await CardForAsync(NotEnough);

        Assert.Equal(CardState.Empty, card.State);
        Assert.Equal(DashboardCard.NoDataYet, card.Value);
    }

    [Fact]
    public async Task Every_field_the_api_sends_is_read()
    {
        var forecast = await ReadAsync(Forecast);

        Assert.Equal(
            new RiskPredictions(
                RiskPredictionStatuses.Ok,
                "elevated_risk",
                0.81,
                "Довърши поне една малка задача днес.",
                21,
                14,
                new DateTimeOffset(2026, 11, 25, 19, 44, 30, TimeSpan.Zero).AddTicks(6267570)),
            forecast);
    }

    private static async Task<DashboardCard> CardForAsync(string json)
    {
        var presenter = new DashboardPresenter(AppMode.Problem);

        presenter.ShowRiskPrediction(await ReadAsync(json));

        return presenter.RiskPrediction!;
    }

    private static Task<RiskPredictions> ReadAsync(string json)
    {
        var api = new WardlineApiClient(
            new HttpClient(new Answering(json)) { BaseAddress = new Uri("http://api.test") });

        return new RiskPredictionService(api).GetAsync();
    }

    private sealed class Answering(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("/risk-predictions", request.RequestUri?.AbsolutePath);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }
}
