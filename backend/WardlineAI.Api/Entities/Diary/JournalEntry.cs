namespace WardlineAI.Api.Entities.Diary;

using DiaryTagsEntity = WardlineAI.Api.Entities.DiaryTags;
using UserEntity = WardlineAI.Api.Entities.User;

public class JournalEntry
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    public DateOnly EntryDate { get; set; }

    public int Mood { get; set; }

    public int Craving { get; set; }

    public bool UsedToday { get; set; }

    public DiaryTagsEntity Triggers { get; set; } = DiaryTagsEntity.Empty;
    public DiaryTagsEntity WhatHelped { get; set; } = DiaryTagsEntity.Empty;

    public string? Note { get; set; }

    public string? ClientEntryId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public UserEntity User { get; set; } = null!;

    public bool IsEditableOn(DateOnly today) => EntryDate == today;
}
