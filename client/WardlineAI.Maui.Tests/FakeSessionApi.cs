using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace WardlineAI.Maui.Tests;

public sealed class FakeSessionApi : HttpMessageHandler
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly HashSet<string> _validTokens = [];
    private readonly Dictionary<string, string?> _modes = [];
    private readonly Dictionary<string, UserPreferences> _preferences = [];

    private readonly List<(string UserId, string ClientEntryId, DiaryEntry Entry)> _diary = [];

    public int DiaryCreateAttempts { get; private set; }

    public bool DiaryOffline { get; set; }

    public DiaryInsights Insights { get; set; } =
        new(DiaryInsightStatuses.NotEnoughData, [], 0, 0, null);

    public bool FailNextInsights { get; set; }

    public int InsightsRequests { get; private set; }

    public bool RefuseNextDiaryEntry { get; set; }

    public HttpStatusCode? DiaryEntryStatus { get; set; }
    private int _issued;

    public int SessionsCreated { get; private set; }

    public int Refreshes { get; private set; }

    public int ModeUpdates { get; private set; }

    public List<string> ObservedPreferenceUpdates { get; } = [];

    public List<string?> ObservedAuthorizationHeaders { get; } = [];

    public bool FailNextPreferencesUpdate { get; set; }

    public bool FailNextModeUpdate { get; set; }

    public List<string> ObservedSubmissions { get; } = [];

    public List<Question> Questions { get; set; } =
    [
        new Question("q1", "substance_use_frequency", "Колко често?", "scale",
            [new QuestionOption(0, "Никога"), new QuestionOption(1, "Рядко"), new QuestionOption(2, "Често")]),
        new Question("q2", "mental_state", "Как се чувстваш?", "scale",
            [new QuestionOption(0, "Добре"), new QuestionOption(1, "Тежко")]),
        new Question("q3", "depressive_symptoms", "Тъжно ли ти е?", "choice",
            [new QuestionOption(0, "Не"), new QuestionOption(1, "Да")]),
    ];

    public bool FailNextSubmission { get; set; }

    public bool NextSubmissionComesBackUnscored { get; set; }

    public bool FailNextScore { get; set; }

    public int ScoreRetries { get; private set; }

    private readonly Dictionary<string, ActionPlan> _plans = [];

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
        public string? PendingNotice;
    }

    public List<string> ObservedLocationUpdates { get; } = [];

    public int NoticeDismissals { get; private set; }

    public List<CrisisResource> CrisisResources { get; set; } =
    [
        new CrisisResource("server-1", "Server Hotline", "From the network.", "000", null, "GLOBAL"),
    ];

    public bool FailCrisisResources { get; set; }

    public bool FailNextSosTrigger { get; set; }

    public int SosTriggers { get; private set; }

    public UserPoints Points { get; set; } = new(0, 1);

    public List<BadgeAward> Badges { get; set; } = [];

    public int PlansGenerated { get; private set; }

    public bool FailNextPlanGeneration { get; set; }

    public void RevokeAll() => _validTokens.Clear();

    // --- optional accounts -------------------------------------------------------
    // Normalized username -> (user id, password). The API's own normalization
    // rule, so the fake agrees with it on case and padding.
    private readonly Dictionary<string, (string UserId, string Password)> _accounts =
        new(StringComparer.Ordinal);

    private readonly Dictionary<string, string> _usernames = new(StringComparer.Ordinal);

    public int LoginAttempts { get; private set; }

    public int ClaimAttempts { get; private set; }

    // Answers every login with 429, whatever the credentials.
    public bool ThrottleLogin { get; set; }

    public bool ThrottleClaim { get; set; }

    // Answers every login by refusing to connect at all.
    public bool AccountsOffline { get; set; }

    public static string Normalize(string username) =>
        username.Trim().Normalize(System.Text.NormalizationForm.FormC).ToLowerInvariant();

    // Puts an account in place without going through /account/claim, for the
    // "second device" case where the app only ever logs in.
    public string GivenAccount(string username, string password)
    {
        var userId = NewUser();

        _accounts[Normalize(username)] = (userId, password);
        _usernames[userId] = username.Trim();

        return userId;
    }

    public string? UsernameOf(string userId) =>
        _usernames.TryGetValue(userId, out var username) ? username : null;

    // The mode a user already has on the server, for the "log in on a second
    // device and see that account's data" case.
    public void GivenMode(string userId, string? mode) => _modes[userId] = mode;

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

        // Anonymous, like the real one: a caller logging in holds no token.
        if (path == "/auth/login" && request.Method == HttpMethod.Post)
        {
            return await LoginAsync(request, cancellationToken);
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

            case "/account" when request.Method == HttpMethod.Get:
                return AccountsOffline
                    ? throw new HttpRequestException("Connection refused.")
                    : Json(HttpStatusCode.OK, new AccountResponse(userId, UsernameOf(userId)));

            case "/account/claim" when request.Method == HttpMethod.Post:
                return await ClaimAsync(userId, request, cancellationToken);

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
                _safeMode[userId].PendingNotice = null;
                return Json(HttpStatusCode.OK, Describe(_safeMode[userId]));

            case "/safe-mode/notice/dismiss" when request.Method == HttpMethod.Post:
                NoticeDismissals++;
                _safeMode[userId].PendingNotice = null;
                return new HttpResponseMessage(HttpStatusCode.NoContent);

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

        if (!AppModes.TryParse(mode, out var parsed))
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        _modes[userId] = AppModes.ToWire(parsed);

        return Json(HttpStatusCode.OK, new ProfileResponse(userId, _modes[userId]));
    }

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

    // Mirrors the real endpoint's answers, which is the whole point of it being
    // here: one 401 with one body for every way a login can fail, so a test can
    // show the app cannot tell them apart either.
    private async Task<HttpResponseMessage> LoginAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LoginAttempts++;

        if (AccountsOffline)
        {
            throw new HttpRequestException("Connection refused.");
        }

        if (ThrottleLogin)
        {
            return Json(
                HttpStatusCode.TooManyRequests,
                new { error = new { code = "rate_limited", message = "Твърде много опити." } });
        }

        var body = (await request.Content!.ReadFromJsonAsync<Credentials>(cancellationToken))!;

        var normalized = Normalize(body.Username ?? string.Empty);

        if (!_accounts.TryGetValue(normalized, out var account)
            || !string.Equals(account.Password, body.Password, StringComparison.Ordinal))
        {
            return Rejected();
        }

        return Json(HttpStatusCode.OK, Issue(account.UserId));
    }

    private static HttpResponseMessage Rejected() =>
        Json(
            HttpStatusCode.Unauthorized,
            new
            {
                error = new
                {
                    code = "unauthorized",
                    message = "Грешно потребителско име или парола. "
                        + "Ако си опитвал няколко пъти, изчакай малко и опитай отново.",
                },
            });

    private async Task<HttpResponseMessage> ClaimAsync(
        string userId, HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ClaimAttempts++;

        if (AccountsOffline)
        {
            throw new HttpRequestException("Connection refused.");
        }

        if (ThrottleClaim)
        {
            return Json(
                HttpStatusCode.TooManyRequests,
                new { error = new { code = "rate_limited", message = "Твърде много опити." } });
        }

        var body = (await request.Content!.ReadFromJsonAsync<Credentials>(cancellationToken))!;

        if (_usernames.ContainsKey(userId))
        {
            return Json(
                HttpStatusCode.Conflict,
                new
                {
                    error = new
                    {
                        code = "credentials_already_set",
                        message = "Този профил вече има потребителско име и парола. "
                            + "Няма как да бъдат сменени.",
                    },
                });
        }

        var normalized = Normalize(body.Username ?? string.Empty);

        if (_accounts.ContainsKey(normalized))
        {
            return Json(
                HttpStatusCode.Conflict,
                new
                {
                    error = new
                    {
                        code = "username_taken",
                        message = "Това потребителско име е заето. Опитай друго.",
                    },
                });
        }

        _accounts[normalized] = (userId, body.Password!);
        _usernames[userId] = body.Username!.Trim();

        return Json(HttpStatusCode.OK, new AccountResponse(userId, _usernames[userId]));
    }

    private sealed record Credentials(string? Username, string? Password);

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

        // Mirrors the server: deleting the last designated contact turns Safe Mode
        // off and leaves a notice for the next status load.
        var state = _safeMode[userId];

        if (state.IsActive && state.ContactIds.Contains(contactId) && state.ContactIds.Count == 1)
        {
            state.IsActive = false;
            state.PendingNotice = "contacts_removed";
        }

        state.ContactIds.Remove(contactId);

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
            // The same shape and code the real API answers with.
            return Json(HttpStatusCode.BadRequest, new
            {
                error = new
                {
                    code = "safe_mode_needs_contact",
                    message = "Choose at least one trusted contact to turn Safe Mode on.",
                },
            });
        }

        var state = _safeMode[userId];
        state.IsActive = true;
        state.PendingNotice = null;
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
        minInactivityThresholdMinutes = 15,
        lastActivityAt = state.IsActive ? DateTimeOffset.UtcNow : (DateTimeOffset?)null,
        trustedContactIds = state.ContactIds,
        notice = state.PendingNotice,
    };

    private SessionResponse Issue(string userId)
    {
        var token = $"{userId}#{++_issued}";
        _validTokens.Add(token);

        return new SessionResponse(token, userId, DateTimeOffset.UtcNow.AddDays(90));
    }

    private static string UserIdOf(string token) => token.Split('#')[0];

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
