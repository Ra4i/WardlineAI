using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Maui.Tests;

// A stand-in for the API's /session and /profile endpoints, plus one protected
// route, so the client can be exercised end to end without a server. Mode is
// held per user, which is what makes a simulated restart meaningful.
public sealed class FakeSessionApi : HttpMessageHandler
{
    // Matches what the client actually sends: PostAsJsonAsync serializes with
    // web defaults (camelCase) whether or not the DTO carries a
    // [JsonPropertyName] attribute, so this fake must read it back the same
    // way rather than with JsonSerializer's plain, case-sensitive default.
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly HashSet<string> _validTokens = [];
    private readonly Dictionary<string, string?> _modes = [];
    private readonly Dictionary<string, UserPreferences> _preferences = [];

    // Diary entries in the order they were created, with the user they belong
    // to, so the fake can answer both create and list.
    private readonly List<(string UserId, string ClientEntryId, DiaryEntry Entry)> _diary = [];

    // How many creates actually reached the fake, including refused ones — a
    // test asserting that a retry stored nothing new needs to know the request
    // was made rather than skipped.
    public int DiaryCreateAttempts { get; private set; }

    // Simulates no signal. Every diary create throws until it is cleared, which
    // is the state the draft queue exists for.
    public bool DiaryOffline { get; set; }

    // What GET /diary-insights answers with. Defaults to a fresh account's
    // honest answer: not enough diary yet, and nothing claimed.
    public DiaryInsights Insights { get; set; } =
        new(DiaryInsightStatuses.NotEnoughData, [], 0, 0, null);

    // Simulates the insights call failing — a 500, a proxy in the way. The diary
    // screen must keep working around it, since someone whose insights will not
    // load can still write today's entry.
    public bool FailNextInsights { get; set; }

    public int InsightsRequests { get; private set; }

    // Simulates the server refusing the entry: the failure a retry cannot fix.
    public bool RefuseNextDiaryEntry { get; set; }

    // Simulates the server answering every diary create with a non-2xx — a 401
    // for a token it will not take, a 500 because something broke there.
    //
    // Persistent rather than one-shot, unlike RefuseNextDiaryEntry, because of
    // SessionAuthenticationHandler: a single 401 is answered by throwing the
    // token away and retrying once with a fresh session, so a one-shot 401
    // self-heals and never reaches the caller. Only a server that keeps refusing
    // gets that far, which is the state worth testing.
    //
    // The distinction that matters: the server WAS reached. None of these may be
    // reported to the user as "saved on your phone until there is a connection",
    // which is the bug this exists to pin down.
    public HttpStatusCode? DiaryEntryStatus { get; set; }
    private int _issued;

    public int SessionsCreated { get; private set; }

    public int Refreshes { get; private set; }

    public int ModeUpdates { get; private set; }

    // The raw bodies of every PATCH /preferences, so a test can assert that
    // only the changed key was sent.
    public List<string> ObservedPreferenceUpdates { get; } = [];

    public List<string?> ObservedAuthorizationHeaders { get; } = [];

    // Simulates the API refusing the next preferences update — a 400 for a bad
    // value, a 500, a proxy in the way.
    public bool FailNextPreferencesUpdate { get; set; }

    // Simulates the API refusing the next mode update — a 500, a rejected
    // value, a proxy in the way. The client must not navigate on a failure.
    public bool FailNextModeUpdate { get; set; }

    // The bodies of every POST /risk-assessment/submit, so a test can assert
    // what the questionnaire actually put on the wire.
    public List<string> ObservedSubmissions { get; } = [];

    // The question bank, settable because the whole point of TASK-010 is that
    // the questionnaire is data: a test rewrites this and the client must
    // render the new set without a line of it changing.
    public List<Question> Questions { get; set; } =
    [
        new Question("q1", "substance_use_frequency", "Колко често?", "scale",
            [new QuestionOption(0, "Никога"), new QuestionOption(1, "Рядко"), new QuestionOption(2, "Често")]),
        new Question("q2", "mental_state", "Как се чувстваш?", "scale",
            [new QuestionOption(0, "Добре"), new QuestionOption(1, "Тежко")]),
        new Question("q3", "depressive_symptoms", "Тъжно ли ти е?", "choice",
            [new QuestionOption(0, "Не"), new QuestionOption(1, "Да")]),
    ];

