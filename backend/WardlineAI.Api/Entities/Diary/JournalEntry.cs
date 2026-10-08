namespace WardlineAI.Api.Entities.Diary;

using UserEntity = WardlineAI.Api.Entities.User;

public class JournalEntry
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public DateOnly EntryDate { get; set; }

    public int Mood { get; set; }

    public int Craving { get; set; }

    public bool UsedToday { get; set; }

    // Free text and tags are what a person writes about their recovery, so they
    // are stored encrypted (IEncryptionService). Triggers and WhatHelped hold a
    // DiaryTags document as JSON; null reads as "none". Nothing queries inside them.
    public byte[]? EncryptedTriggers { get; set; }
    public byte[]? EncryptedWhatHelped { get; set; }

    public byte[]? EncryptedNote { get; set; }

    public string? ClientEntryId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    public bool IsEditableOn(DateOnly today) => EntryDate == today;
}
