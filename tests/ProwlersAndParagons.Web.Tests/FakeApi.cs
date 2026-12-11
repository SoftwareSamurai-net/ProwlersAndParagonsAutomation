using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace ProwlersAndParagons.Web.Tests;

/// <summary>
/// The accounts server, as far as the browser can tell.
///
/// <para><b>It is not a second implementation of the server, and the split is deliberate.</b>
/// What the server <em>does</em> — single-use tokens, hashed secrets, one character per account,
/// who may read the book — is tested against the real code in <c>tests/worker</c>, running the
/// real migration in real SQLite. What is tested here is the other half: how the browser behaves
/// when the server answers 401, or 404, or nothing at all. This only has to produce those
/// answers.</para>
///
/// <para>The one thing that could drift is the <em>contract</em> — an address or a field name
/// changing on one side only. That is pinned by <c>AccountsContractTests</c> in the engine
/// suite, which reads both sides and compares them.</para>
///
/// <para><b>Signed out is the default</b>, so every test written before accounts existed still
/// renders the app it was written against: an anonymous visitor whose character is in this
/// browser.</para>
/// </summary>
public sealed class FakeApi : HttpMessageHandler
{
    /// <summary>Who the server says is signed in, or null for nobody.</summary>
    public (string Key, string DisplayName)? SignedIn { get; set; }

    /// <summary>
    /// Whether the signed-in account has ticked "I am a GM" — see <c>Identity.IsGm</c>.
    ///
    /// <para><b>A parallel flag rather than a third element on <see cref="SignedIn"/>, on
    /// purpose.</b> Widening that tuple would be a breaking change to every test in this project
    /// that sets it, for a field most of them have no opinion about — the same reason
    /// <see cref="ManagesInvitations"/> is its own property rather than a third element there.</para>
    ///
    /// <para><b>True by default — unlike <see cref="ManagesInvitations"/>, and deliberately
    /// so.</b> The real server's own default for a fresh account is off; this fixture's is on,
    /// because campaign tooling this flag now gates is what most of this project's several
    /// hundred campaign tests are <em>about</em>, not an admin corner a handful of tests opt
    /// into. A test about the flag itself — or about what a non-GM account sees — sets this
    /// false explicitly; everything else keeps working exactly as it did before the flag
    /// existed.</para>
    /// </summary>
    public bool SignedInIsGm { get; set; } = true;

    /// <summary>
    /// Every account's stored character, keyed by account, exactly as the browser sent it.
    ///
    /// <para><b>Keyed, because one shared slot was a second lie of the same kind the verify route
    /// used to tell.</b> A single field meant two signed-in accounts on one instance shared one
    /// character — so any test about two accounts and their characters would have been quietly a
    /// test about one, and would have passed against a server that had no notion of ownership at
    /// all. Found by a fix audit against the unmodified stub; the real server's own tests do cover
    /// this, which is why nothing was actually broken in production code.</para>
    /// </summary>
    /// <remarks>
    /// Private: every test reaches it through <see cref="StoredCharacter"/> or through the routes,
    /// and a public collection on a stub is an invitation to set up a state the real server could
    /// never be in. Qodana caught it as public within minutes of it being written.
    /// </remarks>
    private readonly Dictionary<(string Account, string Id), Stored> _characters = [];

    /// <summary>
    /// One stored character, in the four fields the real server keeps beside the payload.
    ///
    /// <para><b>This held only the label and the payload, and that was a gap of exactly the kind
    /// this class exists not to have.</b> `campaign_id` has been a column since 0005 and the list
    /// endpoint has answered it since; this stub dropped it on the floor, so every browser-side
    /// test of "which game is this character in" was asserting against a fake that could never
    /// have said. `kind`, `tier_id` and `spent` arrived with 0008 and are stored here from the
    /// start for the same reason — a stub that answers less than the real server turns a broken
    /// round trip into a green suite.</para>
    /// </summary>
    private sealed record Stored(
        string Label,
        string Payload,
        long UpdatedAt,
        string? CampaignId = null,
        string? Kind = null,
        string? TierId = null,
        int? Spent = null,
        string? VariantOf = null,
        string? VariantKind = null);

    /// <summary>
    /// A counter, not a clock. The list is ordered by it and the browser adopts the first entry, so
    /// the order has to be deterministic — a real timestamp would let two saves in the same
    /// millisecond order themselves either way and make a passing test a coin toss.
    /// </summary>
    /// <summary>
    /// The stamp the next stored character gets, moving forward one step at a time.
    ///
    /// <para><b>It starts from now rather than from zero, and that is a correctness fix rather
    /// than a nicety.</b> A bare counter handed out 1, 2, 3 — timestamps a millisecond after the
    /// epoch — and the real server writes <c>Date.now()</c>. Nothing asserted on the value, so it
    /// went unnoticed until a panel started printing "edited …" beside a character and every proof
    /// page in the project read <em>over a year ago</em>. This class's own remarks name the rule it
    /// was breaking: a stub that answers something the real server never would is worse than no
    /// stub.</para>
    ///
    /// <para>Still a counter underneath, because ordering is the only property anything here reads
    /// — the list comes back most-recently-touched first — and a counter cannot hand out two equal
    /// stamps the way a fast clock can.</para>
    ///
    /// <para><b>It starts a minute <i>behind</i> now, and the minute is headroom this had none
    /// of.</b> <see cref="Ages.Since"/> answers null for a stamp it has not reached — correctly,
    /// because a character edited in the future is not a thing to narrate — so a row whose stamp is
    /// ahead of the render draws no time at all, and the two tests that count those phrases go red.
    /// <b>That is not reasoning, it is watched</b>: seed this a minute forward instead and
    /// <c>RosterTests.TheTimeBelongsToTheRecentOrder</c> and
    /// <c>ATimeIsShownOnlyOnceThereAreTwoCharactersToTellApart</c> both fail on the spot, with the
    /// same <c>Assert.Equal</c> shape those tests failed with in the wild. Starting exactly at now
    /// left single-digit milliseconds of that headroom, because the counter is pre-incremented: the
    /// first save of a fixture is stamped a millisecond ahead, the eighth eight, and the render is
    /// what has to catch up.</para>
    ///
    /// <para><b>What is <i>not</i> established is that this was the cause of the flake it was found
    /// through.</b> <c>TheTimeBelongsToTheRecentOrder</c> failed three times here — twice under
    /// <c>scripts/count-tests.sh</c>, once replicating its <c>dotnet test</c> line — and would not
    /// reproduce on demand either before or after this line changed, including twenty runs of the
    /// same suites and three under deliberate load. So this removes a real and provable way for
    /// those tests to fail; whether it removes the one that fired is not something the runs
    /// support, and a later recurrence should be read as this hypothesis being wrong rather than as
    /// a new fault.</para>
    /// </summary>
    private long _clock = DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeMilliseconds();

    /// <summary>This account's cap, as the list endpoint reports it. Five, like the server's default.</summary>
    public int Limit { get; set; } = 5;

    /// <summary>
    /// The id `StoredCharacter` writes under. A fixed, well-formed one, so a test that only cares
    /// that a character exists on the server does not have to mint an id — and so the shape the
    /// real server validates is still the shape the stub stores.
    /// </summary>
    private const string ConvenienceId = "c_0000000000000000000000";

    /// <summary>
    /// The one character of whoever is signed in. Convenience for the many tests with one account
    /// and one character, which is most of them.
    ///
    /// <para>Reading it with several stored answers the most recently touched, which is the one the
    /// browser would have open. Setting it replaces whatever single character is there, under a
    /// fixed id — so a test that only cares "there is a character on the server" does not have to
    /// invent one.</para>
    ///
    /// <para>Setting it with nobody signed in is a test mistake rather than a state the server can
    /// be in, so it throws rather than silently storing nothing.</para>
    /// </summary>
    public string? StoredCharacter
    {
        get => SignedIn is { } who
            ? _characters.Where(e => e.Key.Account == who.Key)
                         .OrderByDescending(e => e.Value.UpdatedAt)
                         .Select(e => e.Value.Payload)
                         .FirstOrDefault()
            : null;
        set
        {
            var who = SignedIn ?? throw new InvalidOperationException(
                "Nobody is signed in, so there is no account for this character to belong to. "
                + "Set SignedIn first.");

            foreach (var key in _characters.Keys.Where(k => k.Account == who.Key).ToList())
                _characters.Remove(key);

            if (value is not null) _characters[(who.Key, ConvenienceId)] = new Stored("Unnamed character", value, ++_clock);
        }
    }

