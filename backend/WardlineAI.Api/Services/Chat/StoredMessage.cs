namespace WardlineAI.Api.Services.Chat;

// A stored message with its text already decrypted, which is what everything
// above ChatService works with. Message itself only ever carries the encrypted
// bytes, so nothing downstream can read plaintext out of a tracked entity and
// accidentally write it back.
//
// Content is never null here: ChatService drops a row it cannot turn into text.
public sealed record StoredMessage(string Role, string Content, DateTimeOffset CreatedAt);
