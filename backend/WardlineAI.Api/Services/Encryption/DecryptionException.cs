namespace WardlineAI.Api.Services.Encryption;

public sealed class DecryptionException(string message, Exception? innerException = null)
    : Exception(message, innerException);