    // Simulates the API refusing the next submission — a 400 for a gap in the
    // answers, a 500, a proxy in the way.
    public bool FailNextSubmission { get; set; }

    // Simulates the backend storing the answers but not being able to score
    // them, because the AI service is down: a 201 with scored=false.
    public bool NextSubmissionComesBackUnscored { get; set; }

    // Simulates a retry of scoring failing too, so the page must stay on its
    // retry state rather than show a result.
    public bool FailNextScore { get; set; }

    public int ScoreRetries { get; private set; }

    // The plans generated per user, so "current" answers with what was made
    // rather than a fresh one each time.
    private readonly Dictionary<string, ActionPlan> _plans = [];

    // Trusted contacts and Safe Mode state, per user — see TrustedContactsService
    // and SafeModeService. Mirrors the backend's own validation loosely: enough
    // to exercise the client, not a second copy of TrustedContactsEndpointTests.
    private readonly Dictionary<string, List<FakeContact>> _contacts = [];
    private readonly Dictionary<string, FakeSafeMode> _safeMode = [];
    private int _nextContactId;

    private sealed record FakeContact(
        string Id, string Name, string PhoneNumber, string? Email, string? Relationship, int Priority);

    private sealed class FakeSafeMode
    {
        public bool IsActive;
        public int ThresholdMinutes = 60;
        public List<string> ContactIds = [];
    }

    // The bodies of every POST /safe-mode/location, so a test can assert the
    // client actually stopped sending them once Safe Mode turned off.
    public List<string> ObservedLocationUpdates { get; } = [];

    // Crisis resources, gamification and SOS-event state — TASK-024/025/026.
    // Settable per test rather than tracked per user: these fakes exist to
    // exercise the client's own logic (a fallback, a celebration), which the
    // real endpoints' full behaviour is already covered by backend tests for.
    public List<CrisisResource> CrisisResources { get; set; } =
    [
        new CrisisResource("server-1", "Server Hotline", "From the network.", "000", null, "GLOBAL"),
    ];

    // Simulates GET /crisis-resources failing outright — the network-failure
    // scenario CrisisResourcesService's local fallback exists for.
    public bool FailCrisisResources { get; set; }

    // Simulates POST /sos-events failing — a network error, a 500. The
    // caller (SosEventsService) must swallow this rather than throw.
    public bool FailNextSosTrigger { get; set; }

    public int SosTriggers { get; private set; }

    public UserPoints Points { get; set; } = new(0, 1);

    // What GET /gamification/badges returns, newest first — settable so a
    // test can simulate a badge just having been earned.
    public List<BadgeAward> Badges { get; set; } = [];

    public int PlansGenerated { get; private set; }

    // Simulates the API failing to generate a plan. The backend substitutes its
    // own fallback tasks rather than returning an empty plan, so this stands in
    // for the API itself being unreachable.
    public bool FailNextPlanGeneration { get; set; }

    // Simulates the token being rejected — expired, or the API's signing key
    // rotated. The client cannot tell the difference and should not care.
    public void RevokeAll() => _validTokens.Clear();

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = request.Headers.Authorization?.Parameter;
        ObservedAuthorizationHeaders.Add(token);

        var path = request.RequestUri!.AbsolutePath;

        if (path == "/session" && request.Method == HttpMethod.Post)
        {
            SessionsCreated++;
            return Json(HttpStatusCode.Created, Issue(NewUser()));
        }

        var authenticated = token is not null && _validTokens.Contains(token);

        if (!authenticated)
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        var userId = UserIdOf(token!);

        switch (path)
        {
            case "/session" when request.Method == HttpMethod.Get:
                Refreshes++;
                return Json(HttpStatusCode.OK, Issue(userId));

            case "/profile" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, new ProfileResponse(userId, _modes[userId]));

