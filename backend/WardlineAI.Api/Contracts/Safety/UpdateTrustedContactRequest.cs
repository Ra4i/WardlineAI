namespace WardlineAI.Api.Contracts.Safety;

// Absent means "leave alone", the same rule PATCH /preferences and PATCH
// /diary-entries/{id} follow. Email is the one field with a documented way to
// clear it: an explicit empty string removes it, since null already means
// "not part of this change" — see Note on UpdateDiaryEntryRequest for the same
// pattern.
public sealed record UpdateTrustedContactRequest(
    string? Name,
    string? PhoneNumber,
    string? Email,
    string? Relationship,
    int? Priority);
