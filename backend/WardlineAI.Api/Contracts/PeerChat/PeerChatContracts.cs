namespace WardlineAI.Api.Contracts.PeerChat;

// What a parent sees of a message. No user id, and nothing a user id could be
// recovered from: Mine only says whether the caller wrote it.
public sealed record PeerMessageResponse(
    long Id,
    string Pseudonym,
    string Text,
    DateTimeOffset CreatedAt,
    bool Mine);

public sealed class PostPeerMessageRequest
{
    public string? Text { get; set; }
}

// What an administrator sees of a reported message: the text and how many
// people reported it, and still not who wrote or reported it.
public sealed record AdminPeerMessageResponse(
    long Id,
    string Pseudonym,
    string Text,
    DateTimeOffset CreatedAt,
    int ReportCount,
    bool Hidden);