            case "/profile/mode" when request.Method == HttpMethod.Patch:
                return await UpdateModeAsync(userId, request, cancellationToken);

            case "/preferences" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, _preferences[userId]);

            case "/preferences" when request.Method == HttpMethod.Patch:
                return await UpdatePreferencesAsync(userId, request, cancellationToken);

            case "/diary-entries" when request.Method == HttpMethod.Post:
                return await CreateDiaryEntryAsync(userId, request, cancellationToken);

            case "/diary-insights" when request.Method == HttpMethod.Get:
                InsightsRequests++;

                if (FailNextInsights)
                {
                    FailNextInsights = false;
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError);
                }

                return Json(HttpStatusCode.OK, Insights);

            case "/diary-entries" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, new DiaryEntryPage(
                    [.. _diary.Where(entry => entry.UserId == userId)
                        .Select(entry => entry.Entry)
                        .Reverse()],
                    null));

            case "/risk-assessment/questions" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, new QuestionnaireResponse(Questions));

            case "/risk-assessment/submit" when request.Method == HttpMethod.Post:
                return await SubmitAssessmentAsync(request, cancellationToken);

            case "/trusted-contacts" when request.Method == HttpMethod.Post:
                return await CreateContactAsync(userId, request, cancellationToken);

            case "/trusted-contacts" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, _contacts[userId].OrderBy(c => c.Priority).ToList());

            case "/safe-mode" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, Describe(_safeMode[userId]));

            case "/safe-mode/activate" when request.Method == HttpMethod.Post:
                return await ActivateSafeModeAsync(userId, request, cancellationToken);

            case "/safe-mode/deactivate" when request.Method == HttpMethod.Post:
                _safeMode[userId].IsActive = false;
                return Json(HttpStatusCode.OK, Describe(_safeMode[userId]));

            case "/safe-mode/settings" when request.Method == HttpMethod.Patch:
                return await UpdateSafeModeSettingsAsync(userId, request, cancellationToken);

            case "/safe-mode/location" when request.Method == HttpMethod.Post:
                return await PostLocationAsync(userId, request, cancellationToken);

            case "/crisis-resources" when request.Method == HttpMethod.Get:
                return FailCrisisResources
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    : Json(HttpStatusCode.OK, CrisisResources);

            case "/sos-events" when request.Method == HttpMethod.Post:
                return TriggerSos();

            case "/gamification/points" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, Points);

            case "/gamification/badges" when request.Method == HttpMethod.Get:
                return Json(HttpStatusCode.OK, Badges);
        }

        if (path.StartsWith("/trusted-contacts/", StringComparison.Ordinal))
        {
            var contactId = path["/trusted-contacts/".Length..];

            return request.Method.Method switch
            {
                "GET" => GetContact(userId, contactId),
                "PATCH" => await UpdateContactAsync(userId, contactId, request, cancellationToken),
                "DELETE" => DeleteContact(userId, contactId),
                _ => new HttpResponseMessage(HttpStatusCode.MethodNotAllowed),
            };
        }

        if (path.StartsWith("/risk-assessment/", StringComparison.Ordinal)
            && path.EndsWith("/score", StringComparison.Ordinal)
            && request.Method == HttpMethod.Post)
        {
            return ScoreAssessment(path);
        }

        if (path == "/action-plans/current" && request.Method == HttpMethod.Get)
        {
            return _plans.TryGetValue(userId, out var current)
                ? Json(HttpStatusCode.OK, current)
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        if (path.StartsWith("/action-plans/generate/", StringComparison.Ordinal)
            && request.Method == HttpMethod.Post)
        {
            return GeneratePlan(userId, path.Split('/')[^1]);
        }

        // Any other route stands in for a protected feature endpoint.
        return new HttpResponseMessage(HttpStatusCode.OK);
    }

    private async Task<HttpResponseMessage> UpdateModeAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ModeUpdates++;

        if (FailNextModeUpdate)
        {
            FailNextModeUpdate = false;
            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }

        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var mode = body.TryGetProperty("mode", out var value) ? value.GetString() : null;

        // Mirrors the API: an unrecognised value is a 400 and changes nothing.
        if (!AppModes.TryParse(mode, out var parsed))
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        _modes[userId] = AppModes.ToWire(parsed);

        return Json(HttpStatusCode.OK, new ProfileResponse(userId, _modes[userId]));
    }

    // Mirrors the API: an absent key means "leave alone", an unknown key is a
    // 400, and the complete set always comes back.
    private async Task<HttpResponseMessage> UpdatePreferencesAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        ObservedPreferenceUpdates.Add(body);

        if (FailNextPreferencesUpdate)
        {
            FailNextPreferencesUpdate = false;
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        var update = JsonSerializer.Deserialize<JsonElement>(body);
        var current = _preferences[userId];

        foreach (var property in update.EnumerateObject())
        {
            if (!KnownKeys.Contains(property.Name))
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest);
            }
        }

        _preferences[userId] = new UserPreferences
        {
            NotificationsEnabled = Bool(update, "notificationsEnabled") ?? current.NotificationsEnabled,
            SafeModeDefault = Bool(update, "safeModeDefault") ?? current.SafeModeDefault,
            AppLockEnabled = Bool(update, "appLockEnabled") ?? current.AppLockEnabled,
            Language = Text(update, "language") ?? current.Language,
        };

        return Json(HttpStatusCode.OK, _preferences[userId]);
    }

    // Mirrors the API: every active question answered exactly once with an
    // offered value, or a 400 and nothing stored.
    private async Task<HttpResponseMessage> SubmitAssessmentAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        ObservedSubmissions.Add(body);

        if (FailNextSubmission)
        {
            FailNextSubmission = false;
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        var submission = JsonSerializer.Deserialize<SubmitAssessmentRequest>(body, SerializerOptions);
        var answers = submission?.Answers ?? [];

        var answered = answers
            .GroupBy(answer => answer.QuestionId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(answer => answer.Value).ToList(), StringComparer.Ordinal);

        var complete = Questions.All(question =>
            answered.TryGetValue(question.Id, out var values)
            && values.Count == 1
            && question.Options.Any(option => option.Value == values[0]));

        if (!complete || answered.Count != Questions.Count)
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        if (NextSubmissionComesBackUnscored)
        {
            NextSubmissionComesBackUnscored = false;

            return Json(
                HttpStatusCode.Created,
                new SubmittedAssessmentResponse(Guid.NewGuid().ToString(), false, null, null));
        }

        return Json(
            HttpStatusCode.Created,
            new SubmittedAssessmentResponse(Guid.NewGuid().ToString(), true, 42, RiskLevels.Moderate));
    }

    // Mirrors POST /risk-assessment/{id}/score: scores an assessment whose
    // answers are already stored, without creating another one.
    private HttpResponseMessage ScoreAssessment(string path)
    {
        ScoreRetries++;

        if (FailNextScore)
        {
            FailNextScore = false;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }

        var id = path.Split('/')[2];

        return Json(
            HttpStatusCode.OK,
            new SubmittedAssessmentResponse(id, true, 71, RiskLevels.High));
    }

    // Mirrors POST /action-plans/generate/{id}: idempotent per assessment, and
    // never an empty task list.
    private HttpResponseMessage GeneratePlan(string userId, string assessmentId)
    {
        if (FailNextPlanGeneration)
        {
            FailNextPlanGeneration = false;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        }

        if (_plans.TryGetValue(userId, out var existing)
            && existing.RiskAssessmentId == assessmentId)
        {
            return Json(HttpStatusCode.OK, existing);
        }

        PlansGenerated++;

        var today = DateOnly.FromDateTime(DateTime.Now);

        var plan = new ActionPlan(
            Guid.NewGuid().ToString(),
            "Първата крачка: седмица с малки промени",
            "active",
            assessmentId,
            DateTimeOffset.UtcNow,
            [
                new ActionPlanTask(
                    Guid.NewGuid().ToString(),
                    "Говори с един човек днес",
                    "Само един. Може да е приятел или учител.",
                    false,
                    today),
                new ActionPlanTask(
                    Guid.NewGuid().ToString(),
                    "Раздвижи се 20 минути",
                    "Ходене, колело, каквото ти е под ръка.",
                    false,
                    today.AddDays(1)),
                new ActionPlanTask(
                    Guid.NewGuid().ToString(),
                    "Запиши три реда в дневника",
                    "Как мина денят. Три реда стигат.",
                    false,
                    today.AddDays(2)),
            ]);

        _plans[userId] = plan;

        return Json(HttpStatusCode.Created, plan);
    }

    private static readonly HashSet<string> KnownKeys =
        ["notificationsEnabled", "safeModeDefault", "appLockEnabled", "language"];

    private static bool? Bool(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) ? value.GetBoolean() : null;

    private static string? Text(JsonElement body, string name) =>
        body.TryGetProperty(name, out var value) ? value.GetString() : null;

    private string NewUser()
    {
        var userId = Guid.NewGuid().ToString();
        _modes[userId] = null;
        _preferences[userId] = new UserPreferences();
        _contacts[userId] = [];
        _safeMode[userId] = new FakeSafeMode();

        return userId;
    }

    private async Task<HttpResponseMessage> CreateContactAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var input = (await request.Content!.ReadFromJsonAsync<TrustedContactInput>(cancellationToken))!;

        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.PhoneNumber))
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        var contact = new FakeContact(
            $"contact-{++_nextContactId}", input.Name, input.PhoneNumber, input.Email,
            input.Relationship, input.Priority ?? 0);

        _contacts[userId].Add(contact);

        return Json(HttpStatusCode.Created, Describe(contact));
    }

    private HttpResponseMessage GetContact(string userId, string contactId)
    {
        var contact = _contacts[userId].FirstOrDefault(c => c.Id == contactId);

        return contact is null
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : Json(HttpStatusCode.OK, Describe(contact));
    }

    private async Task<HttpResponseMessage> UpdateContactAsync(
        string userId, string contactId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var index = _contacts[userId].FindIndex(c => c.Id == contactId);

        if (index < 0)
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        var input = (await request.Content!.ReadFromJsonAsync<TrustedContactInput>(cancellationToken))!;
        var current = _contacts[userId][index];

        var updated = current with
        {
            Name = input.Name ?? current.Name,
            PhoneNumber = input.PhoneNumber ?? current.PhoneNumber,
            Email = input.Email is null ? current.Email : (input.Email.Length == 0 ? null : input.Email),
            Relationship = input.Relationship ?? current.Relationship,
            Priority = input.Priority ?? current.Priority,
        };

        _contacts[userId][index] = updated;

        return Json(HttpStatusCode.OK, Describe(updated));
    }

    private HttpResponseMessage DeleteContact(string userId, string contactId)
    {
        var removed = _contacts[userId].RemoveAll(c => c.Id == contactId) > 0;

        if (!removed)
        {
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        // Mirrors the backend cascade: removing a contact removes any Safe
        // Mode designation naming it.
        _safeMode[userId].ContactIds.Remove(contactId);

        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private async Task<HttpResponseMessage> ActivateSafeModeAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var contactIds = body.TryGetProperty("trustedContactIds", out var ids)
            ? ids.EnumerateArray().Select(id => id.GetString()!).ToList()
            : [];

        if (contactIds.Count == 0)
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        var state = _safeMode[userId];
        state.IsActive = true;
        state.ContactIds = contactIds;

        if (body.TryGetProperty("inactivityThresholdMinutes", out var threshold)
            && threshold.ValueKind == JsonValueKind.Number)
        {
            state.ThresholdMinutes = threshold.GetInt32();
        }

        return Json(HttpStatusCode.OK, Describe(state));
    }

    private async Task<HttpResponseMessage> UpdateSafeModeSettingsAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var state = _safeMode[userId];

        if (body.TryGetProperty("inactivityThresholdMinutes", out var threshold)
            && threshold.ValueKind == JsonValueKind.Number)
        {
            state.ThresholdMinutes = threshold.GetInt32();
        }

        if (body.TryGetProperty("trustedContactIds", out var ids) && ids.ValueKind == JsonValueKind.Array)
        {
            state.ContactIds = ids.EnumerateArray().Select(id => id.GetString()!).ToList();
        }

        return Json(HttpStatusCode.OK, Describe(state));
    }

    private async Task<HttpResponseMessage> PostLocationAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        ObservedLocationUpdates.Add(body);

        if (!_safeMode[userId].IsActive)
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    private static object Describe(FakeContact contact) => new
    {
        id = contact.Id,
        name = contact.Name,
        phoneNumber = contact.PhoneNumber,
        email = contact.Email,
        relationship = contact.Relationship,
        priority = contact.Priority,
        createdAt = DateTimeOffset.UtcNow,
        updatedAt = DateTimeOffset.UtcNow,
    };

    private static object Describe(FakeSafeMode state) => new
    {
        isActive = state.IsActive,
        activatedAt = state.IsActive ? DateTimeOffset.UtcNow : (DateTimeOffset?)null,
        inactivityThresholdMinutes = state.ThresholdMinutes,
        lastActivityAt = state.IsActive ? DateTimeOffset.UtcNow : (DateTimeOffset?)null,
        trustedContactIds = state.ContactIds,
    };

    // Tokens are "userId#sequence" so a test can tell a reissued token from the
    // one it replaced while still recovering the user behind it.
    private SessionResponse Issue(string userId)
    {
        var token = $"{userId}#{++_issued}";
        _validTokens.Add(token);

        return new SessionResponse(token, userId, DateTimeOffset.UtcNow.AddDays(90));
    }

    private static string UserIdOf(string token) => token.Split('#')[0];

    // Mirrors the API: an entry already stored under this client id comes back
    // as a 200 rather than being stored again.
    private async Task<HttpResponseMessage> CreateDiaryEntryAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        DiaryCreateAttempts++;

        if (DiaryOffline)
        {
            throw new HttpRequestException("Connection refused.");
        }

        if (RefuseNextDiaryEntry)
        {
            RefuseNextDiaryEntry = false;

            return Json(HttpStatusCode.BadRequest, new { error = new { message = "mood is required." } });
        }

        if (DiaryEntryStatus is { } status)
        {
            return Json(status, new { error = new { message = "refused." } });
        }

        var body = (await request.Content!.ReadFromJsonAsync<CreateDiaryEntry>(cancellationToken))!;

        var existing = _diary.FirstOrDefault(
            stored => stored.UserId == userId && stored.ClientEntryId == body.ClientEntryId);

        if (existing.Entry is not null)
        {
            return Json(HttpStatusCode.OK, existing.Entry);
        }

        var now = DateTimeOffset.UtcNow;
        var entry = new DiaryEntry(
            Guid.NewGuid().ToString(),
            DateOnly.FromDateTime(now.UtcDateTime),
            body.Mood,
            body.Craving,
            body.UsedToday,
            body.Triggers,
            body.WhatHelped,
            body.Note,
            true,
            now,
            now);

        _diary.Add((userId, body.ClientEntryId, entry));

        return Json(HttpStatusCode.Created, entry);
    }

    private HttpResponseMessage TriggerSos()
    {
        SosTriggers++;

        if (FailNextSosTrigger)
        {
            FailNextSosTrigger = false;

            return new HttpResponseMessage(HttpStatusCode.InternalServerError);
        }

        return Json(
            HttpStatusCode.Created,
            new SosEventResult(
                $"sos-{SosTriggers}", DateTimeOffset.UtcNow, contactNotified: false, notificationStatus: "pending"));
    }

    private static HttpResponseMessage Json<T>(HttpStatusCode status, T body) =>
        new(status) { Content = JsonContent.Create(body) };
}
