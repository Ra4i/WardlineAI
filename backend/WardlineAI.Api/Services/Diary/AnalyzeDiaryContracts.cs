using System.Text.Json.Serialization;

namespace WardlineAI.Api.Services.Diary;

// The wire contract with the Python AI service's POST /analyze-diary.
//
// The division of labour is the same as it is everywhere else: over there
// decides what a fortnight of diary means, this backend decides which rows go
// over and where the answer is stored. Nothing in this file contains a sentence
// anyone reads.

public sealed record AnalyzeDiaryRequest(
    // The trailing window, as stored. Order does not matter — the AI service
    // sorts by date itself — so these go over in the order the query returned
    // them rather than being reordered here for a service that will not use it.
    [property: JsonPropertyName("entries")] IReadOnlyList<AnalyzeDiaryEntry> Entries);

// One entry, in the shape the diary already puts on the wire.
//
// The note is deliberately absent. It is the diary's free-text half, it is the
// most private thing this app stores, and nothing analyses it — the patterns are
// built on the tags beside it. Not sending it is what makes that guarantee true
// rather than merely intended.
public sealed record AnalyzeDiaryEntry(
    [property: JsonPropertyName("entryDate")] DateOnly EntryDate,
    [property: JsonPropertyName("mood")] int Mood,
    [property: JsonPropertyName("craving")] int Craving,
    [property: JsonPropertyName("usedToday")] bool UsedToday,
    [property: JsonPropertyName("triggers")] IReadOnlyList<string> Triggers,
    [property: JsonPropertyName("whatHelped")] IReadOnlyList<string> WhatHelped);

// What the AI service made of them.
public sealed record DiaryAnalysis(
    // "ok" or "not_enough_data" — see DiaryInsightStatuses. The distinction is
    // the AI service's to make, because the threshold is its number.
    [property: JsonPropertyName("status")] string Status,

    [property: JsonPropertyName("entryCount")] int EntryCount,

    // How many entries it needs before it will say anything. Stored and passed
    // through to the client so the screen can say how much is left without this
    // backend keeping a second copy of a threshold it does not own.
    [property: JsonPropertyName("minimumEntries")] int MinimumEntries,

    [property: JsonPropertyName("insights")] IReadOnlyList<AnalyzedInsight> Insights);

public sealed record AnalyzedInsight(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("statement")] string Statement,
    [property: JsonPropertyName("strategy")] string Strategy,

    // How far past its threshold the pattern landed. Not stored: the insights
    // arrive already ordered, and a number whose units differ per detector is
    // not something this backend should start ranking on. It is logged, so a
    // statement that surprised someone can be explained afterwards.
    [property: JsonPropertyName("strength")] double Strength);
