namespace WardlineAI.Api.Services.Encryption;

// Raised by IEncryptionService.Decrypt for every way a decrypt can fail:
// ciphertext too short to contain a header, a stored key version this
// service is not configured to read, or a tampered/corrupt payload that
// fails AES-GCM's own authentication. One catchable type rather than letting
// System.Security.Cryptography's own exceptions (AuthenticationTagMismatchException,
// CryptographicException) leak past this service — a caller that wants to
// react to "this row could not be decrypted" has exactly one type to catch,
// regardless of which of those reasons caused it.
//
// Deliberately not an ApiException: ApiException.Message is documented as
// safe to return to a caller, and a decryption failure is a server-side data
// or configuration fault, never something to explain over the wire. Left
// uncaught, it reaches GlobalExceptionHandler's catch-all and becomes a
// generic 500 — which is the correct, unremarkable outcome here.
//
// The message never includes the ciphertext or any recovered plaintext —
// see AesGcmEncryptionService for why nothing about a decrypt failure is
// safe to log verbatim.
public sealed class DecryptionException(string message, Exception? innerException = null)
    : Exception(message, innerException);
