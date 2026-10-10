namespace WardlineAI.Api.Services.Notifications;

public enum EmailSendResult
{
    Delivered,

    // Worth another try: a timeout, a connection failure, a 408 or a 5xx.
    Retryable,

    // Another try cannot help (the provider refused the request itself) and
    // would only spend the provider's quota.
    Permanent,
}
