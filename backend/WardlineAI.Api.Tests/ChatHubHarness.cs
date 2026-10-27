using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using WardlineAI.Api.Contracts.Chat;

namespace WardlineAI.Api.Tests;

// Drives the chat hub the way the app does: a session, a SignalR connection,
// and one streamed turn at a time.
public static class ChatHubHarness
{
    public sealed record Turn(string ReplyText, bool CrisisFlag, bool IsError, int ChunkCount);

    public static HubConnection Connect(WardlineApiFactory factory, string token) =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/chat", options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    public static async Task<HubConnection> ConnectedAsync(WardlineApiFactory factory, string token)
    {
        var connection = Connect(factory, token);
        await connection.StartAsync();

        return connection;
    }

    public static async Task<Turn> SendAsync(HubConnection connection, string text)
    {
        var channel = await connection.StreamAsChannelAsync<ChatStreamChunk>("SendMessage", text);

        var reply = new StringBuilder();
        var chunkCount = 0;
        var crisisFlag = false;
        var isError = false;

        await foreach (var chunk in channel.ReadAllAsync())
        {
            chunkCount++;
            reply.Append(chunk.TextDelta);

            if (chunk.IsFinal)
            {
                crisisFlag = chunk.CrisisFlag;
                isError = chunk.IsError;
            }
        }

        return new Turn(reply.ToString(), crisisFlag, isError, chunkCount);
    }

    public static async Task<List<MessageResponse>> HistoryAsync(HubConnection connection) =>
        await connection.InvokeAsync<List<MessageResponse>>("GetHistory");

    public static async Task<(string Token, Guid UserId)> SignedInAsync(WardlineApiFactory factory)
    {
        var client = factory.CreateClient();

        var created = await client.PostAsync("/session", null);
        created.EnsureSuccessStatusCode();

        var session = await created.Content.ReadFromJsonAsync<SessionResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.SessionToken);

        var profile = await client.GetFromJsonAsync<ProfileResponse>("/profile");

        return (session.SessionToken, Guid.Parse(profile!.UserId));
    }

    public static async Task SetModeAsync(WardlineApiFactory factory, string token, string mode)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PatchAsJsonAsync("/profile/mode", new { mode });

        response.EnsureSuccessStatusCode();
    }
}