    /// <summary>A Power's entry, for whoever is allowed to read one.</summary>
    public Dictionary<string, string> Book { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The recorded conversations, as the server would bundle and answer them — a JSON object
    /// keyed by file name, matching what <c>worker/transcripts-corpus.js</c> holds. Populated
    /// with the real files by default; see <c>RenderContext</c>.
    /// </summary>
    public string? TranscriptsBundle { get; set; }

    /// <summary>
    /// Set to have <c>/api/transcripts</c> refuse even a signed-in caller — the shape of a
    /// server that has the route but not the data, or one that is simply down for a moment.
    /// </summary>
    public bool TranscriptsUnavailable { get; set; }

    /// <summary>Set to have every call fail the way a missing network does.</summary>
    public bool Unreachable { get; set; }

    /// <summary>
    /// Set to answer everything with the app's own page and a 200.
    ///
    /// <para>That is what a deploy without its server actually does — <c>_redirects</c> serves
    /// every unmatched path as <c>index.html</c> — so "success" is not proof of an answer, and
    /// a client that believed the status would take the app down on the first frame.</para>
    /// </summary>
    public bool ServerNotDeployed { get; set; }

    /// <summary>Every address asked for, in order, so a test can assert nothing was called.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>
    /// Whether the signed-in account may manage who can sign in.
    ///
    /// <para><b>False by default, which is the interesting case.</b> Most accounts are not
    /// administrators, and what the page does for one of those — say so, and show nothing — is
    /// the behaviour worth being sure of. The real server answers such an account with the same
    /// 404 it gives an address it does not route, so that is what this answers too.</para>
    /// </summary>
    public bool ManagesInvitations { get; set; }

    /// <summary>Who may have an account, as the list endpoint reports them.</summary>
    /// <remarks>
    /// A list rather than a canned body, so a test can add a row and assert the page redraws.
    /// Each entry is exactly the shape the server sends; the contract between the two is pinned
    /// by <c>AccountsContractTests</c> and not by this.
    /// </remarks>
    public List<(string? Id, string Email, bool GrantsAdmin, bool HasSignedIn, bool Removable)>
        Invited { get; } = [];

    /// <summary>The address the server calls "you" in that list. The signed-in account's.</summary>
    public string You { get; set; } = "you@example.test";

    /// <summary>
    /// Every recorded failure, as the error-log endpoint reports it. Gated by
    /// <see cref="ManagesInvitations"/>, the same as <see cref="Invited"/> — the real server
    /// answers both from the identical check.
    /// </summary>
    public List<(string Category, string Route, string Kind, string? Detail, int Occurrences,
        long FirstAt, long LastAt, string Reference)> ErrorLogRows { get; } = [];

    /// <summary>Set to have an invitation refuse to be added or withdrawn.</summary>
    public bool RefuseInvitationChanges { get; set; }

    /// <summary>Set to have a display-name change refused, the way the real server refuses one
    /// that is not a usable string.</summary>
    public bool RefuseDisplayNameChanges { get; set; }

    /// <summary>Set to have a change to the "I am a GM" flag refused, the way the real server
    /// refuses a value that is not a boolean.</summary>
    public bool RefuseIsGmChanges { get; set; }

    /// <summary>Set false to have a newly-added address fail to be mailed. True by default.</summary>
    public bool InvitationMailSucceeds { get; set; } = true;

    /// <summary>
    /// What a request for a sign-in link answers. 204 by default.
    ///
    /// <para><b>A knob rather than a copy of the server's validation.</b> Whether something is an
    /// address is the server's decision and is tested against the server; what is tested here is
    /// the page's reaction to each answer, and a second validator in the tests would be a second
    /// validator to keep in step.</para>
    /// </summary>
    public HttpStatusCode LinkRequestAnswer { get; set; } = HttpStatusCode.NoContent;

    /// <summary>
    /// The failure reference the real server puts in a 500 body, or null for a server that
    /// answered without one.
    ///
    /// <para>Both shapes are real and the client has to hold up in each: the reference exists
    /// only on the path that catches an exception, and something in front of the app — a proxy,
    /// an edge error page — can produce a failure with no JSON in it at all.</para>
    /// </summary>
    public string? LinkRequestReference { get; set; }

    /// <summary>
    /// Held between a request being recorded and its answer being handed back, so a test can
    /// decide the order two answers arrive in.
    ///
    /// <para><b>This is a seam at the wire and nowhere else, which is the only place one belongs
    /// here.</b> The campaign approval work records the lesson: a seam placed where the race is
    /// not races nothing and reads as a guarantee. The race the palette guards against is between
    /// two HTTP answers to two different queries, so the gate is on the answer — the request has
    /// already been counted into <see cref="Asked"/> by the time it is reached, which is what lets
    /// a test know a call is in flight before releasing it.</para>
    ///
    /// <para>Null for every test that does not care, and then this costs an <c>await</c> on an
    /// already-completed task.</para>
    /// </summary>
    public Func<HttpRequestMessage, Task>? Holding { get; set; }

    /// <summary>
    /// Set to refuse every address under <c>/api/rulebook/</c> with a 401 while
    /// <see cref="SignedIn"/> still says somebody is here.
    ///
    /// <para><b>This is the session that expired, and it is not the same state as being signed
    /// out.</b> The browser remembers who it is — <see cref="Accounts"/> asks the server once and
    /// keeps the answer — so a session dropped on the server, or signed out in another tab, is a
    /// client that goes on believing it may read the book and a server that refuses every request
    /// for it. There is no way to reach that through this app's own UI, and it is exactly the state
    /// in which "the book has nothing for you" is a lie.</para>
    ///
    /// <para>On the prefix, because that is where the real server refuses: one rule for all four
    /// addresses, checked before any of them is dispatched.</para>
    /// </summary>
    public bool BookRefusesTheSession { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var path = request.RequestUri!.AbsolutePath;
        Asked.Add(request.Method + " " + path + request.RequestUri.Query);

        if (Unreachable) throw new HttpRequestException("no network");
        if (ServerNotDeployed) return await Text(HttpStatusCode.OK, "<!DOCTYPE html><html><body></body></html>");

        if (Holding is { } gate) await gate(request);

        if (BookRefusesTheSession && path.StartsWith("/api/rulebook/", StringComparison.Ordinal))
            return await Status(HttpStatusCode.Unauthorized);

        return await Answer(path, request);
    }

    /// <summary>What this server answers one address with. Split out so the gate above can wrap it.</summary>
    private Task<HttpResponseMessage> Answer(string path, HttpRequestMessage request) =>
        path switch
        {
            "/api/me" => Identity(),
            "/api/me/display-name" => SetDisplayName(request),
            "/api/me/is-gm" => SetIsGm(request),

            "/api/auth/request" => LinkRequestReference is null
                ? Status(LinkRequestAnswer)
                : Json($"{{\"error\":\"Something went wrong at this end.\","
                       + $"\"reference\":{Quote(LinkRequestReference)}}}", LinkRequestAnswer),

            // **The same identity `/api/me` gives, not a hardcoded one.** It used to answer with a
            // fixed key whatever `SignedIn` said, which made a test about two accounts on one
            // machine quietly a test about one: the second sign-in returned the first one's key.
            // A stub that answers something the real server never would is worse than no stub.
            "/api/auth/verify" => Identity(),

            "/api/auth/signout" => Status(HttpStatusCode.NoContent),

            "/api/characters" => CharacterList(),
            var p when p.StartsWith("/api/characters/", StringComparison.Ordinal) =>
                Character(request, p["/api/characters/".Length..]),

            "/api/campaigns" => CampaignList(),
            var p when p.StartsWith("/api/campaigns/", StringComparison.Ordinal) =>
                Campaign(request, p["/api/campaigns/".Length..]),

            // The two lists are two addresses on purpose, so a missing parameter cannot default
            // to the wrong half of the feature — see the note in worker/index.js.
            "/api/memberships" => MembershipList(),
            "/api/memberships/inbox" => MembershipInbox(),
            "/api/memberships/join" => MembershipJoin(request),
            var p when p.StartsWith("/api/memberships/", StringComparison.Ordinal) =>
                Membership(request, p["/api/memberships/".Length..]),

            "/api/rulebook/power" => Entry(request),
            "/api/rulebook/contents" => Contents(),
            "/api/rulebook/search" => Found(request),
            "/api/rulebook/passage" => Passage(request),

            "/api/transcripts" => Transcripts(),

            "/api/admin/invitations" => InvitationList(request),
            var p when p.StartsWith("/api/admin/invitations/", StringComparison.Ordinal) =>
                Invitation(request, p["/api/admin/invitations/".Length..]),

            "/api/admin/error-log" => ErrorLogList(),

            "/api/admin/accounts" => ManagedAccountList(),
            var p when p.StartsWith("/api/admin/accounts/", StringComparison.Ordinal) =>
                ManagedAccount(request, p["/api/admin/accounts/".Length..]),

            _ => Status(HttpStatusCode.NotFound),
        };

    /// <summary>Whoever <see cref="SignedIn"/> says, or 401. One answer, so two routes agree.</summary>
    private Task<HttpResponseMessage> Identity() =>
        SignedIn is { } who
            ? Json($$"""{"key":"{{who.Key}}","displayName":"{{who.DisplayName}}","isGm":{{Lower(SignedInIsGm)}}}""")
            : Status(HttpStatusCode.Unauthorized);

    /// <summary>
    /// Change the signed-in account's own name, or 401.
    ///
    /// <para>The real rule — trimmed, capped, refused for a shape it cannot store, blank resets
    /// to the account's email — is tested against the real server in <c>tests/worker</c>; this
    /// only has to give the client something to react to, so a name that is not a usable string
    /// is the one shape refused here.</para>
    /// </summary>
    private Task<HttpResponseMessage> SetDisplayName(HttpRequestMessage request)
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);
        if (RefuseDisplayNameChanges) return Status(HttpStatusCode.BadRequest);

