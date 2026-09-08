namespace WardlineAI.Api.Entities.Safety;

// Which trusted contact may see a user's Safe Mode location. A join row rather
// than a column on TrustedContact, because a contact designated for Safe Mode
// today may be un-designated tomorrow without the contact itself being
// deleted, and because more than one contact may watch the same session.
//
// Its foreign key to TrustedContact cascades on delete — see
// WardlineDbContext — which is what TASK-022's "deleting a contact must not
// orphan Safe Mode references" rule means in practice: removing a contact
// removes its designation with it, rather than leaving a row that names a
// contact which no longer exists.
public class SafeModeContact
{
    public Guid Id { get; set; }
    public Guid SafeModeStatusId { get; set; }
    public Guid TrustedContactId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public SafeModeStatus SafeModeStatus { get; set; } = null!;
    public TrustedContact TrustedContact { get; set; } = null!;
}
