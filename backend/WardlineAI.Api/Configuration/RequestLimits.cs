namespace WardlineAI.Api.Configuration;

// The ceiling on any request body this API accepts — TASK-032. Every real
// payload here is small text: a diary entry, a chat message, a trusted
// contact's name and number. This is generous by two to three orders of
// magnitude over anything genuine, and small enough that a single request
// cannot be used to exhaust memory or disk.
//
// Not configurable per environment: unlike the nightly-job Options classes,
// there is no legitimate reason a deployment would need a different ceiling
// here, so this stays a constant rather than another appsettings knob.
public static class RequestLimits
{
    public const long MaxBodyBytes = 1 * 1024 * 1024;
}