        var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        using var sent = JsonDocument.Parse(body);

        if (!sent.RootElement.TryGetProperty("displayName", out var named)
            || named.ValueKind != JsonValueKind.String)
        {
            return Status(HttpStatusCode.BadRequest);
        }

        // The same identity `/api/me` gives, not a hand-built one — see the note on
        // `/api/auth/verify` above; the same lesson applies here.
        SignedIn = (who.Key, named.GetString() ?? who.DisplayName);

        return Identity();
    }

    /// <summary>
    /// Change the signed-in account's own "I am a GM" preference, or 401.
    ///
    /// <para>Same bar as <see cref="SetDisplayName"/>: the real validation — boolean or refused —
    /// is tested against the real server in <c>tests/worker</c>; this only has to give the
    /// client something to react to.</para>
    /// </summary>
    private Task<HttpResponseMessage> SetIsGm(HttpRequestMessage request)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (RefuseIsGmChanges) return Status(HttpStatusCode.BadRequest);

        var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        using var sent = JsonDocument.Parse(body);

        if (!sent.RootElement.TryGetProperty("isGm", out var wanted)
            || (wanted.ValueKind != JsonValueKind.True && wanted.ValueKind != JsonValueKind.False))
        {
            return Status(HttpStatusCode.BadRequest);
        }

        SignedInIsGm = wanted.GetBoolean();

        return Identity();
    }

    /// <summary>
    /// The list, and the cap. Ordered most recently touched first, as the real server orders it —
    /// the browser adopts the first entry when it has no opinion about which character is open, so
    /// a stub that returned them in another order would test a different feature.
    /// </summary>
    private Task<HttpResponseMessage> CharacterList()
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);

        var mine = _characters
            .Where(e => e.Key.Account == who.Key)
            .OrderByDescending(e => e.Value.UpdatedAt)
            .Select(e => $$"""
                {"id":"{{e.Key.Id}}","label":{{Quote(e.Value.Label)}},
                 "updatedAt":{{e.Value.UpdatedAt}},
                 "campaignId":{{Quote(e.Value.CampaignId)}},
                 "kind":{{Quote(e.Value.Kind)}},
                 "tierId":{{Quote(e.Value.TierId)}},
                 "spent":{{e.Value.Spent?.ToString(CultureInfo.InvariantCulture) ?? "null"}},
                 "variantOf":{{Quote(e.Value.VariantOf)}},
                 "variantKind":{{Quote(e.Value.VariantKind)}}}
                """);

        return Json($$"""{"limit":{{Limit}},"characters":[{{string.Join(",", mine)}}]}""");
    }

    /// <summary>
    /// Held open before a character is answered, so a test can decide what order two reads finish
    /// in.
    ///
    /// <para><b>A slow response is a state the real server genuinely has</b>, which is the bar this
    /// class sets for itself — a stub that answers something the real server never would is worse
    /// than no stub. Every read here is a network round trip in the deployed app and any two of
    /// them can land out of order; without this, that is unreachable in a test, because the fake
    /// answers synchronously and closes the window the fault lives in.</para>
    ///
    /// <para>Null is the ordinary case and every other test is unaffected.</para>
    /// </summary>
    public Func<string, Task>? BeforeAnsweringCharacter { get; set; }

    /// <summary>
    /// Held open before a character is <em>written</em>, the other half of
    /// <see cref="BeforeAnsweringCharacter"/>.
    ///
    /// <para><b>A write still in flight is a state the real app is in constantly</b>, which is
    /// the bar this class sets for itself: the ordinary autosave is fire-and-forget over HTTP and
    /// nobody awaits it, so every edit is followed by a window in which the server still holds
    /// the previous version. Without this the fake stores synchronously and closes that window,
    /// and "the stored copy can lag the sheet on screen" is unreachable in a test — which is
    /// exactly the fault the campaigns page shipped inside a fix.</para>
    /// </summary>
    public Func<string, Task>? BeforeStoringCharacter { get; set; }

    private async Task<HttpResponseMessage> Character(HttpRequestMessage request, string id)
    {
        if (request.Method == HttpMethod.Get && BeforeAnsweringCharacter is { } gate)
            await gate(id);

        if (request.Method == HttpMethod.Put && BeforeStoringCharacter is { } writing)
            await writing(id);

        return await CharacterAnswer(request, id);
    }

    private Task<HttpResponseMessage> CharacterAnswer(HttpRequestMessage request, string id)
    {
        // Scoped to whoever is asking, like the real server's `WHERE user_id = ? AND id = ?`. A
        // stub that answered from one slot could not tell a working ownership check from a missing
        // one — which it could not, once, and a fix audit found it.
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);

        var key = (who.Key, id);

        if (request.Method == HttpMethod.Put)
        {
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();

            // A character this account handed to a campaign as a nemesis is not theirs to save
            // back, which is the real server's 410 — ahead of the cap, as its statement is.
            if (_memberships.Values.Any(m => m.HandedOver
                    && m.PlayerAccount == who.Key && m.CharacterId == id))
            {
                return Json(
                    """{"error":"That character was given to a campaign as a nemesis, so it can no longer be saved here."}""",
                    HttpStatusCode.Gone);
            }

            // The cap, enforced the way the real server enforces it: replacing an existing
            // character is always allowed however full the account is.
            if (!_characters.ContainsKey(key) && _characters.Count(e => e.Key.Account == who.Key) >= Limit)
            {
                return Json($$"""{"error":"This account already holds {{Limit}} characters.","limit":{{Limit}}}""",
                    HttpStatusCode.Conflict);
            }

            // Read as text and kept as text, because that is what the real server does: it stores
            // bytes it never parses, and what round-trips is exactly what was written. The label
            // travels beside it for the same reason — the server cannot read a name out of a
            // payload it refuses to look inside.
            using var sent = JsonDocument.Parse(body);
            var payload = sent.RootElement.GetProperty("payload").GetString() ?? "";
            var label = sent.RootElement.TryGetProperty("label", out var l)
                ? l.GetString() ?? "Unnamed character"
                : "Unnamed character";

            // Everything beside the payload, kept exactly as it arrived and echoed back by the
            // list — the whole of what the real server does with these four.
            _characters[key] = new Stored(
                label, payload, ++_clock,
                SentString(sent.RootElement, "campaignId"),
                SentString(sent.RootElement, "kind"),
                SentString(sent.RootElement, "tierId"),
                SentNumber(sent.RootElement, "spent"),
                SentString(sent.RootElement, "variantOf"),
                SentString(sent.RootElement, "variantKind"));

            return Status(HttpStatusCode.NoContent);
        }

        if (request.Method == HttpMethod.Delete)
        {
            // 204 whether or not it was there — deleting something already gone is not a failure.
            _characters.Remove(key);
            return Status(HttpStatusCode.NoContent);
        }

        return _characters.TryGetValue(key, out var stored)
            ? Json(stored.Payload)
            : Status(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// Who may have an account, or the refusal.
    ///
    /// <para>401 for nobody signed in and 404 for an account that may not manage the list — the
    /// two the real server gives, and they are different questions. The second is deliberately
    /// the same answer an unrouted address gets, so that an ordinary account cannot learn the
    /// page exists.</para>
    /// </summary>
    private Task<HttpResponseMessage> InvitationList(HttpRequestMessage request)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (!ManagesInvitations) return Status(HttpStatusCode.NotFound);

        if (request.Method == HttpMethod.Post)
        {
            if (RefuseInvitationChanges) return Status(HttpStatusCode.BadRequest);

            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var sent = JsonDocument.Parse(body);

            var email = sent.RootElement.GetProperty("email").GetString() ?? "";
            var grants = sent.RootElement.TryGetProperty("grantsAdmin", out var g) && g.GetBoolean();

            var already = Invited.Any(i => i.Email == email);
            if (!already)
            {
                Invited.Add(($"i_{Invited.Count:D22}", email, grants, false, true));
            }

            var mailed = !already && InvitationMailSucceeds;

            return Json($$"""{"alreadyAllowed":{{Lower(already)}},"mailed":{{Lower(mailed)}}}""");
        }

        var rows = Invited.Select(i => $$"""
            {"id":{{(i.Id is null ? "null" : Quote(i.Id))}},"email":{{Quote(i.Email)}},
             "grantsAdmin":{{Lower(i.GrantsAdmin)}},"hasSignedIn":{{Lower(i.HasSignedIn)}},
             "createdAt":0,"removable":{{Lower(i.Removable)}}}
            """);

        return Json($$"""{"you":{{Quote(You)}},"invitations":[{{string.Join(",", rows)}}]}""");
    }

    /// <summary>Withdraw one, unless this stub has been told to refuse.</summary>
    private Task<HttpResponseMessage> Invitation(HttpRequestMessage request, string id)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (!ManagesInvitations) return Status(HttpStatusCode.NotFound);
        if (request.Method != HttpMethod.Delete) return Status(HttpStatusCode.MethodNotAllowed);
        if (RefuseInvitationChanges) return Status(HttpStatusCode.Conflict);

        Invited.RemoveAll(i => i.Id == id);

        return Status(HttpStatusCode.NoContent);
    }

    /// <summary>The recorded failures, or the refusal — gated exactly as <see cref="Invitation"/>.</summary>
    private Task<HttpResponseMessage> ErrorLogList()
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (!ManagesInvitations) return Status(HttpStatusCode.NotFound);

        var rows = ErrorLogRows.Select(r => $$"""
            {"category":{{Quote(r.Category)}},"route":{{Quote(r.Route)}},"kind":{{Quote(r.Kind)}},
             "detail":{{(r.Detail is null ? "null" : Quote(r.Detail))}},
             "occurrences":{{r.Occurrences}},"firstAt":{{r.FirstAt}},"lastAt":{{r.LastAt}},
             "reference":{{Quote(r.Reference)}}}
            """);

        return Json($$"""{"rows":[{{string.Join(",", rows)}}]}""");
    }

    // ── The players in the signed-in account's own campaigns ─────────────────────────────
    //
    // **Gated by `ManagesInvitations` like the two above, because the real server gates all three
    // from the identical `invitations.isAdministrator` check.** What the real server *decides* —
    // that the list is scoped to `campaign_members`, that the caller is not in it, that an address
    // outside the scope answers byte-identically to one nobody has used — is tested against the
    // real code in `tests/worker/admin-accounts.test.mjs` against real SQLite. What is tested here
    // is the other half: what the panel does with 200, 400, 404 and nothing at all.
    //
    // **So the scope is a list a test fills rather than a join reimplemented here.** A second
    // implementation of the scoping in this class would be a second thing to keep in step, and a
    // test passing against it would say nothing about the server.

    /// <summary>
    /// The players this account may see, as the accounts endpoint reports them.
    ///
    /// <para>A list rather than a canned body, so a test can set a cap and assert the row redraws.
    /// Each entry is exactly the shape the server sends; the contract between the two is pinned by
    /// <c>AccountsContractTests</c> and not by this.</para>
    /// </summary>
    public List<(string Email, string? DisplayName, int CharacterCount, int CharacterLimit)>
        Players { get; } = [];

    /// <summary>
    /// What each of those players holds, keyed by address. An address with no entry holds nothing,
    /// which is an ordinary state and not a refusal.
    /// </summary>
    public Dictionary<string, List<(string Id, string Label, long UpdatedAt, string? Kind,
        string? TierId, int? Spent)>> Held { get; } = new(StringComparer.Ordinal);

    /// <summary>Set to have every cap change refused the way a number out of range is: 400.</summary>
    public bool RefuseCapChanges { get; set; }

    /// <summary>Set to have every cap change answer the 404 an out-of-scope address gets.</summary>
    public bool CapAccountIsGone { get; set; }

    /// <summary>
    /// Set to have a cap change answer a status this client does not model — a 409.
    ///
    /// <para><b>A knob rather than <see cref="Unreachable"/>, and the difference is the whole
    /// test it makes possible.</b> Taking the server away refuses the page's own gate too, so the
    /// panel is not drawn at all and its refusal is unreachable. A server that answers *something*
    /// this client has no branch for is the state where a sentence has to be said, and it is a
    /// real one: the real server can answer 405, and something in front of it can answer anything
    /// at all.</para>
    /// </summary>
    public bool CapChangeBreaks { get; set; }

    /// <summary>Set to have a player's sheets refuse, the shape of a membership ended mid-read.</summary>
    public bool HeldCharactersUnavailable { get; set; }

    /// <summary>
    /// Set to have the list of players answer a status this client does not model — a 500.
    ///
    /// <para><b>The mirror of <see cref="HeldCharactersUnavailable"/>, and it exists because the
    /// panel could not be driven into the state it was getting wrong.</b> Storage failing under
    /// the list is not a decision about the reader, and the panel drew it as *"Nobody is in one
    /// of your campaigns yet."* — a GM told their games are empty on the strength of a request
    /// that failed. A knob rather than <see cref="Unreachable"/> for the reason
    /// <see cref="CapChangeBreaks"/> gives: taking the server away refuses the page's own gate
    /// too, so the panel is never drawn and its sentence is unreachable.</para>
    /// </summary>
    public bool ManagedAccountsUnavailable { get; set; }

    /// <summary>
    /// Set to have the GM's inbox answer a status this client does not model — a 500.
    ///
    /// <para><b>The same shape as <see cref="ManagedAccountsUnavailable"/> and it exists for the
    /// same fault one screen over.</b> A failed inbox is what the campaign page cannot tell from
    /// a game nobody has joined, and the shared-objects panel was drawing it as a game that owns
    /// nothing — over a payload it had already read the objects out of. A knob rather than
    /// <see cref="Unreachable"/>, because taking the server away refuses the campaign read too
    /// and the panel is then not drawn at all.</para>
    /// </summary>
    public bool InboxUnavailable { get; set; }

    /// <summary>
    /// Answers held until a test lets them go, keyed by the address whose sheets were asked for.
    ///
    /// <para><b>The only way to have two requests in flight at once</b>, which is the state the
    /// disclosure was getting wrong: everything else here answers before the click returns, so
    /// there is no window in which a second row can be opened. Complete the source and that
    /// address's answer is handed over as it always would have been.</para>
    /// </summary>
    public Dictionary<string, TaskCompletionSource> HoldSheets { get; } =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Every held answer that has since been let go, in the order they were handed over.
    ///
    /// <para><b>The positive control for a test about a stale answer being dropped.</b> That test
    /// is an absence, and an absence over a response that never came back at all is satisfied for
    /// free — which is the single most common way a check in this repository has been wrong.</para>
    /// </summary>
    public List<string> Released { get; } = [];

    private Task<HttpResponseMessage> ManagedAccountList()
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (!ManagesInvitations) return Status(HttpStatusCode.NotFound);
        if (ManagedAccountsUnavailable) return Status(HttpStatusCode.InternalServerError);

        return Json($$"""{"accounts":[{{string.Join(",", Players.Select(Row))}}]}""");
    }

    /// <summary>An answer that does not arrive until the gate opens. See <see cref="HoldSheets"/>.</summary>
    private async Task<HttpResponseMessage> WhenReleased(
        string email, TaskCompletionSource gate, Task<HttpResponseMessage> answer)
    {
        await gate.Task;

        var response = await answer;
        Released.Add(email);

        return response;
    }

    private static string Row(
        (string Email, string? DisplayName, int CharacterCount, int CharacterLimit) player) =>
        $$"""
        {"email":{{Quote(player.Email)}},"displayName":{{Quote(player.DisplayName)}},
         "characterCount":{{player.CharacterCount}},"characterLimit":{{player.CharacterLimit}}}
        """;

    /// <summary>
    /// One player's cap or one player's sheets, keyed by the address in the path.
    ///
    /// <para>The address arrives percent-encoded, exactly as the real server receives it, so a
    /// client that forgot to escape it would miss here as it would there.</para>
    /// </summary>
    private Task<HttpResponseMessage> ManagedAccount(HttpRequestMessage request, string rest)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (!ManagesInvitations) return Status(HttpStatusCode.NotFound);

        var slash = rest.IndexOf('/', StringComparison.Ordinal);
        if (slash < 0) return Status(HttpStatusCode.NotFound);

        var email = Uri.UnescapeDataString(rest[..slash]);
        var tail = rest[(slash + 1)..];

        if (tail == "character-limit")
        {
            if (request.Method != HttpMethod.Put) return Status(HttpStatusCode.MethodNotAllowed);
            if (RefuseCapChanges) return Status(HttpStatusCode.BadRequest);
            if (CapAccountIsGone) return Status(HttpStatusCode.NotFound);
            if (CapChangeBreaks) return Status(HttpStatusCode.Conflict);

            var at = Players.FindIndex(p => p.Email == email);
            if (at < 0) return Status(HttpStatusCode.NotFound);

            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var sent = JsonDocument.Parse(body);

            if (!sent.RootElement.TryGetProperty("characterLimit", out var wanted)
                || wanted.ValueKind != JsonValueKind.Number)
            {
                return Status(HttpStatusCode.BadRequest);
            }

            Players[at] = Players[at] with { CharacterLimit = wanted.GetInt32() };

            return Json($$"""{"account":{{Row(Players[at])}}}""");
        }

        if (tail != "characters") return Status(HttpStatusCode.NotFound);
        if (request.Method != HttpMethod.Get) return Status(HttpStatusCode.MethodNotAllowed);
        if (HeldCharactersUnavailable) return Status(HttpStatusCode.NotFound);
        if (!Players.Exists(p => p.Email == email)) return Status(HttpStatusCode.NotFound);

        var sheets = Held.TryGetValue(email, out var theirs) ? theirs : [];

        // **No payload, exactly as the real server sends none.** A fake that answered one would
        // make "this panel never shows a character" a claim no test could check.
        var rows = sheets.Select(s => $$"""
            {"id":{{Quote(s.Id)}},"label":{{Quote(s.Label)}},"updatedAt":{{s.UpdatedAt}},
             "kind":{{Quote(s.Kind)}},"tierId":{{Quote(s.TierId)}},
             "spent":{{s.Spent?.ToString(CultureInfo.InvariantCulture) ?? "null"}}}
            """);

        var answer = Json($$"""{"email":{{Quote(email)}},"characters":[{{string.Join(",", rows)}}]}""");

        return HoldSheets.TryGetValue(email, out var gate)
            ? WhenReleased(email, gate, answer)
            : answer;
    }

    /// <summary>
    /// The bundle, or the two refusals the real server gives — 401 for nobody signed in, and
    /// whatever <see cref="TranscriptsUnavailable"/> asks for otherwise.
    /// </summary>
    private Task<HttpResponseMessage> Transcripts()
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);
        if (TranscriptsUnavailable) return Status(HttpStatusCode.NotFound);

        return Json(TranscriptsBundle ?? "{}");
    }

    private static string Lower(bool value) => value ? "true" : "false";

    /// <summary>A quoted string, or the literal <c>null</c> — what the real server answers for a
    /// column that has none.</summary>
    private static string Quote(string? text) => text is null ? "null" : JsonSerializer.Serialize(text);

    /// <summary>One optional string out of a sent body. Absent, null and not-a-string are all
    /// "nothing sent", which is what the server's own normalisers make of them.</summary>
    private static string? SentString(JsonElement body, string name) =>
        body.TryGetProperty(name, out var found) && found.ValueKind == JsonValueKind.String
            ? found.GetString()
            : null;

    /// <summary>One optional whole number out of a sent body, on the same terms as
    /// <see cref="SentString"/>.</summary>
    private static int? SentNumber(JsonElement body, string name) =>
        body.TryGetProperty(name, out var found) && found.ValueKind == JsonValueKind.Number
            ? found.GetInt32()
            : null;

    // ── Campaigns, and the approval slot beside them ─────────────────────────────────────
    //
    // **The same bar the rest of this class is held to: a stub that answers something the real
    // server never would is worse than no stub.** So a campaign is keyed by account, a join code
    // is minted per campaign and looked up across accounts (which is what a join code *is*), and
    // a decision carries a version that is compared — because the compare-and-swap is a
    // behaviour the browser has to hold up against, not a status code to be canned.
    //
    // What the real server *does* — the SQL scoping, the unique index on the code, the rate limit
    // — is tested against the real code in tests/worker/memberships.test.mjs against real SQLite.
    // What is tested here is the other half: how the browser behaves when it is told 409, or 404,
    // or nothing at all.

    /// <summary>One stored campaign: the label, the opaque payload, and the code to join it.</summary>
    private sealed record StoredCampaignRow(string Label, string Payload, string Code, long UpdatedAt);

    private readonly Dictionary<(string Account, string Id), StoredCampaignRow> _campaigns = [];

    /// <summary>
    /// One membership: which campaign, whose character, and the two payload slots.
    ///
    /// <para><b>Both accounts are on the row</b>, exactly as they are in the real table, so a test
    /// about one account not reaching another's row is testing scoping rather than an absent
    /// feature.</para>
    /// </summary>
    private sealed record MembershipRow(
        string CampaignId, string GmAccount, string PlayerAccount, string CharacterId,
        string Label, string? Approved, long? ApprovedAt, string? Pending, long? PendingAt,
        int PendingVersion, string? Decision = null, string? PendingKind = null,
        bool HandedOver = false, string? NemesisOf = null);

    private readonly Dictionary<string, MembershipRow> _memberships = [];

    /// <summary>How many Villains have been handed over, for the ids their GM copies take.</summary>
    private int _handovers;

    /// <summary>
    /// Whether the campaign this membership belongs to is still there, which is the real
    /// server's <c>EXISTS (SELECT 1 FROM campaigns c WHERE c.user_id = gm_user_id AND c.id =
    /// campaign_id)</c> — and the <c>AND c.id</c> half matters: a GM who runs two games and
    /// deletes one must lose that one's half and keep the other's.
    /// </summary>
    private bool StillThere(MembershipRow row) =>
        _campaigns.ContainsKey((row.GmAccount, row.CampaignId));

    /// <summary>
    /// Set to have the join endpoint refuse the way a rate limit does, so the browser's own
    /// sentence for that refusal is reachable in a test.
    /// </summary>
    public bool JoinIsRateLimited { get; set; }

    /// <summary>
    /// A word to answer in every list row's <c>decision</c>, in place of the row's own.
    ///
    /// <para><b>A seam, because the state it reaches cannot be provoked through the endpoints.</b>
    /// The server writes only the two words it knows, so a third — one a later version could
    /// spell — is unreachable by approving or rejecting anything. The browser must read an unknown
    /// word as no decision rather than as a rejection, and without this that rule is a claim.</para>
    /// </summary>
    public string? DecisionOnTheWire { get; set; }

    // A `BeforeDeciding` seam lived here — a hook fired between a decision arriving and being
    // answered, so a test could let a resubmission land in between. **It is gone because it does
    // not discriminate**, which a mutation established: the fault it was meant to catch (a page
    // reading the *current* version rather than the one it drew) does its extra read before such a
    // seam could fire, so the test passed against the broken page. The real race is between the
    // diff being drawn and the button being pressed, and a test can drive that with no seam at
    // all — see `CampaignApprovalTests`. A seam nothing races reads as a guarantee and is not one.

    /// <summary>
    /// Put a campaign on the server directly, and hand back its join code.
    ///
    /// <para>Convenience for the many tests that need a campaign to exist without driving the
    /// screen that makes one. It goes through the same dictionary the routes use, so nothing can
    /// be set up here that a real request could not produce.</para>
    /// </summary>
    public string Campaign(string id, string label, string payload)
    {
        if (SignedIn is not { } who)
        {
            throw new InvalidOperationException(
                "Nobody is signed in, so there is no account to hold a campaign. Set SignedIn "
                + "first — the real server has no anonymous campaign either.");
        }

        var code = NextCode();
        _campaigns[(who.Key, id)] = new StoredCampaignRow(label, payload, code, ++_clock);

        return code;
    }

    /// <summary>
    /// A join code, in the form the real server puts on the wire — <b>ten symbols and no hyphen</b>.
    ///
    /// <para><b>This minted a hyphenated eleven characters, and the server never sends one.</b>
    /// `normaliseJoinCode` takes the punctuation out on the way in, so what is stored and what
    /// both `/api/campaigns` and `/api/campaigns/{id}/code` answer is the bare ten — the hyphen is
    /// presentation, put back by `SavedCampaignSummary.Spoken` where a reader is. A fake sending a
    /// shape the server does not is a suite that cannot see the drift it exists to catch.</para>
    ///
    /// <para>Sequential rather than random for the reason the clock is a counter: a test asserting
    /// on a code has to be able to predict it, and two codes minted in one test must differ.</para>
    /// </summary>
    private string NextCode()
    {
        var n = ++_codes;

        return $"AAAA{n % 10}BBBB{n % 10}";
    }

    private int _codes;

    /// <summary>What a campaign's own list row looks like — the shape the client binds.</summary>
    private Task<HttpResponseMessage> CampaignList()
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);

        var mine = _campaigns
            .Where(e => e.Key.Account == who.Key)
            .OrderByDescending(e => e.Value.UpdatedAt)
            .Select(e => $$"""
                {"id":{{Quote(e.Key.Id)}},"label":{{Quote(e.Value.Label)}},
                 "updatedAt":{{e.Value.UpdatedAt}},"joinCode":{{Quote(e.Value.Code)}}}
                """);

        return Json($$"""{"campaigns":[{{string.Join(",", mine)}}]}""");
    }

    private Task<HttpResponseMessage> Campaign(HttpRequestMessage request, string rest)
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);

        var slash = rest.IndexOf('/', StringComparison.Ordinal);
        var id = slash < 0 ? rest : rest[..slash];
        var tail = slash < 0 ? "" : rest[(slash + 1)..];
        var key = (who.Key, id);

        if (tail == "code")
        {
            if (request.Method != HttpMethod.Post) return Status(HttpStatusCode.MethodNotAllowed);
            if (!_campaigns.TryGetValue(key, out var rotating)) return Status(HttpStatusCode.NotFound);

            var fresh = NextCode();
            _campaigns[key] = rotating with { Code = fresh };

            return Json($$"""{"joinCode":{{Quote(fresh)}}}""");
        }

        if (tail.Length > 0) return Status(HttpStatusCode.NotFound);

        if (request.Method == HttpMethod.Put)
        {
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var sent = JsonDocument.Parse(body);

            var payload = sent.RootElement.GetProperty("payload").GetString() ?? "";
            var label = sent.RootElement.TryGetProperty("label", out var l)
                ? l.GetString() ?? "Unnamed campaign"
                : "Unnamed campaign";

            // The code is minted on the first write and kept afterwards, which is what the real
            // statement's COALESCE does — a stub that rotated it on every save would make a test
            // about not locking players out pass for the wrong reason.
            var code = _campaigns.TryGetValue(key, out var already) ? already.Code : NextCode();

            _campaigns[key] = new StoredCampaignRow(label, payload, code, ++_clock);

            return Status(HttpStatusCode.NoContent);
        }

        if (request.Method == HttpMethod.Delete)
        {
            _campaigns.Remove(key);
            return Status(HttpStatusCode.NoContent);
        }

        return _campaigns.TryGetValue(key, out var stored)
            ? Json(stored.Payload)
            : Status(HttpStatusCode.NotFound);
    }

    /// <summary>The caller's own memberships — the player's half. No payload, like the real one.</summary>
    private Task<HttpResponseMessage> MembershipList()
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);

        return Json($$"""
            {"memberships":[{{string.Join(",", _memberships
                .Where(m => m.Value.PlayerAccount == who.Key)
                .Select(m => Row(m.Key, m.Value, forGm: false)))}}]}
            """);
    }

    /// <summary>Every membership of every campaign the caller runs — the GM's half.</summary>
    private Task<HttpResponseMessage> MembershipInbox()
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);
        if (InboxUnavailable) return Status(HttpStatusCode.InternalServerError);

        return Json($$"""
            {"memberships":[{{string.Join(",", _memberships
                .Where(m => m.Value.GmAccount == who.Key && StillThere(m.Value))
                .Select(m => Row(m.Key, m.Value, forGm: true)))}}]}
            """);
    }

    /// <summary>
    /// One list row. <c>characterId</c> is withheld from the GM exactly as the real server
    /// withholds it — a stub that sent it would make a test about that impossible to write.
    ///
    /// <para><b><c>playerKey</c> is on the GM's row alone</b>, exactly as the real server's
    /// invariant requires: never on the player's own list. This stub does not hash anything — it
    /// has no secret to hash under — but it is stable per (campaign, player) and distinct across
    /// either changing, which is the whole of what a test here needs from it. A real deployment's
    /// key is opaque; this one is legible on purpose, so a failing assertion is readable.</para>
    /// </summary>
    private string Row(string id, MembershipRow row, bool forGm) => $$"""
        {"id":{{Quote(id)}},"campaignId":{{Quote(row.CampaignId)}},
         "characterId":{{(forGm ? "null" : Quote(row.CharacterId))}},
         "label":{{Quote(row.Label)}},
         "hasApproved":{{Lower(row.Approved is not null)}},
         "approvedAt":{{row.ApprovedAt?.ToString(CultureInfo.InvariantCulture) ?? "null"}},
         "hasPending":{{Lower(row.Pending is not null)}},
         "pendingAt":{{row.PendingAt?.ToString(CultureInfo.InvariantCulture) ?? "null"}},
         "pendingVersion":{{row.PendingVersion}},
         "decision":{{((DecisionOnTheWire ?? row.Decision) is not { } word ? "null" : Quote(word))}},
         "handedOver":{{Lower(row.HandedOver)}},
         "nemesisOf":{{(row.NemesisOf is { } key ? Quote(key) : "null")}},
         "gmsOwn":{{Lower(row.GmAccount == row.PlayerAccount)}},
         {{(forGm
             ? $"\"pendingKind\":{(row.Pending is not null && row.PendingKind is { } kind ? Quote(kind) : "null")},"
               + $"\"ownKind\":{(row.GmAccount == row.PlayerAccount && row.PendingKind is { } own ? Quote(own) : "null")},"
             : $"\"givenTo\":{(row.HandedOver && _campaigns.TryGetValue((row.GmAccount, row.CampaignId), out var game) ? Quote(game.Label) : "null")},")}}
         "playerKey":{{(forGm ? Quote($"pk_{row.CampaignId}:{row.PlayerAccount}") : "null")}}}
        """;

    /// <summary>Redeem a join code, or refuse the four ways the real server refuses.</summary>
    private Task<HttpResponseMessage> MembershipJoin(HttpRequestMessage request)
    {
        if (SignedIn is not { } who) return Status(HttpStatusCode.Unauthorized);
        if (JoinIsRateLimited) return Status(HttpStatusCode.TooManyRequests);

        var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
        using var sent = JsonDocument.Parse(body);

        var code = Normalised(sent.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null);
        if (code is null) return Status(HttpStatusCode.BadRequest);

        var characterId = sent.RootElement.TryGetProperty("characterId", out var ch)
            ? ch.GetString() ?? "" : "";
        if (!System.Text.RegularExpressions.Regex.IsMatch(characterId, "^c_[A-Za-z0-9_-]{22}$"))
        {
            return Status(HttpStatusCode.BadRequest);
        }

        var label = sent.RootElement.TryGetProperty("label", out var l)
            ? l.GetString() ?? "Unnamed character" : "Unnamed character";

        // **Across accounts, which is what a join code is for**, and the one lookup in this class
        // that is not scoped to the caller. It answers the campaign and nothing about its owner.
        var found = _campaigns.FirstOrDefault(e => Normalised(e.Value.Code) == code);
        if (found.Value is null) return Status(HttpStatusCode.NotFound);

        var already = _memberships.FirstOrDefault(m =>
            m.Value.CampaignId == found.Key.Id
            && m.Value.PlayerAccount == who.Key
            && m.Value.CharacterId == characterId);

        var id = already.Key ?? $"m_{_memberships.Count:D22}";

        _memberships[id] = already.Value is { } existing
            ? existing with { Label = label }
            : new MembershipRow(found.Key.Id, found.Key.Account, who.Key, characterId,
                label, null, null, null, null, 0);

        return Json($$"""
            {"id":{{Quote(id)}},"campaignId":{{Quote(found.Key.Id)}},
             "label":{{Quote(found.Value.Label)}},"payload":{{Quote(found.Value.Payload)}},
             "pendingVersion":{{_memberships[id].PendingVersion}}}
            """);
    }

    /// <summary>A code as the real server stores and compares one: upper case, no punctuation.</summary>
    private static string? Normalised(string? code)
    {
        if (code is null) return null;

        var symbols = new string([.. code.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)]);

        return symbols.Length == 10 ? symbols : null;
    }

    private async Task<HttpResponseMessage> Membership(HttpRequestMessage request, string rest)
    {
        if (SignedIn is not { } who) return await Status(HttpStatusCode.Unauthorized);

        var slash = rest.IndexOf('/', StringComparison.Ordinal);
        var id = slash < 0 ? rest : rest[..slash];
        var tail = slash < 0 ? "" : rest[(slash + 1)..];

        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^m_[A-Za-z0-9_-]{22}$"))
        {
            return await Status(HttpStatusCode.BadRequest);
        }

        // ── Ending a membership, ahead of the two 404s below ────────────────────────────
        //
        // **Before them because the real server answers differently on both.** `DELETE` is two
        // statements, each scoped to its own owner column, and then a probe on the miss: a row
        // this account cannot name answers 204 like an already-deleted one, and a GM whose game
        // is gone answers 409 rather than the 404 a read of the same address gets. A fake that
        // fell into the read's gates here would be more restrictive than the server, which is the
        // same class of fault as being more permissive — it makes a reachable state untestable.
        if (tail.Length == 0 && request.Method == HttpMethod.Delete)
        {
            if (!_memberships.TryGetValue(id, out var ending))
            {
                return await Status(HttpStatusCode.NoContent);
            }

            var isPlayers = ending.PlayerAccount == who.Key;
            var isTheirGame = ending.GmAccount == who.Key;

            // The player's half is a bare column and the GM's carries the campaign check, exactly
            // as `leaveCampaign` and `removeMember` are written.
            if (isPlayers || (isTheirGame && StillThere(ending)))
            {
                _memberships.Remove(id);

                return await Status(HttpStatusCode.NoContent);
            }

            if (isTheirGame)
            {
                return await Json(
                    """{"error":"That campaign is no longer here."}""",
                    HttpStatusCode.Conflict);
            }

            // Somebody else's row. Nothing ended, and the answer says nothing about that.
            return await Status(HttpStatusCode.NoContent);
        }

        // Scoped to whoever is asking, both ways round. **Not `(gm_user_id = ? OR
        // player_user_id = ?)`**, which is what this said and what `docs/CHARACTERS-API.md`
        // said: the GM's half also requires the campaign to still exist, and the player's
        // deliberately does not. A third account matches neither.
        if (!_memberships.TryGetValue(id, out var row)
            || (row.GmAccount != who.Key && row.PlayerAccount != who.Key))
        {
            return await Status(HttpStatusCode.NotFound);
        }

        var isGm = row.GmAccount == who.Key;

        // A GM who deleted the game reaches nothing of it — no read, no decision — while the
        // player keeps their row and is told why. A fake that answered anyway made every screen's
        // handling of a deleted campaign untestable, which is how the wrong sentence below it
        // survived: the approval page called a stale snapshot "nothing waiting".
        if (isGm && !StillThere(row)) return await Status(HttpStatusCode.NotFound);

        if (tail == "submission")
        {
            if (request.Method != HttpMethod.Put) return await Status(HttpStatusCode.MethodNotAllowed);
            if (row.PlayerAccount != who.Key) return await Status(HttpStatusCode.NotFound);

            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var sent = JsonDocument.Parse(body);

            var payload = sent.RootElement.TryGetProperty("payload", out var p) ? p.GetString() : null;
            if (payload is null) return await Status(HttpStatusCode.BadRequest);

            if (!StillThere(row))
            {
                return await Json(
                    """{"error":"That campaign is no longer here."}"""[..],
                    HttpStatusCode.Conflict);
            }

            if (row.HandedOver)
            {
                return await Json(
                    """{"error":"That Villain belongs to the campaign now, so nothing more can be sent."}""",
                    HttpStatusCode.Conflict);
            }

            var label = sent.RootElement.TryGetProperty("label", out var l)
                ? l.GetString() ?? row.Label : row.Label;

            var kind = SentString(sent.RootElement, "kind");

            // The GM's own character in their own game goes straight in, as `applyOwnSnapshot`
            // does: the campaign's copy at once, no key, nothing waiting, nothing handed over.
            if (row.GmAccount == row.PlayerAccount)
            {
                _memberships[id] = row with
                {
                    Label = label, Approved = payload, ApprovedAt = ++_clock,
                    Pending = null, PendingAt = null, PendingKind = kind, NemesisOf = null,
                    Decision = "approved", PendingVersion = row.PendingVersion + 1,
                };

                return await Json($$"""{"version":{{_memberships[id].PendingVersion}}}""");
            }

            // The key, as the real server takes it: a Villain needs one of the sender's own Heroes
            // in the same game, and a Hero's snapshot stores none whatever was sent.
            var heroId = SentString(sent.RootElement, "nemesisOf");
            if (kind == "villain")
            {
                if (heroId is null)
                {
                    return await Json(
                        """{"error":"A Villain is sent as the nemesis of one of your Heroes in this game. Name the Hero."}""",
                        HttpStatusCode.BadRequest);
                }

                if (!_memberships.TryGetValue(heroId, out var hero) || heroId == id || hero.HandedOver
                    || hero.PlayerAccount != row.PlayerAccount || hero.GmAccount != row.GmAccount
                    || hero.CampaignId != row.CampaignId)
                {
                    return await Json("""{"error":"That Hero is not one of yours in this game."}""",
                        HttpStatusCode.BadRequest);
                }
            }

            _memberships[id] = row with
            {
                Label = label,
                Pending = payload,
                NemesisOf = kind == "villain" ? heroId : null,
                PendingKind = kind,
                PendingAt = ++_clock,
                PendingVersion = row.PendingVersion + 1,
            };

            return await Json($$"""{"version":{{_memberships[id].PendingVersion}}}""");
        }

        // The GM re-keys a nemesis of theirs: handed over, and to a non-nemesis row in the game.
        if (tail == "nemesis-of")
        {
            if (request.Method != HttpMethod.Put) return await Status(HttpStatusCode.MethodNotAllowed);
            if (!isGm || !row.HandedOver) return await Status(HttpStatusCode.NotFound);

            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var sent = JsonDocument.Parse(body);
            var heroId = SentString(sent.RootElement, "nemesisOf");

            if (heroId is null || heroId == id || !_memberships.TryGetValue(heroId, out var hero)
                || hero.HandedOver || hero.GmAccount != row.GmAccount || hero.CampaignId != row.CampaignId)
            {
                return await Status(HttpStatusCode.Conflict);
            }

            _memberships[id] = row with { NemesisOf = heroId };
            return await Status(HttpStatusCode.NoContent);
        }

        if (tail is "approve" or "reject")
        {
            if (request.Method != HttpMethod.Post) return await Status(HttpStatusCode.MethodNotAllowed);
            if (!isGm) return await Status(HttpStatusCode.NotFound);

            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            using var sent = JsonDocument.Parse(body);

            if (!sent.RootElement.TryGetProperty("version", out var v)
                || v.ValueKind != JsonValueKind.Number)
            {
                return await Status(HttpStatusCode.BadRequest);
            }

            var version = v.GetInt32();

            row = _memberships[id];

            if (row.Pending is null)
            {
                return await Json($$"""
                    {"error":"There is nothing waiting for a decision here.",
                     "pendingVersion":{{row.PendingVersion}},"pending":null}
                    """, HttpStatusCode.Conflict);
            }

            if (row.PendingVersion != version)
            {
                return await Json($$"""
                    {"error":"This changed while you were looking at it.",
                     "pendingVersion":{{row.PendingVersion}},"pending":{{Quote(row.Pending)}}}
                    """, HttpStatusCode.Conflict);
            }

            // **Approving a Villain hands it to the GM**, inside the GM's cap, the way
            // `approveSubmission`'s batch does: the GM's copy under a fresh id, the player's row
            // gone, the membership marked. A full account refuses the whole approval with the
            // limit attached, and nothing moves.
            if (tail == "approve" && row.PendingKind == "villain" && row.GmAccount != row.PlayerAccount)
            {
                var held = _characters.Count(e => e.Key.Account == who.Key
                    && !(e.Key.Account == row.PlayerAccount && e.Key.Id == row.CharacterId));

                if (held >= Limit)
                {
                    return await Json($$"""
                        {"error":"Not approved: your account is full.",
                         "pendingVersion":{{row.PendingVersion}},"pending":{{Quote(row.Pending)}},
                         "limit":{{Limit}}}
                        """, HttpStatusCode.Conflict);
                }

                var taken = $"c_handed{++_handovers:D16}";
                _characters[(who.Key, taken)] = new Stored(
                    row.Label, row.Pending, ++_clock, row.CampaignId, "villain", null, null, null, null);
                _characters.Remove((row.PlayerAccount, row.CharacterId));

                _memberships[id] = row with
                {
                    Approved = row.Pending, ApprovedAt = ++_clock,
                    Pending = null, PendingAt = null, Decision = "approved", HandedOver = true,
                };

                return await Status(HttpStatusCode.NoContent);
            }

            // **Both arms write `decision`, which is the point of it.** A fake that recorded it
            // only on the approve path would leave a rejection looking exactly as it did before
            // `0007` — and the whole defect that migration exists for is a rejection being
            // indistinguishable from an approval of an earlier snapshot.
            _memberships[id] = tail == "approve"
                ? row with
                {
                    Approved = row.Pending, ApprovedAt = ++_clock,
                    Pending = null, PendingAt = null, Decision = "approved",
                }
                : row with { Pending = null, PendingAt = null, Decision = "rejected" };

            return await Status(HttpStatusCode.NoContent);
        }

        // **The live table, and it is the player's alone.** The real route is scoped by
        // `player_user_id` with no GM arm — a GM reads their own campaign at its own address — so a
        // fake that answered the GM here would make the one thing this route is careful about
        // untestable. A campaign the GM has deleted matches nothing and answers the same 404.
        if (tail == "table")
        {
            if (request.Method != HttpMethod.Get) return await Status(HttpStatusCode.MethodNotAllowed);
            if (isGm) return await Status(HttpStatusCode.NotFound);
            if (!_campaigns.TryGetValue((row.GmAccount, row.CampaignId), out var live))
            {
                return await Status(HttpStatusCode.NotFound);
            }

            // Two keys, exactly what the server sends. A fake answering a label or an account id
            // here would let the browser bind something the real server does not have.
            return await Json($$"""
                {"campaignId":{{Quote(row.CampaignId)}},"payload":{{Quote(live.Payload)}}}
                """);
        }

        if (tail.Length > 0) return await Status(HttpStatusCode.NotFound);
        if (request.Method != HttpMethod.Get) return await Status(HttpStatusCode.MethodNotAllowed);

        return await Json($$"""
            {"id":{{Quote(id)}},"campaignId":{{Quote(row.CampaignId)}},
             "characterId":{{(isGm ? "null" : Quote(row.CharacterId))}},
             "label":{{Quote(row.Label)}},"role":{{Quote(isGm ? "gm" : "player")}},
             "approved":{{(row.Approved is null ? "null" : Quote(row.Approved))}},
             "pending":{{(row.Pending is null ? "null" : Quote(row.Pending))}},
             "pendingVersion":{{row.PendingVersion}}}
            """);
    }


    private Task<HttpResponseMessage> Entry(HttpRequestMessage request)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);

        var name = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query)["name"] ?? "";

        return Book.TryGetValue(name, out var text)
            ? Json($$"""
                {"heading":"{{name.ToUpperInvariant()}}","printedPage":21,
                 "text":{{JsonSerializer.Serialize(text)}},
                 "sourceRef":"Ultimate Edition, Ch.2 Characters, pp.13-65"}
                """)
            : Status(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// What there is to read, or 401.
    ///
    /// <para><b>Not a second search.</b> What the matching rule does — that "city" must not reach
    /// Plasticity, that a heading beats a mention — is tested against the real code in
    /// <c>tests/worker</c>, over the real corpus. What is tested on this side is how the page
    /// behaves when the server answers, refuses, or is not there, so this only has to produce
    /// those answers.</para>
    /// </summary>
    private Task<HttpResponseMessage> Contents()
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);

        var rows = Chapters.Select(c => $$"""
            {"chapter":{{c.Number}},"title":{{Quote(c.Title)}},"printedPages":[1,2],
             "sourceRef":{{Quote($"Ultimate Edition, Ch.{c.Number} {c.Title}, pp.1-2")}},
             "sections":{{c.Passages.Count}}}
            """);

        return Json($$"""
            {"chapters":[{{string.Join(",", rows)}}],
             "sections":{{Chapters.Sum(c => c.Passages.Count)}}}
            """);
    }

    /// <summary>
    /// What a search answers, or 401. Matching is a plain word test — see above.
    ///
    /// <para><b><c>chapter</c> narrows the corpus before anything is matched, and the count comes
    /// out of the narrowed set</b>, which is what the real server does and the only property the
    /// page reads. A stub that filtered the rows afterwards and left <c>found</c> alone would
    /// answer exactly what the server change exists to stop the browser doing for itself.</para>
    /// </summary>
    private Task<HttpResponseMessage> Found(HttpRequestMessage request)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);

        var asked = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query);

        var query = asked["q"];
        if (query is null) return Status(HttpStatusCode.BadRequest);

        var searching = Chapters.AsEnumerable();

        if (asked["chapter"] is { } wanted)
        {
            // The same two answers the real server gives: not a number is the caller's mistake,
            // a number naming no chapter is a miss. Neither is an empty result set.
            if (!int.TryParse(wanted, out var number)) return Status(HttpStatusCode.BadRequest);
            if (Chapters.All(c => c.Number != number)) return Status(HttpStatusCode.NotFound);

            searching = Chapters.Where(c => c.Number == number);
        }

        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2)
            .Select(w => w.ToLowerInvariant())
            .ToList();

        var hits = searching
            .SelectMany(c => c.Passages.Select((p, i) => (Chapter: c, Index: i, Passage: p)))
            .Where(h => words.Any(w =>
                h.Passage.Heading.Contains(w, StringComparison.OrdinalIgnoreCase)
                || h.Passage.Prose.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        // **`limit` cuts the list and never the count**, which is the ordering the real server's
        // own comment insists on: `found` is computed over the whole ranking and only then is the
        // list cut, so a caller asking for five rows is still told how many passages matched. A
        // stub that cut `found` too would let a palette showing five rows report "5 passages" for
        // a word the book uses forty times, which is the one thing this API is built not to say.
        var listed = int.TryParse(asked["limit"], out var most) && most > 0
            ? hits.Take(most)
            : hits;

        var rows = listed.Select(h => $$"""
            {"chapter":{{h.Chapter.Number}},"chapterTitle":{{Quote(h.Chapter.Title)}},
             "index":{{h.Index}},"heading":{{Quote(h.Passage.Heading)}},"printedPage":21,
             "sourceRef":{{Quote($"Ultimate Edition, Ch.{h.Chapter.Number} {h.Chapter.Title}, pp.1-2")}},
             "matchedTerms":[{{string.Join(",", words.Select(Quote))}}],
             "matchedHeading":{{Lower(words.Any(w =>
                 h.Passage.Heading.Contains(w, StringComparison.OrdinalIgnoreCase)))}},
             "snippet":{{Quote(Window(h.Passage.Prose))}}}
            """);

        return Json($$"""
            {"query":{{Quote(query)}},"terms":[{{string.Join(",", words.Select(Quote))}}],
             "found":{{hits.Count}},
             "nothingMatchedByHeading":{{Lower(!hits.Any(h => words.Any(w =>
                 h.Passage.Heading.Contains(w, StringComparison.OrdinalIgnoreCase))))}},
             "results":[{{string.Join(",", rows)}}]}
            """);
    }

    /// <summary>
    /// A window of the passage, the way the server sends one.
    ///
    /// <para><b>It used to be the whole passage, and that made a stub that lied about the
    /// shape.</b> A result row prints its snippet as one line of small print; handing it a Power's
    /// entire 200-word entry drew the whole thing there, above the panel that sets the same text
    /// out properly — which is what the rules proof captured, and it read as the structured
    /// version being pointless. The real server windows around the word that matched.</para>
    /// </summary>
    private static string Window(string prose) =>
        prose.Length <= 120 ? prose : prose[..120].TrimEnd() + "…";

    /// <summary>One passage in full, by where it is, or 401/404.</summary>
    private Task<HttpResponseMessage> Passage(HttpRequestMessage request)
    {
        if (SignedIn is null) return Status(HttpStatusCode.Unauthorized);

        var query = System.Web.HttpUtility.ParseQueryString(request.RequestUri!.Query);

        if (!int.TryParse(query["chapter"], out var number)
            || !int.TryParse(query["index"], out var at)) return Status(HttpStatusCode.BadRequest);

        var chapter = Chapters.FirstOrDefault(c => c.Number == number);
        if (chapter is null || at < 0 || at >= chapter.Passages.Count) return Status(HttpStatusCode.NotFound);

        var passage = chapter.Passages[at];

        return Json($$"""
            {"chapter":{{number}},"chapterTitle":{{Quote(chapter.Title)}},"index":{{at}},
             "heading":{{Quote(passage.Heading)}},"printedPage":21,
             "text":{{Quote(passage.Prose)}},
             "sourceRef":{{Quote($"Ultimate Edition, Ch.{number} {chapter.Title}, pp.1-2")}}}
            """);
    }

    /// <summary>One chapter of the book, as far as the browser can tell.</summary>
    public sealed record FakeChapter(int Number, string Title, List<FakePassage> Passages);

    /// <summary>
    /// One passage in it.
    ///
    /// <para>The body is <c>Prose</c> rather than <c>Text</c> because <c>Text</c> is the name of
    /// this stub's own response helper, and a nested record whose property hides a method of the
    /// class around it is a name two readers will resolve differently.</para>
    /// </summary>
    public sealed record FakePassage(string Heading, string Prose);

    /// <summary>
    /// What the book holds, for a page that wants results rather than an empty box.
    ///
    /// <para>Two chapters and three passages: enough for a search to answer, for one result to
    /// have matched by heading and another only in its body, and for the contents to list more
    /// than one row. Not a copy of the book — the real corpus is searched by the real code in the
    /// accounts suite.</para>
    /// </summary>
    public List<FakeChapter> Chapters { get; } =
    [
        new(2, "Characters",
        [
            new("KNOCKBACK", "There are times you want to knock someone across the room."),
            new("TRAIT CAP", "The highest rank any single Trait may reach at this power level."),
        ]),
        new(4, "Combat",
        [
            new("SURPRISE", "Acting before somebody who has not noticed you, and what knockback does then."),
        ]),
    ];

    private static Task<HttpResponseMessage> Json(
        string body, HttpStatusCode status = HttpStatusCode.OK) =>
        Text(status, body, "application/json");

    private static Task<HttpResponseMessage> Text(
        HttpStatusCode status, string body, string type = "text/html") =>
        Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, type),
        });

    private static Task<HttpResponseMessage> Status(HttpStatusCode status) =>
        Task.FromResult(new HttpResponseMessage(status));
}
