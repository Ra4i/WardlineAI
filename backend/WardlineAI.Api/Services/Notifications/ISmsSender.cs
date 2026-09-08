namespace WardlineAI.Api.Services.Notifications;

// PROVIDER DECISION PENDING: SMS/email was chosen over push (a trusted
// contact is a phone/email record, not a WardlineAI account with a device
// token — see IEncryptionService's TASK-030 stub for the same "seam now,
// vendor later" shape). No SMS vendor (Twilio, Vonage, AWS SNS, ...) or
// account has been chosen yet, so LoggingSmsSender — the only registered
// implementation — logs and reports failure rather than actually sending.
// Going live means adding one implementation of this interface backed by a
// real vendor SDK/API key and swapping the registration in
// AddWardlineSosNotifications; SosNotificationService's retry, backoff and
// delivery-status tracking already work against it exactly as they will
// against a real one.
public interface ISmsSender
{
    // True on confirmed acceptance by the provider, false on any failure —
    // never throws for an ordinary send failure, since SosNotificationService
    // treats "returned false" and "threw" as the same kind of attempt either
    // way and a sender that throws only adds a second failure shape to
    // handle for no benefit.
    Task<bool> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}
