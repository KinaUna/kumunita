using Kumunita.Core;
using Kumunita.Core.Authorization;
using Kumunita.Core.Bootstrap;
using Kumunita.Core.Logging;
using Kumunita.Core.Identity;
using Kumunita.Core.Media;
using Kumunita.Core.Notifications;
using Kumunita.Core.Usage;
using Kumunita.Web;
using Kumunita.Web.Middleware;
using Kumunita.Web.Security;
using Kumunita.Web.SideEffects;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Marten;
using Marten.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Sentry.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Local overrides (the appsettings.*.Local.json convention, gitignored — see
// .gitignore). The host's config chain loads appsettings.json and
// appsettings.{Environment}.json only; the .Local files are machine-specific
// (dev connection strings etc.) and must be added explicitly. `optional: true`
// so a machine without one (deploy, CI) boots unchanged. Added before any
// service reads configuration; env vars still override (later source wins).
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);
builder.Configuration.AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.Local.json", optional: true, reloadOnChange: false);

// Add services to the container.
// SEC M1 (U12) — global anti-forgery enforcement (invariant S-4): every
// state-changing MVC action validates a token unless it carries the closed
// two-action allow-list ([IgnoreAntiforgeryToken] — the Bearer-token
// escalation inbound + X-Suppression-Token mail-suppress ingest; see
// AntiforgeryCoverageTests for the reflection pin).
builder.Services.AddControllersWithViews(o => o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));

// SEC H3 (U9/U10) — config-driven forwarded-header trust (open veto 3): the
// X-Forwarded-For / X-Forwarded-Proto honoring at app.UseForwardedHeaders()
// below reads this ForwardedHeadersOptions from DI (verified — the no-arg
// overload picks up the registered options). Trusted proxies come from
// ReverseProxy:KnownNetworks / ReverseProxy:KnownProxies, defaulting to
// loopback + RFC1918 (the Docker network); unset/empty NEVER means trust-all.
builder.Services.AddKumunitaForwardedHeaders(builder.Configuration);

// The app never registered the logging stack (WebApplication.CreateBuilder does not
// call AddLogging for us), so even LoggerFactory was missing from DI. AddLogging
// registers LoggerFactory, ILoggerFactory, and the open-generic ILogger<T>.
builder.Services.AddLogging();

// M13 file log sink (ADR 0114 D6): the dated app-*.log files under a
// configurable directory, BCL-only (no logging package). ADDITIVE — the
// console sink above (docker logs) stays; this is a second ILoggerProvider
// on the same ILoggerFactory. The call runs one RollingFileSink.Retain boot
// pass (delete files older than RetentionDays by mtime), then registers the
// provider. The config read follows the CommunityOptions / MediaOptions
// bind shape (Logging__File__Directory /
// Logging__File__RetentionDays, defaulted by the FileSinkOptions POCO).
var fileSinkOptions = builder.Configuration.GetSection(FileSinkOptions.SectionName).Get<FileSinkOptions>() ?? new FileSinkOptions();
builder.Logging.AddFileSink(fileSinkOptions.Directory, fileSinkOptions.RetentionDays);

// SchemaBootstrap and FirstBootSeeder are static classes and resolve the non-generic
// ILogger: they can't be ILogger<T> type arguments (CS0718 — static types), and the
// logging stack above only auto-registers the open-generic ILogger<T>, never the bare
// ILogger. Bridge ILogger to ILoggerFactory (the AddLogging interface form, not the
// concrete LoggerFactory type — AddLogging registers the interface) with a fixed category.
builder.Services.AddSingleton<ILogger>(sp => sp.GetRequiredService<ILoggerFactory>().CreateLogger("Kumunita.Bootstrap"));

// Per-instance identity: same image everywhere, different config (ADR 0002).
builder.Services.Configure<CommunityOptions>(
    builder.Configuration.GetSection(CommunityOptions.SectionName));

// /health full-payload gate (M3): when Health__Token is set, the detailed
// diagnostic payload requires the X-Health-Token header (or a GlobalAdmin
// session). The minimal liveness probe stays anonymous (Coolify / edge proxy).
builder.Services.Configure<HealthOptions>(
    builder.Configuration.GetSection(HealthOptions.SectionName));

// Media (plan U2): per-instance media-store config (ADR 0011). Same bind shape
// as CommunityOptions — `Media__*` (OPS.md); the RootPath default + the raster
// allowlist live in MediaOptions (C-MED·5).
builder.Services.Configure<MediaOptions>(
    builder.Configuration.GetSection(MediaOptions.SectionName));

// Retention (IMPROVE-SEC D6 / E5): per-instance retention config (the
// `Retention__*` keys, bound in RetentionOptions — IS33). Same bind shape as
// CommunityOptions / MediaOptions. Without this binding IOptions<RetentionOptions>
// resolves a bare RetentionOptions and the RetentionTickHandler (IS34b) reads
// the D6 defaults — which is correct, but an operator's `Retention__*` env
// overrides would never reach it (the AuditPurgeOptions binding precedent).
builder.Services.Configure<Kumunita.Core.Privacy.RetentionOptions>(
    builder.Configuration.GetSection(Kumunita.Core.Privacy.RetentionOptions.SectionName));

// Marten: the domain document store (ADR 0001/0004). All domain documents live in the `mt`
// schema; the custom KumunitaFeature contributes the first versioned schema change.
var kumunitaConnection = builder.Configuration.GetConnectionString("Kumunita")
                         ?? throw new InvalidOperationException(
                             "ConnectionStrings:Kumunita is required. Set it in appsettings.Development.json " +
                             "(dev) or the ConnectionStrings__Kumunita env var (OPS.md).");

// F21 (SRV-04): app↔DB TLS knob (pin §4, sibling-key shape). Reads DbTls:SslMode
// + DbTls:CaPath; if either is non-empty, appends ;SslMode=<v> and (when a CA path
// is set) ;Root Certificate=<path> to the shared string ONCE, before either consumer
// registers. Unset ⇒ byte-for-byte the baseline (dev compose stack boots unchanged).
var dbTlsSslMode = builder.Configuration["DbTls:SslMode"];
var dbTlsCaPath  = builder.Configuration["DbTls:CaPath"];
if (!string.IsNullOrWhiteSpace(dbTlsSslMode) || !string.IsNullOrWhiteSpace(dbTlsCaPath))
{
    if (!string.IsNullOrWhiteSpace(dbTlsSslMode)) kumunitaConnection += $";SslMode={dbTlsSslMode}";
    if (!string.IsNullOrWhiteSpace(dbTlsCaPath))  kumunitaConnection += $";Root Certificate={dbTlsCaPath}";
}

// Dev-only document-shape loop (ADR 0004 / 0001): document-shape auto-creation applies
// the current `mt` schema derived from code on startup in Development only; the versioned
// boot block below (after `app.Build`) applies the reviewed storage-feature steps in all
// environments — a pristine database gets its initial state with no operator step.
var marten = builder.Services.AddMarten(opts =>
{
    opts.Connection(kumunitaConnection);
    opts.DatabaseSchemaName = "mt";

    // The first versioned schema change (M0). Registered as a custom storage feature;
    // applied idempotently (delta-detected) by ApplyAllConfiguredChangesToDatabaseAsync.
    opts.Storage.Add<KumunitaFeature>();

    // M1's operator-written break-glass table (ADR 0004 §B.1). Deliberate exception to
    // the Marten-native rule: the host operator writes rows in psql (OPS §9), the app
    // only reads them. Hand-rolled Weasel feature, applied through the same boot path.
    opts.Storage.Add<AuthorizationFeature>();

    // M1's Marten-native documents + their non-default conventions (Profile identity,
    // GroupMembership business-key index). ADR 0004 §B.1.
    CoreDocTypes.Configure(opts);

    // M3's + M3b's Marten-native documents (Post, PostReply, Report — report
    // table-in-M3 / flow-in-M3b; and Announcement — the M3b "platform
    // announcements" lane). All use the conventional string Id, so no non-default
    // convention needed. ADR 0004 §B.1.
    PostDocTypes.Configure(opts);

    // sessions (the per-session list + revoke one device lane — the F5 "Sign out
    // everywhere" whole-account kill is unchanged and coexists with this): the
    // SessionDoc bounded context's document (ADR 0004 §B.1 — a parallel surface
    // to PostDocTypes / MediaDocTypes / UsageDocTypes, not additive on an
    // existing one: SessionDoc uses the conventional string Id — a GUID, the
    // session id — so no non-default convention or business-key index is pinned).
    // Without this call the SessionDoc doc is invisible to Marten (the
    // M3/Media/Page/Tag/M4/M5/M6/M9/M16/M17/M37 precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically (SchemaBootstrap.cs does not
    // call any *DocTypes surface — the Program.cs registration is the only boot
    // wiring, per every other bounded context's precedent in this block).
    SessionDocTypes.Configure(opts);

    // Media (plan U2): the media catalog doc (MediaObject) — its Id *is* the
    // content hash (C-MED·4), so Marten's default Id-unique mapping is the dedup;
    // no business-key index (the M3 "string Id" convention). ADR 0004 §B.1. Without
    // this call the MediaObject doc is invisible to Marten (C-MED·7 drift).
    MediaDocTypes.Configure(opts);

    // PG (ADR 0039, plan U01): the Pages bounded context's documents (Page +
    // PageTranslation, ADR 0004 §B.1 additive — the two business-key unique
    // indexes: (ParentId, Slug) and (PageId, LanguageCode)). Without this call
    // the docs are invisible to Marten (the M3/Media precedent).
    PageDocTypes.Configure(opts);

    // SITE (ADR 0150, U05): the SiteContent bounded context's singleton doc
    // (SiteContent, ADR 0004 §B.1 additive — one row per instance, Id = "singleton",
    // the LocaleSettings shape, ADR 0005 B). Without this call the doc is invisible
    // to Marten and a pristine boot never creates the mt_doc_sitecontent table
    // (the U03 drift note — this host registration is what resolves it).
    // SiteContentDocTypes lives in Kumunita.Core (like the other *DocTypes), so
    // the unqualified name resolves here unchanged.
    SiteContentDocTypes.Configure(opts);

    // M29 (ADR 0152, U03): the SurfaceLabels bounded context's singleton doc
    // (SurfaceLabels, ADR 0004 §B.1 additive — one row per instance,
    // Id = "singleton", the SiteContent / LocaleSettings shape, ADR 0005 B /
    // ADR 0150). Without this call the doc is invisible to Marten and a
    // pristine boot never creates its mt table (the SITE / Page / Tag
    // precedent). SurfaceLabelsDocTypes lives in Kumunita.Core (like the
    // other *DocTypes), so the unqualified name resolves here unchanged.
    SurfaceLabelsDocTypes.Configure(opts);

    // M30 (ADR 0153, U03): the AdminOnboarding bounded context's singleton doc
    // (AdminOnboarding, ADR 0004 §B.1 additive — one row per instance,
    // Id = "singleton", the SiteContent / LocaleSettings shape, ADR 0005 B /
    // ADR 0150). Without this call the doc is invisible to Marten and a
    // pristine boot never creates its mt table (the SITE / M29 / Page / Tag
    // precedent). AdminOnboardingDocTypes lives in Kumunita.Core (like the
    // other *DocTypes), so the unqualified name resolves here unchanged.
    AdminOnboardingDocTypes.Configure(opts);

    // TG (ADR 0044 D1, plan U3): the Tags bounded context's documents (Tag +
    // TagTranslation, ADR 0004 §B.1 additive — the (TagId, LanguageCode)
    // business-key unique index, tg_tr_uidx_tag_lang). Without this call
    // the docs are invisible to Marten (the M3/Media/Page precedent).
    TagDocTypes.Configure(opts);

    // M4 (ADR 0054, plan U01): the Events bounded context's documents (Event +
    // EventRsvp, ADR 0004 §B.1 — the two new docs on a new parallel surface, not
    // additive on an existing one: the (ComponentId, Start) feed-ordering index on
    // Event and the (EventId, UserId) UNIQUE index on EventRsvp — the last-write-wins
    // concurrency exception, the ADR 0054 §3.2 pin). Without this call the docs are
    // invisible to Marten (the M3/Media/Page/Tag precedent). The Event/EventRsvp
    // POCOs are new; the existing Post/Announcement/Page surfaces are untouched.
    EventDocTypes.Configure(opts);

    // M5 (ADR 0067, plan U02): the Projects bounded context's documents
    // (TodoItem + KanbanBoard + KanbanLane + BoardItemPlacement, ADR 0004 §B.1
    // — the three business-key unique indexes: (BoardId, Order) on KanbanLane,
    // (BoardId, LaneId, Order) + (TodoItemId, BoardId) on BoardItemPlacement).
    // Without this call the docs are invisible to Marten (the M3/Media/Page/Tag/M4
    // precedent). The dev-only ApplyAllDatabaseChangesOnStartup loop and the
    // SchemaBootstrap versioned boot both pick the surface up automatically.
    ProjectDocTypes.Configure(opts);

    // M6 (ADR 0076 D1, plan U02): the Notifications bounded context's documents
    // (Notification + NotificationPreference, ADR 0004 §B.1 — the (RecipientId,
    // Created) feed-ordering index on Notification and the IdempotencyKey
    // re-emission dedup anchor (F10)). Without this call the docs are invisible
    // to Marten (the M3/Media/Page/Tag/M4/M5 precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    NotificationDocTypes.Configure(opts);

    // M9 (ADR 0105 D1, plan U01): the Messaging bounded context's documents
    // (Conversation + Message, ADR 0004 §B.1 — the (ParticipantA,
    // ParticipantB) unique business-key index on Conversation (the F1
    // idempotency witness) and the (ConversationId, Created) thread-ordering
    // index on Message). Without this call the docs are invisible to Marten
    // (the M3/Media/Page/Tag/M4/M5/M6 precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    MessagingDocTypes.Configure(opts);

    // M16 (ADR 0117 D1, plan U01): the Inventory bounded context's documents
    // (InventoryItem + InventoryCheckout, ADR 0004 §B.1 — the (ComponentId,
    // Created) + (OwnerKind, Created) feed/filter indexes on InventoryItem
    // (a filter, never a gate — C-M3·2 / C-M16·5) and the (ItemId, CheckedOutAt)
    // thread-ordering index on InventoryCheckout, plus the unique partial
    // index on (ItemId) where CheckedInAt IS NULL — the F1 idempotency witness,
    // the M9 convo_uidx_pair shape). Without this call the docs are invisible
    // to Marten (the M3/Media/Page/Tag/M4/M5/M6/M9 precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    InventoryDocTypes.Configure(opts);

    // M17 (ADR 0118 D1, plan U01): the Bookmarks bounded context's document
    // (Bookmark, ADR 0004 §B.1 — the (OwnerId, TargetKind, TargetId) unique
    // business-key index on Bookmark (the F1 idempotency witness, the M9
    // convo_uidx_pair shape) and the (OwnerId, Created) list-ordering index).
    // Without this call the Bookmark doc is invisible to Marten (the
    // M3/Media/Page/Tag/M4/M5/M6/M9/M16 precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    BookmarkDocTypes.Configure(opts);

    // M37 (ADR 0167 D1, plan U01): the PersonalNotes bounded context's two
    // documents (PersonalNote + NoteFolder, ADR 0004 §B.1 — the
    // (OwnerId, TargetKind, TargetId) unique business-key index on
    // PersonalNote (the D3/F1 idempotency witness, the M17 Bookmark shape,
    // the M9 convo_uidx_pair shape), the (OwnerId, Created) list-ordering
    // index + the (OwnerId, FolderId) folder-tree list index on
    // PersonalNote, and the (OwnerId, ParentId, Name) unique index + the
    // (OwnerId, ParentId) folder-tree list index on NoteFolder (the D6
    // witness)). Without this call the PersonalNote / NoteFolder docs are
    // invisible to Marten (the M3/Media/Page/Tag/M4/M5/M6/M9/M16/M17
    // precedent). The dev-only ApplyAllDatabaseChangesOnStartup loop and
    // the SchemaBootstrap versioned boot both pick the surface up
    // automatically (SchemaBootstrap.cs does not call any *DocTypes
    // surface — the Program.cs registration is the only boot wiring).
    PersonalNotesDocTypes.Configure(opts);

    // M13 (ADR 0114 D1, plan U02): the Usage bounded context's document
    // (UsageEvent, ADR 0004 §B.1 — a parallel surface to PostDocTypes /
    // MediaDocTypes / …, not additive on an existing one: UsageEvent uses
    // the conventional string Id, so no non-default convention or
    // business-key index is pinned). Without this call the UsageEvent doc
    // is invisible to Marten (the M3/Media/Page/Tag/M4/M5/M6/M9 precedent).
    UsageDocTypes.Configure(opts);

    // M21 (ADR 0122 D1, plan U01): the Document bounded context's document
    // (Document, ADR 0004 §B.1 — a parallel surface to BookmarkDocTypes /
    // MediaDocTypes / UsageDocTypes, not additive on an existing one:
    // Document uses the conventional string Id, so no non-default convention
    // or business-key index is pinned). Without this call the Document doc is
    // invisible to Marten (the M3/Media/Page/Tag/M4/M5/M6/M9/M16/M17
    // precedent). The dev-only ApplyAllDatabaseChangesOnStartup loop and the
    // SchemaBootstrap versioned boot both pick the surface up automatically.
    DocumentDocTypes.Configure(opts);

    // M25 (ADR 0004 §B.1): the community storage-settings doc
    // (CommunityStorageSettings, ADR 0004 §B.1 — a parallel surface to
    // UsageDocTypes / MediaDocTypes, not additive on an existing one:
    // it uses the conventional string Id, so no non-default convention or
    // business-key index is pinned). Without this call the doc is invisible
    // to Marten (the M3/Media/Usage/Document precedent).
    StorageSettingsDocTypes.Configure(opts);

    // M33 (ADR 0156, U03): the storage-history doc (StorageMetricsSample,
    // ADR 0004 §B.1 — a parallel surface to UsageDocTypes /
    // StorageSettingsDocTypes, not additive on an existing one: it uses the
    // conventional string Id, so no non-default convention or business-key
    // index is pinned). Without this call the doc is invisible to Marten (the
    // M3/Media/Usage/Document precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    StorageHistoryDocTypes.Configure(opts);

    // M31 (ADR 0154 D1, U03): the error-report bounded context's document
    // (ErrorReport, ADR 0004 §B.1 — a parallel surface to UsageDocTypes /
    // BookmarkDocTypes / DocumentDocTypes, not additive on an existing one:
    // ErrorReport uses the conventional string Id identity, so only the
    // (TriageStatus, Created) admin-list-ordering index is pinned). Without
    // this call the ErrorReport doc is invisible to Marten (the
    // M3/Media/Usage/Document precedent). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    ErrorReportDocTypes.Configure(opts);

    // ESC (ADR 0159, ESC·1): the escalation-authorization bounded context's
    // **two new** docs (EscalationToken + EscalationOutboundConfig) on a
    // **new** parallel surface (the ErrorReportDocTypes / UsageDocTypes
    // parallel-surface precedent — ADR 0004 §B.1). Without this call the two
    // new docs are invisible to Marten (the M3/Media/Usage/Document
    // precedent). The M32 ErrorReportDocTypes surface is **untouched** (ESC·1)
    // — the four additive ErrorReport fields (ESC·2) ride its existing
    // .Schema.For<ErrorReport>() (the idempotent delta at boot). The dev-only
    // ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap versioned
    // boot both pick the surface up automatically.
    EscalationDocTypes.Configure(opts);
    // M35 (ADR 0164, U03): the Kiosk bounded context's singleton doc
    // (KioskPlaylist, ADR 0004 §B.1 additive — one row per instance,
    // Id = "kiosk", the SiteContent / LocaleSettings shape, ADR 0005 B /
    // ADR 0150; per resident since the ADR 0164 amendment). The KioskEntry
    // (ADR 0285) is a value object nested in the playlist (not a standalone
    // doc — M35·9). Without this call the doc
    // is invisible to Marten and a pristine boot never creates the
    // mt_doc_kioskplaylist table (the SITE / M29 / M30 / ESC precedent).
    // KioskDocTypes lives in Kumunita.Core (like the other *DocTypes), so
    // the unqualified name resolves here unchanged.
    KioskDocTypes.Configure(opts);

    // Group messaging lane (the N:1 generalization of the M9 1:1 Messaging
    // context, ADR 0105): the GroupConversation + GroupMessage documents
    // (ADR 0004 §B.1 — the Participants membership index on GroupConversation
    // (the ListGroupsAsync participant-set query) and the
    // (ConversationId, Created) thread-ordering index on GroupMessage, the
    // M6/M9 feed-ordering index shape). Unlike the M9 Conversation there is
    // no unique pair index — a group is not canonical (the same members may
    // legitimately form two groups). Without this call the docs are
    // invisible to Marten (the M3/Media/Page/Tag/M9/M16/M17 precedent). The
    // dev-only ApplyAllDatabaseChangesOnStartup loop and the SchemaBootstrap
    // versioned boot both pick the surface up automatically.
    GroupMessagingDocTypes.Configure(opts);
})
.IntegrateWithWolverine();
//  ^ Registers Wolverine's Postgres-backed IMessageStore (envelope/inbox) AND the
//    PostgresqlTransport as a unit — required for opts.Policies.UseDurableLocalQueues()
//    below. Without this Wolverine falls back to NullMessageStore and
//    PostgresqlTransport.ConfigureAsync asserts "envelope storage is incompatible".
//    This is the 6.33 replacement for the (insufficient) `UseWolverine(opts => opts.Include(new MartenIntegration { MainDatabaseConnectionString = ... }))`
//    shape. Per Wolverine.Marten.xml: `MartenIntegration` only drives Marten's
//    ancillary/saga integration — it does not register the message store.

if (builder.Environment.IsDevelopment())
{
    marten.ApplyAllDatabaseChangesOnStartup();
}

// Domain services (M1 step 4 — UserInfoModule). Core has no HTTP types (ADR 0006-D),
// so Web is the composition root and registers IUserInfoService (→ UserInfoService)
// here; the service's only dependency is the IDocumentStore above.
builder.Services.AddKumunitaCore();
// The acting-as context (ADR 0308 D9): the Web-side per-request instance that
// the middleware fills from the data-protected cookie marker (the thin-token
// invariant, ADR 0001 §B — never an Identity claim). Registered AFTER
// AddKumunitaCore (which binds the singleton NoActingAsContext default) so it
// wins DI resolution — the scoped instance is what the per-request
// ActingAsMiddleware + ActingAsController resolve. Core stays HTTP-free
// (ADR 0006) — the cookie + the middleware are Web concerns.
builder.Services.AddScoped<IActingAsContext, ActingAsContext>();
// G07f (IMPROVE-SOCIETY round 3) — the one shared batch-1 editor helper
// (the ADR 0308 D9 marker posture); the batch-1 controllers (posts, group
// posts, replies) feed their Edit/Delete render flags from it. Scoped: it
// reads the per-request marker through IActingAsContext.
builder.Services.AddScoped<EditorSubject>();
// C03 (IMPROVE-CODE lane) — the INotificationEmitter emission contract (the
// cross-module seam for the ~10 Core modules + the Web side-effects). A
// separate Core-root extension (DependencyInjection.cs) so the registration
// does not grow the baselined AddKumunitaCore method; the concrete
// NotificationService (AddKumunitaCore's owner registration) is the same
// transient instance both resolve to.
builder.Services.AddNotificationEmitter();

// F12 (OBS-06, U2) — the human alert channel (pin §2c): the SupportEmail SMTP
// sink, gated on CommunityOptions.SupportEmail being set (the off-by-default
// floor: gate unmet → NoopAlertSink default fires → a no-op). Registered
// AFTER AddKumunitaCore (which binds the NoopAlertSink default,
// DependencyInjection.cs:380) so it wins DI resolution (the F10.U2 / F11
// registration-ordering precedent). Core stays HTTP-free (ADR 0006) — the
// SupportEmailAlertSink is a Web channel that reuses the existing Core
// ISmtpSender; no new seam, no new PackageReference. NoopAlertSink default
// is KEPT (the off-by-default floor; gate-unmet dev/scratch binding).
var f12SupportEmail = builder.Configuration["Community:SupportEmail"];
if (!string.IsNullOrWhiteSpace(f12SupportEmail))
{
    builder.Services.AddTransient<IAlertSink, SupportEmailAlertSink>();
}

// F9 (AUTH-15, U3) — the signup bot-challenge seam (pin §4b): an owner-controlled,
// OFF-BY-DEFAULT Turnstile-style gate on the signup POST. The standing owner deferral
// (OPS.md §10, "no CAPTCHA is needed today") is honored by construction: the flag is
// off unless the owner sets KUMUNITA__SIGNUP__BOT_CHECK=true, so an unconfigured
// instance is byte-identical to before this seam (the NoopBotChallengeVerifier is
// registered and the signup form has no widget / hidden input / challenge). Core owns
// the interface + both impls (IBotChallengeVerifier / NoopBotChallengeVerifier /
// TurnstileBotChallengeVerifier — the Turnstile impl is a plain BCL HttpClient
// siteverify call, no SDK / no new PackageReference, pin §7); the Web is the
// registration root (ADR 0006-D). The site key
// (KUMUNITA__SIGNUP__BOT_CHECK__SITE_KEY) is an owner-ops open item (pin §4b); when
// unset the Turnstile impl fails closed (returns false), so a misconfigured "on" flag
// never silently accepts a bot.
var kumunitaSignupBotCheckEnabled = string.Equals(
    builder.Configuration["KUMUNITA:SIGNUP:BOT_CHECK"], "true",
    StringComparison.OrdinalIgnoreCase);
builder.Services.Configure<Kumunita.Core.Identity.SignupBotChallengeOptions>(o =>
    o.SiteKey = builder.Configuration["KUMUNITA:SIGNUP:BOT_CHECK:SITE_KEY"]);
builder.Services.AddSingleton<Kumunita.Core.Identity.IBotChallengeVerifier>(sp =>
    kumunitaSignupBotCheckEnabled
        ? new Kumunita.Core.Identity.TurnstileBotChallengeVerifier(sp.GetRequiredService<IOptions<Kumunita.Core.Identity.SignupBotChallengeOptions>>())
        : new Kumunita.Core.Identity.NoopBotChallengeVerifier());

// F10 (OBS-02, U2) — the error-tracker seam (pin §2): an owner-controlled,
// OFF-BY-DEFAULT Sentry capture. The standing owner deferral (no external
// telemetry by default) is honored by construction: the DSN is unset unless
// the owner sets SENTRY_DSN, so an unconfigured instance is byte-identical to
// before this seam (the UseSentry call is not executed, the pipeline is
// unchanged). Core is untouched (ADR 0006 — the registration + the PII
// scrubber are Web concerns; the scrubber is a SetBeforeSend callback on the
// Sentry options, not a Core interface). The DSN is owner-ops (pin §5);
// when unset the instance is unchanged.
//
// DRIFT NOTE (F10.U2, 2026-10-24): the pin §2a block references three Sentry
// members that do not exist in Sentry.AspNetCore 6.12.1 (verified against the
// 6.12.1 SentryOptions.cs + SentryAspNetCoreOptions.cs source):
//   · o.SendCallback          → SetBeforeSend(Func<SentryEvent, SentryHint, SentryEvent?>)
//   · o.AddNetworkLogBreadcrumbs → does not exist; the real lever is
//     DisableSentryHttpMessageHandler = true (prevents the SDK from capturing
//     outbound HTTP requests as breadcrumbs/events — the PII-scrubbing intent
//     of the pin's §3a line is preserved)
//   · pin §3c target 4 (breadcrumb data redaction) → structurally infeasible
//     in the callback (Breadcrumb.Data is immutable, SentryEvent.Breadcrumbs
//     has no setter). Note: it is no longer moot — UseSentry registers the
//     Sentry logging integration (SentryAspNetCoreLoggerProvider), so log lines
//     become breadcrumbs. The safe control is the breadcrumb floor (IS05,
//     o.MinimumBreadcrumbLevel = Warning) plus PII-free log templates
//     (IS07/IS08) — not in-callback redaction.
// See the ## F10.U2 handoff section for the full drift table.
var kumunitaSentryDsn = builder.Configuration["SENTRY_DSN"];
if (!string.IsNullOrWhiteSpace(kumunitaSentryDsn))
{
    // Pin §2a: builder.WebHost.UseSentry(o => …) — in 6.12.1 the config-action
    // overload is on IWebHostBuilder (verified against the 6.12.1 NUGET assembly
    // XML docs: UseSentry(IWebHostBuilder, Action<SentryAspNetCoreOptions>)).
    // builder.WebHost (IWebHostBuilder) is the receiver, NOT builder
    // (WebApplicationBuilder) — the WebApplicationBuilder overload is only in the
    // 7.x/main line, not the pinned 6.12.1.
    builder.WebHost.UseSentry(o =>
    {
        o.Dsn = kumunitaSentryDsn;
        // IMPROVE-SEC IS05 (D4): UseSentry registers the Sentry logging
        // integration (SentryAspNetCoreLoggerProvider), which turns log lines
        // into breadcrumbs. Floor them so Information-level lines — which carry
        // {Email}/{Recipient} in this codebase — never become breadcrumbs:
        // only Warning-and-above reach the third party, and the scrubber
        // (SetBeforeSend below) still redacts request PII on the event.
        o.MinimumBreadcrumbLevel = LogLevel.Warning;
        o.MinimumEventLevel = LogLevel.Error;
        // PII-scrubbing contract (pin §3a): default PII off.
        o.SendDefaultPii = false;
        // Pin §3a "AddNetworkLogBreadcrumbs = false" — no such member in 6.12.1;
        // DisableSentryHttpMessageHandler is the real lever (prevents outbound
        // HTTP capture as breadcrumbs/events, preserving the pin's intent of
        // "no URL, no headers, no body" for the SDK's own network logging).
        o.DisableSentryHttpMessageHandler = true;
        // Pin §3b/§3c: the SendCallback (→ SetBeforeSend in 6.12.1) redacts the
        // known PII-bearing request surfaces; fail-closed on throw.
        o.SetBeforeSend((e, _) => SentryPiiScrubber.Scrub(e));
        // Pin §2d: the Sentry stack-trace in-app filter (Kumunita.Web frames are
        // not actionable; Kumunita.Core frames are the domain).
        o.AddInAppExclude("Kumunita.Web");
    });
}

// M25 (U8) — the Web-only upload gate (C-UP·3): the single 413-producing
// call-site the four upload lanes + the document edit-lane re-upload adopt
// before IMediaStore.PutAsync. Web-layer (it returns an IActionResult — the
// 413 + the distinct oversize/over-quota message live here); its one
// dependency is the U4 IStorageSettingsService (registered by AddKumunitaCore
// above) for the C-SM·7 usage read. Core stays HTTP-free (ADR 0006-D).
// Scoped — a per-request concern resolved from the request scope, and its
// dependency (IStorageSettingsService) is transient, so singleton would be a
// captive dependency.
builder.Services.AddScoped<Kumunita.Web.Security.IUploadGate>(sp =>
    new Kumunita.Web.Security.UploadGate(
        sp.GetRequiredService<Kumunita.Core.Usage.IStorageSettingsService>(),
        sp.GetRequiredService<Kumunita.Core.Usage.IStorageMetricsService>()));

builder.Services.AddScoped<Kumunita.Web.Security.IUploadLimitHint, Kumunita.Web.Security.UploadLimitHint>();

// The avatar presence check (read, never a decision — the avatar serving lane
// is "all platform users", ADR 0057): scoped so the per-subject cache is
// request-scoped by construction, and a page listing many rows for the same
// resident (a feed, a comment list, a board) resolves one profile + media read
// per resident, not one per row. The <kw-avatar> TagHelper (and the
// profile-edit / preview surfaces) resolve through it to decide, server-side,
// whether to emit the avatar <img> at all — so a missing avatar renders the
// monogram directly and the browser never fetches a URL that will 404.
builder.Services.AddScoped<Kumunita.Web.Security.IAvatarPresenceChecker, Kumunita.Web.Security.AvatarPresenceChecker>();

// M32 (ADR 0155, M32·5) — the escalation forwarding lane: the Web-layer
// IEscalationForwarder is the **first outbound HTTP** in the codebase (Core
// stays HTTP-free, ADR 0006-D). AddHttpClient() registers the
// IHttpClientFactory (a singleton); the EscalationForwarder is a singleton
// (it holds no per-request state — its dependencies are a singleton
// IHttpClientFactory + the IErrorReportService read seam, both resolved
// safely). The KUMUNITA_ESCALATION_ENDPOINT env var is read from
// configuration at forward time (M32·6 — never persisted, never a DB
// column, never a per-row field).
builder.Services.AddHttpClient();
builder.Services.AddSingleton<Kumunita.Web.Services.IEscalationForwarder, Kumunita.Web.Services.EscalationForwarder>();
// ADR 0175 — the cached platform-default palette read by _Layout.
builder.Services.AddSingleton<Kumunita.Web.Services.PlatformPaletteProvider>();
// IMPROVE-UX A06 — the moderation nav badge's count cache (the 60 s sliding
// window per (actor, standing) the _AccountNav partial reads; the Web layer
// owns the cache — ADR 0006-D holds: the Core IModerationService.CountOpenReportsAsync
// seam stays pure, HTTP-free).
builder.Services.AddMemoryCache();
// ADR 0285 — the kiosk playlist editor's item picker (composes the M8 search
// surfaces + the component list; no access logic of its own).
builder.Services.AddScoped<Kumunita.Web.Services.IKioskItemCatalog, Kumunita.Web.Services.KioskItemCatalog>();
// ADR 0302 (IMPROVE-UX R18) — the /settings/kiosk shared-link list read seam
// (the owner's active KioskLink rows; the Core IKioskLinkService seam is the
// frozen create/revoke/validate trio with no owner-scoped list — the
// KioskItemCatalog "Web layer owns the read" precedent).
builder.Services.AddScoped<Kumunita.Web.Services.IKioskLinkListReader, Kumunita.Web.Services.KioskLinkListReader>();

// M4 (ADR 0054 §3.6, plan U08): the EventReminders §6.4 job's window config
// (Kumunita.Core.Events.EventReminderOptions — the AuditPurgeOptions precedent,
// a config POCO bound per-instance, not improvised). AddOptions<T>() here the
// way Core's AddKumunitaCore does it for AuditPurgeOptions: the handler
// (SideEffects/EventReminderHandler) resolves IOptions<EventReminderOptions>.
builder.Services.AddOptions<Kumunita.Core.Events.EventReminderOptions>();

// ADR 0019 — the per-request effective-time-zone resolver (scoped: one instance
// per request, the first GetAsync call resolves the actor's Profile.TimeZone
// override → the instance default → the UTC floor and caches it; the kw-dt
// TagHelper and the /settings + /admin timezone surfaces resolve through it, so
// a page's many timestamps are one profile read + one default read, not N of
// each). Web-layer (it reads the request principal — ADR 0006-D holds: the two
// Core seams it composes, IUserInfoService + ILocalizationService, stay
// HTTP-free; the actor's subject id is minted from the signed-in claim here).
builder.Services.AddScoped<
    Kumunita.Web.Localization.EffectiveTimezoneResolver,
    Kumunita.Web.Localization.EffectiveTimezoneResolver>();

// ADR 0020 — the per-request effective date-time format resolver (scoped: one
// instance per request, the first GetAsync call resolves the actor's
// Profile.DateFormat override → the instance default → the floor and caches
// it; the kw-dt TagHelper and the /settings + /admin date-format surfaces
// resolve through it, so a page's many timestamps are one profile read + one
// default read, not N of each). Web-layer, the exact companion to
// EffectiveTimezoneResolver above (zone + format are independent resident
// choices: ADR 0019 + ADR 0020).
builder.Services.AddScoped<
    Kumunita.Web.Localization.EffectiveDateFormatResolver,
    Kumunita.Web.Localization.EffectiveDateFormatResolver>();

// Identity (the only EF Core in the tree, ADR 0004): same Postgres, `identity` schema.
builder.Services.AddDbContext<AppDbContext>(opts => opts.UseNpgsql(kumunitaConnection));

// ASP.NET Core Identity on AppDbContext — the seeder (FirstBootSeeder, plan M1 step 6)
// and IdentityService both resolve UserManager<User> / RoleManager<IdentityRole>;
// the seed admin and role rows (GlobalAdmin, Moderator) land via the seeder on first
// boot. The host owns the cookie/claim-shaping surface (step 8: ClaimsPrincipalFactory,
// IClaimsSource) — the seeder here only needs the account + role managers to exist.
// Step 6 (claim wiring, plan item 8): the ONLY place in the Web host that mints the
// admissible claim set at sign-in. AddClaimsPrincipalFactory replaces Identity's default
// UserClaimsPrincipalFactory (which would mint standard-schema claims that violate
// invariant set B). Mints *exactly* ClaimTypes.All: Kumunita.Sub, Kumunita.ExternalId,
// Kumunita.Verified, Kumunita.Role — the same shape IIdentityService.GetBySubjectAsync
// produces, so the claim set is the whole principal (ADR 0006-B).
builder.Services.AddIdentity<User, IdentityRole>(opts =>
    {
        opts.Password.RequiredLength = 8;
        opts.Password.RequireNonAlphanumeric = false;  // the setup-token is a credential, not a password
        opts.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<KumunitaClaimsPrincipalFactory>();

// Rate limiting (SECURITY.md §5 control "Rate limiting (register / login /
// report), per-IP" — A2). Per-endpoint fixed-window policies on the
// anonymous write surfaces (signup, resend, login) and the resident-facing
// report-intake lane. Partitioned by client IP (resolved via UseForwardedHeaders
// behind the Caddy edge, so the real client IP — not the proxy's — is used).
// A 429 response is returned when the policy's limit is exceeded.
builder.Services.AddRateLimiter(opts =>
{
    // Rejection shape (shared by every throttled endpoint). The built-in
    // limiter returns 503 Service Unavailable by default — a misleading code
    // for a throttled request (it reads "server is down", not "slow down").
    // Return 429 Too Many Requests instead, carry the Retry-After hint, and
    // send a short explanatory body so a browser navigating to the response
    // (a form POST) sees something meaningful rather than an empty 503.
    opts.OnRejected = async (context, ct) =>
    {
        var response = context.HttpContext.Response;
        response.StatusCode = StatusCodes.Status429TooManyRequests;
        // The rate limiter middleware sets Retry-After before calling OnRejected —
        // read it back to word the body accurately (no IRateLimitFeature needed).
        var retryAfter = response.Headers["Retry-After"].ToString();
        var wait = string.IsNullOrEmpty(retryAfter)
            ? "a short while"
            : $"about {retryAfter} seconds";
        response.ContentType = "text/html; charset=utf-8";
        await response.WriteAsync(
            "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\">" +
            "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
            "<title>Too many requests</title></head>" +
            "<body style=\"font-family:system-ui,sans-serif;max-width:38rem;margin:4rem auto;padding:0 1rem;\">" +
            "<h1>Too many requests</h1>" +
            "<p>You've sent a lot of requests in a short time. To keep the site " +
            "responsive, please wait " + wait + " before trying again.</p>" +
            "</body></html>",
            ct);
    };

    // A reusable fixed-window policy: allow `limit` requests per `window`
    // per partition key (the resolved client IP — real IP behind the edge).
    // AddPolicy takes a Func<HttpContext, RateLimitPartition<TPartitionKey>>.
    static void AddWindow(RateLimiterOptions o, string policyName, int limit, TimeSpan window)
    {
        o.AddPolicy(policyName, (context) =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = window,
                    AutoReplenishment = true
                }));
    }

    // Login: 5 attempts per 15 minutes per **resolved client IP** (per-account
    // Identity lockout already covers same-account brute-force; this covers
    // cross-account stuffing). SEC L8/U27 — the historical sample-account
    // exemption (a `GetNoLimiter("sample-exempt")` branch that read the posted
    // e-mail) is **removed**: the limiter now partitions on the resolved IP
    // only and never reads the form body. Brute-force on *any* account (sample
    // or not) stays bounded by the account-level ASP.NET Identity lockout,
    // which is independent of this IP limit, so the exemption was unnecessary.
    // The partition key is the resolved client IP (via UseForwardedHeaders —
    // SEC H3/U10), so a trusted proxy's forwarded X-Forwarded-For is honoured
    // and the operator "randomly cannot log in with the test accounts" case is
    // no longer a throttle concern (each real IP still gets its own bucket).
    opts.AddPolicy("login", LoginRateLimitPolicy.Partition);

    // Signup: 5 per hour per IP (account-creation flood).
    AddWindow(opts, "signup", limit: 5, window: TimeSpan.FromHours(1));

    // Resend verification: 5 per hour per IP (email-bombing surface).
    AddWindow(opts, "resend", limit: 5, window: TimeSpan.FromHours(1));

    // Report filing: 10 per hour per IP (authorization-escalation surface per
    // SECURITY.md — a resident can file reports against content they can see).
    AddWindow(opts, "report", limit: 10, window: TimeSpan.FromHours(1));

    // Setup (admin first-boot token): 5 per 15 minutes per IP (token brute-force).
    AddWindow(opts, "setup", limit: 5, window: TimeSpan.FromMinutes(15));

    // Message send: 20 per 15 minutes per IP (the highest-volume
    // authenticated write surface — direct-message spam).
    AddWindow(opts, "message", limit: 20, window: TimeSpan.FromMinutes(15));

    // Resident write lane (post create, reply create): 30 per 15 minutes
    // per IP (a general write-lane guard — a resident posting or replying
    // more than 30 times in 15 minutes is an anomaly at this platform's
    // scale; the limit is generous for normal use and tight for spam).
    AddWindow(opts, "write", limit: 30, window: TimeSpan.FromMinutes(15));

    // F8 (WEB-10, prod-hardening) — the four upload lanes (avatar,
    // content-image, attachment, document) each write a volume byte via
    // PutAsync; the IUploadGate size/quota guard (C-UP·3) bounds the size
    // per request, this bounds the request *rate* per IP. 10 per 15 minutes
    // per IP — a resident uploading a handful of files in a burst is fine,
    // an automated uploader is not (the audit row names this exact gap:
    // "the four upload lanes have no [EnableRateLimiting]").
    AddWindow(opts, "upload", limit: 10, window: TimeSpan.FromMinutes(15));

    // Sessions lane (U7) — the per-row revoke (POST …/sessions/{id}/revoke)
    // write surface: 10 per 15 minutes per IP (a resident revoking a handful
    // of stale sessions is fine; an automated revocation loop is not). The
    // same fixed-window-per-IP shape as the F8 upload policy above.
    AddWindow(opts, "sessions", limit: 10, window: TimeSpan.FromMinutes(15));

    // ADR 0302 (IMPROVE-UX R16) — the shared kiosk link's token-presenting
    // surface (GET /kiosk?link=<token> + its /kiosk/slide refresh): a leaked
    // or brute-forced token is throttled per resolved client IP. The token is
    // 256-bit (ADR 0302 D2) so online brute-force is infeasible — this bounds
    // the flood on the validate path (the "rate-limited" line of the R16
    // card). Attached to KioskController.Index/Slide via
    // [EnableRateLimiting("kiosk-link")]; the tokenless personal-kiosk path
    // also passes through but at this ceiling is harmless.
    AddWindow(opts, "kiosk-link", limit: 30, window: TimeSpan.FromMinutes(15));
});

// ASP.NET Core Identity automatically wires a SecurityStampValidator into the
// .AspNetCore.Identity.Application cookie, with a default ValidationInterval of
// 30 minutes. Every 30 min of a signed-in session, the validator fires and
// re-reads the user from the store by the NameIdentifier claim
// (ClaimsIdentityOptions.UserIdClaimType). The custom KumunitaClaimsPrincipalFactory
// / ClaimShaping.Build mints the identity with a name-type of null (not
// NameIdentifier, by design — ADR 0006-B no-relational-data invariant), so
// userManager.FindByIdAsync(...) returns null on every validation pass, and
// the validator then calls context.RejectPrincipal() + SignInManager.SignOutAsync()
// — which clears BOTH the .AspNetCore.Identity.Application cookie and, on the
// next request, the kumunita.auth cookie — forcing a bare redirect to
// /Account/Login. That is the "I keep getting logged out after a while" bug.
//
// The 14-day kumunita.auth cookie + Profile.Blocked per-request check already
// enforce the security guarantees the default validator was protecting against
// (see BlockedAccountMiddleware + KumunitaClaimsPrincipalFactory). The right
// remedy here is to raise ValidationInterval past the cookie's own ExpireTimeSpan
// (14 days) so the validator can never fire inside a live session, rather than to
// disable it outright (disable = every cookie is trusted forever, even after a
// real UpdateSecurityStampAsync admin-action that we still want to honor).
builder.Services.Configure<SecurityStampValidatorOptions>(o =>
{
    o.ValidationInterval = TimeSpan.FromDays(14);
});

// AddClaimsPrincipalFactory<KumunitaClaimsPrincipalFactory> registers the factory
// against the abstract base (UserClaimsPrincipalFactory<User, IdentityRole>) — that
// is how SignInManager resolves it. It does NOT make the concrete type resolvable,
// so the /admin/setup handoff (AdminSetupController) and Verify (AccountController)
// must register it by name too; otherwise DI throws "Unable to resolve service
// for type KumunitaClaimsPrincipalFactory". Keep the two registrations pointing at
// the same concrete class so there is still exactly one minting path per sign-in.
builder.Services.AddScoped<KumunitaClaimsPrincipalFactory, KumunitaClaimsPrincipalFactory>();

// Data protection key persistence (OPS §10, SECURITY.md hardening).
//
// Default ASP.NET behavior is in-memory keyring: the container's keyring is
// regenerated on every restart, so every cookie (session, antiforgery, .AspNet
// Identity) set before the last restart can no longer be decrypted. On a
// Coolify instance with redeploys (a rolling replace after a new build is the
// common case) this means a user who loaded the login page is immediately
// un-logged in the moment Coolify swaps the container — a hard-to-diagnose
// "I keep getting bounced back to login" bug, and the "antiforgery token
// could not be decrypted / key not found in key ring" error in the logs.
//
// Opt-in: set the `DataProtection__KeysDirectory` env var to a persistent
// host path (Coolify: a directory on the `/data` volume) and we persist keys
// there under the default keyring name. Unset → in-memory (dev, unit tests,
// any one-shot container without a persistent volume). The directory must be
// writable by the container user; a misconfigured path fails *at startup*
// (the first key-ring access would throw lazily at the first encrypted write
// if we didn't catch it here, so we CreateDirectory once and let that throw).
var dataProtectionKeysDir = builder.Configuration["DataProtection:KeysDirectory"] as string;
if (!string.IsNullOrWhiteSpace(dataProtectionKeysDir))
{
    Directory.CreateDirectory(dataProtectionKeysDir);  // throws on EACCES — deliberate
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysDir));
}

// Step 6 (claim wiring, plan item 8): the Identity ↔ cookie seam.
//
//  1. ClaimsSource — the ONLY Web-side implementation of Core's IClaimsSource.
//     Scoped (it reads HttpContext); the IdentityService (Core) takes IClaimsSource
//     as a dependency, so this registration is what makes GetCurrentAsync() work.
//     ADR 0006-D holds: the interface lives in Core, the implementation knows HttpContext.
//
//  2. KumunitaClaimsPrincipalFactory — the ONLY place in the Web host that mints the
//     admissible claim set at sign-in. Replaces Identity's default UserClaimsPrincipalFactory
//     (which would mint standard-schema claims that violate invariant set B). Mints *exactly*
//     ClaimTypes.All: Kumunita.Sub, Kumunita.ExternalId, Kumunita.Verified, Kumunita.Role.
//     Registered as the implementation of the abstract base type — Identity's DI resolves
//     the base, so this registration shadows the default.
//
//  3. Cookie-based authentication — the thin-principal claim set IS the authentication
//     artifact (ADR 0001-B / ADR 0006-D). The login page (/Account/…) is a step 8 surface.
//
builder.Services.AddScoped<IClaimsSource, ClaimsSource>();
builder.Services.AddHttpContextAccessor();

// Per-instance options the seeder and IdentityService both resolve: the seed-admin
// lane (SeedAdminOptions.Email/Token from the one-time env credentials) and the
// token TtlDays bound from Verification__TtlDays (default 14 in the class doc).
builder.Services.Configure<SeedAdminOptions>(
    builder.Configuration.GetSection(SeedAdminOptions.SectionName));

// Sample-data opt-in (ADR 0056): the mock-neighborhood seeder runs only when this
// flag is true AND the database is pristine — an explicit per-instance decision,
// not a side effect of the environment. Absence is the default: real deployments
// never carry it, so the seeder is unreachable by construction.
builder.Services.Configure<SampleDataOptions>(
    builder.Configuration.GetSection(SampleDataOptions.SectionName));

// IMPROVE-UX O01 (D8) — the two host-posture facts Core cannot read itself
// (IWebHostEnvironment and the DataProtection__KeysDirectory wiring are Web-side):
// IsProduction (builder.Environment.IsProduction()) and
// DataProtectionKeysPersisted (the dataProtectionKeysDir local, defined above).
// The InstanceStatusOptions POCO (Kumunita.Core.InstanceStatus) carries them as
// boolean postures only — the O01 seam never echoes a value, path, or secret.
builder.Services.Configure<Kumunita.Core.InstanceStatus.InstanceStatusOptions>(o =>
{
    o.IsProduction = builder.Environment.IsProduction();
    o.DataProtectionKeysPersisted = !string.IsNullOrWhiteSpace(dataProtectionKeysDir);
});

// ADR 0078 — sample-account notification suppression: in Development the flag
// stays false (Mailpit collects the mail, sample accounts behave like real
// residents); in Production / Staging it is true and the
// NotificationService.EmitAsync writer is a no-op for any recipient whose
// profile e-mail is in SampleDataSeeder.SampleAccountEmails.
builder.Services.Configure<Kumunita.Core.Notifications.NotificationOptions>(o =>
    o.SuppressForSampleAccountsInProduction = !builder.Environment.IsDevelopment());
builder.Services.Configure<VerificationOptions>(
    builder.Configuration.GetSection(VerificationOptions.SectionName));
// The §6.4 scheduled jobs bind their retention/window config per-instance from
// their own sections (the AuditPurgeOptions / EventReminderOptions POCOs, whose
// defaults apply when the env vars are absent — i.e. these are optional). The
// AddOptions<T>() registrations above already make IOptions<T> resolvable; these
// Configure<T>() calls are what actually read the section values, so the
// AuditPurge__RoutineDays / AuditPurge__UnresolvedReportDays and
// EventReminder__WindowHours env knobs reach the jobs (OPS §6.4).
builder.Services.Configure<Kumunita.Core.Authorization.AuditPurgeOptions>(
    builder.Configuration.GetSection(Kumunita.Core.Authorization.AuditPurgeOptions.SectionName));
builder.Services.Configure<Kumunita.Core.Events.EventReminderOptions>(
    builder.Configuration.GetSection(Kumunita.Core.Events.EventReminderOptions.SectionName));
// The per-attempt SMTP seam (SmtpSender) binds these per-instance from the SMTP
// section (SmtpOptions.SectionName = "SMTP") — same pattern as the two lines above.
// Without this binding IOptions<SmtpSender> resolves a bare SmtpOptions and the
// first SendAsync throws before any delivery attempt, so the SMTP__Host/Port/From
// env values (OPS.md §config reference) would never reach the client.
builder.Services.Configure<SmtpOptions>(
    builder.Configuration.GetSection(SmtpOptions.SectionName));

// SEC H3 (U10) — outside Development the anti-forgery cookie is always `Secure`,
// matching the session cookie below so neither can leak over plain HTTP.
builder.Services.AddAntiforgery(options =>
{
    if (!builder.Environment.IsDevelopment())
    {
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    }
});

// Cookie-based authentication (the Web's only scheme; the thin-principal claim set
// IS the authentication artifact, per ADR 0001-B / ADR 0006-D). The scheme name and
// login path are the host's choice — the Core never names them (ADR 0006-D).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "kumunita.auth";
        // Pin the cookie path to site root. Without this the cookie is set
        // with no `Path` attribute (browser stores as Path=/), but the sign-out
        // path in CookieAuthenticationHandler emits the clear cookie with
        // Path=<current request path> — and per RFC 6265 a clear header
        // only matches the stored cookie when name AND path both agree, so
        // signing out from /Home, /Community, /Profile/Edit, etc. leaves the
        // original cookie intact and the resident re-authenticates on the
        // very next request. (learn.microsoft.com/aspnet/core/security/
        // cookie-sharing documents this for exactly this auth-cookie case.)
        options.Cookie.Path = "/";
        // Absolute 14-day ticket span: the handler uses it for any sign-in that
        // omits an explicit ExpiresUtc. Every sign-in lane also sets its own 14-day
        // ExpiresUtc + IsPersistent (AuthenticationProperties), so a login neither
        // "expires after a short while" (Identity's 30-min default ticket) nor dies
        // when the browser closes (session cookies). The security boundary is the
        // claim set, not the cookie, so all lanes mint the same long-lived cookie.
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        // Sliding renewal: refresh the ticket (and reissue the cookie) once the
        // elapsed time passes the halfway point of the 14-day window, so an active
        // resident stays signed in and only an idle one lapses at the boundary.
        options.SlidingExpiration = true;
        // SEC H3 (U10) — outside Development the auth cookie is always `Secure`.
        // The default CookieSecurePolicy.SameHost only sets the Secure flag once
        // Request.IsHttps is true (restored by the forwarded-header wiring above);
        // Always makes it Secure on the very first set, even on a non-TLS hop, so
        // the session cookie can never leak over plain HTTP in production.
        if (!builder.Environment.IsDevelopment())
        {
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        }
    });

// F5 (AUTH-04, Option B) — session kill-all + invalidation. The `SecurityStamp`
// (a per-user GUID, rotated by `UpdateSecurityStampAsync` on password change /
// kill-all) is the server-side revocation mark. At sign-in, the cookie's
// `AuthenticationProperties.Items["kumunita.stamp"]` is stamped with the user's
// current `SecurityStamp` (via the `OnSigningIn` event below — the only reliable
// place to set `Items`, since `CreateUserPrincipalAsync` returns a bare
// `ClaimsPrincipal` and `SignInWithClaimsAsync` passes `AuthenticationProperties`
// separately to `Context.SignInAsync`). The `Items` dictionary is preserved across
// sliding renewal (`CookieAuthenticationHandler.CloneTicket` copies every `Items`
// entry — confirmed in the .NET 10.0.13 source), so the stamp is stable for the
// session's life. The per-request gate (`RevocationStampMiddleware`) reads the
// cookie's stamp and compares it to the DB's current stamp: a mismatch means a
// rotation happened after sign-in → sign out. This is the repo's actual
// invalidation idiom (ADR 0006-B "fat authorization, per request"; the
// `SecurityStampValidator` is intentionally neutered by the 14-day
// `ValidationInterval`, see the comment block above).
//
// Two schemes are stamped:
//   1. `Identity.Application` (the app cookie, `kumunita.auth`) — covers all
//      live sessions (the `PasswordChange_InvalidatesOtherSessions` test).
//   2. `Identity.TwoFactorUserId` (the pending leg-1 cookie) — closes the F3
//      half-signed-in window (§1d of the F5 pin): a kill-all between leg-1 and
//      leg-2 rotates the DB stamp; the pending cookie's stamp (set at leg-1)
//      no longer matches → the leg-2 gate (in `AccountController.LoginMfa`)
//      rejects completion before the app cookie is minted.
//
// The stamp is NOT a claim type (invariant-set-B preserved: `ClaimShaping.Build`
// still mints exactly `ClaimTypes.All`). It is a non-claim property on the
// cookie's `AuthenticationProperties`.
{
    var identityServices = builder.Services;
    identityServices.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, o =>
    {
        o.Events.OnSigningIn = async ctx =>
        {
            var subject = KumunitaPrincipal.SubjectId(ctx.Principal!);
            if (string.IsNullOrEmpty(subject)) return;
            var um = ctx.HttpContext!.RequestServices.GetRequiredService<UserManager<User>>();
            var user = await um.FindByIdAsync(subject);
            if (user is null) return;
            if (!string.IsNullOrEmpty(user.SecurityStamp))
                ctx.Properties.Items["kumunita.stamp"] = user.SecurityStamp;

            // sessions lane (U5) — create a SessionDoc and stamp its id into the
            // cookie Items alongside kumunita.stamp. Guarded: a DB failure must
            // never fail the sign-in (C-S1·4 — the sign-in flow is unchanged).
            try
            {
                var sessionService = ctx.HttpContext!.RequestServices.GetRequiredService<Kumunita.Core.Sessions.ISessionService>();
                var userAgent = ctx.HttpContext.Request.Headers.UserAgent.ToString();
                var ip = ctx.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
                var newDoc = await sessionService.CreateSessionAsync(user.Id, userAgent, ip);
                ctx.Properties.Items["kumunita.sid"] = newDoc.Id;
            }
            catch (Exception ex)
            {
                var logger = ctx.HttpContext!.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Kumunita.Sessions");
                logger.LogWarning(ex,
                    "sessions lane: CreateSessionAsync failed for user {UserId}; sign-in continues without kumunita.sid",
                    user.Id);
            }
        };
    });
    identityServices.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, o =>
    {
        o.Events.OnSigningIn = async ctx =>
        {
            // The pending TwoFactorUserId cookie carries the user ID as the
            // identity's Name (set by `StoreTwoFactorInfo` in the 10.0.13 source).
            var subject = ctx.Principal!.Identity?.Name;
            if (string.IsNullOrEmpty(subject)) return;
            var um = ctx.HttpContext!.RequestServices.GetRequiredService<UserManager<User>>();
            var user = await um.FindByIdAsync(subject);
            if (user is not null && !string.IsNullOrEmpty(user.SecurityStamp))
                ctx.Properties.Items["kumunita.stamp"] = user.SecurityStamp;
        };
    });
}

// Authorization: policies the /admin surfaces (step 8) will opt into; the claim-set
// shape (invariant set B) is what lets [Authorize(Roles = "...")] work without any
// DB read at decision time. The AuthorizationModule's fat-decision methods (CanAsync /
// CanSeeAsync) stay the per-request path; this is only the coarse gate.
builder.Services.AddAuthorization();

// ── Wolverine host (M1 step 7, plan line 40) ───────────────────────────
// The durable OutboxEmail handler (SideEffects/OutboxEmailHandler) and the
// AuditPurge recurring job (SideEffects/AuditPurgeHandler) are both convention-shaped
// and need a live Wolverine host to dispatch them. This block + `IntegrateWithWolverine()`
// on the Marten builder (above) jointly deliver:
//  1. Postgres-backed IMessageStore (envelope/inbox, in the `mt` schema) — registered
//     by `.IntegrateWithWolverine()`. This is what the Postgres transport asserts on;
//     without it you get `envelope storage is incompatible: NullMessageStore` at
//     PostgresqlTransport.ConfigureAsync. The 6.33 `opts.Include(new MartenIntegration{
//     MainDatabaseConnectionString})` call only registers Marten's ancillary/saga
//     integration and does NOT register the message store — it has been removed
//     from this block.
//  2. Postgres transport (activated by IntegrateWithWolverine per Wolverine.Postgresql
//     PostgresqlConfigurationExtensions docs) + `opts.Policies.UseDurableLocalQueues()`
//     — durable inbox/outbox, so a Coolify redeploy between "OutboxEmail committed" and
//     "SMTP sent" resumes rather than drops the message.
//  3. opts.PublishFaultEvents() — required for the Fault<OutboxEmail> handler
//     (OutboxEmailHandler.HandleFault) to fire after the retry schedule is exhausted.
//     Without this the dead-letter hook is dead code.
//  4. Retry policy per §6.2 — an explicit RetryWithCooldown TimeSpan list (Wolverine's
//     "delay list sets retry count" shape, not a maxRetries integer). Six cooldowns sum
//     to 24 h exactly: 5 + 15 + 45 + 120 + 275 + 980 min = 1 440 min. Applied to the
//     two SMTP failure classes (MailKit's SmtpClient throws SmtpCommandException for
//     relay-level rejections — AUTH / mailbox / delivery — or ProtocolException for
//     connection / TLS / protocol-level failures) — narrower than Exception so a real
//     programming error doesn't sit retrying for a day. (The BCL-era
//     SmtpException / TimeoutException pair was replaced by these two types when the
//     transport moved to MailKit — ADR 0131.)
var backoff = new[]
{
    TimeSpan.FromMinutes(5),   TimeSpan.FromMinutes(15),
    TimeSpan.FromMinutes(45),  TimeSpan.FromMinutes(120),
    TimeSpan.FromMinutes(275), TimeSpan.FromMinutes(980)
};
builder.UseWolverine(opts =>
{
    // NOTE: the Postgres-backed message store + transport are now registered by
    // `.IntegrateWithWolverine()` on the Marten builder above (lines 51-68).
    // Do not re-add opts.Include(new MartenIntegration { ... }) here — that only
    // registers Marten's ancillary/saga integration, not the MessageStore the
    // PostgresqlTransport asserts on, and can additionally register a second,
    // Ancillary-role store that confuses the Main/Ancillary resolution.
    opts.Policies.UseDurableLocalQueues();
    opts.PublishFaultEvents();
    // ADR 0131 — the BCL System.Net.Mail.SmtpException / TimeoutException pair was
    // replaced by MailKit's two SMTP failure classes when the transport swapped
    // from the .NET BCL to MailKit.SmtpClient. Both cover the "relay-level
    // rejection" surface the original pair did, plus the connection/TLS surface
    // (MailKit.ProtocolException) that the BCL's TimeoutException did.
    opts.OnException<MailKit.Net.Smtp.SmtpCommandException>().RetryWithCooldown(backoff);
    opts.OnException<MailKit.Net.Smtp.SmtpProtocolException>().RetryWithCooldown(backoff);
    opts.OnException<MailKit.ProtocolException>().RetryWithCooldown(backoff);
    // Per-type service-location opt-ins (Wolverine 6.x default is
    // ServiceLocationPolicy.NotAllowed; 5.x was AllowedButWarn — see
    // WolverineOptions.ServiceLocationPolicy XML doc + wolverine#2584). The
    // four services below are registered in Kumunita.Core/DependencyInjection.cs
    // as opaque lambda factories (or, for IUserInfoService, the impl's ctor
    // takes IServiceProvider? as a circular-dependency escape hatch — see
    // UserInfoService.cs lines 57-71), so the generated handler code cannot
    // inline-construct them via ctor injection. Opting them in here — per the
    // XML doc's "opt specific types in with AlwaysUseServiceLocationFor only
    // when you have to" — is the surgical alternative to a global
    // ServiceLocationPolicy change: the strict default stays in force for every
    // future opaque service (which will still fail fast at first dispatch), but
    // these four known-good services are allowed to be service-located.
    //
    // The §6.4 jobs whose handler signatures cross into opaque-land are
    // EventReminderTick (IMailerStage), NotificationFlushTick (IMailerStage +
    // IUserInfoService) and StorageMetricsCaptureTick (IStorageMetricsService —
    // added in M33, commit 6132f7d0, when the handler signature gained the
    // IStorageMetricsService param; the opt-in was missed then and the envelopes
    // went to the error queue). AuditPurgeTick / UsagePurgeTick take only
    // IDocumentStore + IOptions<T>, both transparent, so need no opt-in. See
    // the app log: "InvalidServiceLocationException … ServiceLocationPolicy.
    // NotAllowed is in effect" on the first dispatch of each.
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.Identity.IMailerStage>();
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.Notifications.NotificationService>();
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.Usage.IStorageMetricsService>();
    // ADR 0308 (IMPROVE-SOCIETY, D4) — the notification emission contract:
    // Notifications/DependencyInjection.cs registers INotificationEmitter as a
    // Transient OPAQUE lambda factory (sp => sp.GetRequiredService<
    // NotificationService>()). The handler signatures that inject it —
    // EventReminderTick (the §6.4 reminder job), MailAlarmsTick and
    // HelperRenewalTick — all dead-lettered with
    // InvalidServiceLocationException: "Service INotificationEmitter … is an
    // 'opaque' lambda factory … and requires service location" (the
    // wolverine_dead_letters store; every tick on this seam — the same
    // IStorageMetricsService miss documented above: the interface was added to
    // those handler signatures after the 2026-10-10 opt-in landed, so it is
    // not in AlwaysUseServiceLocationFor). Opting in the interface (not just
    // the concrete NotificationService already above) unblocks all three.
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.Notifications.INotificationEmitter>();
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.UserInfo.IUserInfoService>();
    // ADR 0301 (IMPROVE-UX R12) — the DeletionDueTick handler injects two
    // Core services (IDeletionScheduler for ListDueAsync / MarkExecutedAsync
    // and IIdentityService for the DeleteAccountAsync lane). Both are
    // transient direct interface→impl registrations (DependencyInjection.cs),
    // but IIdentityService's constructor depends on IUserInfoService and
    // IMailerStage — both opaque lambda factories already opted in above.
    // Under ServiceLocationPolicy.NotAllowed the generated handler code
    // cannot inline-construct IIdentityService without those transitive
    // opt-ins, and even IDeletionScheduler's simple constructor crosses the
    // opaque-land boundary via its IDocumentStore → IUserInfoService dep.
    // Opting both in — the M33 IStorageMetricsService opt-in precedent
    // (added when that handler's signature gained the param; without the
    // opt-in the first dispatch throws InvalidServiceLocationException …
    // NotAllowed and the envelopes go to the error queue).
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.Identity.IIdentityService>();
    opts.CodeGeneration.AlwaysUseServiceLocationFor<Kumunita.Core.Identity.IDeletionScheduler>();
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // In production the app sits behind the edge proxy (Coolify/Caddy, OPS §1/§5),
    // which terminates TLS and forwards X-Forwarded-For / X-Forwarded-Proto. Honoring
    // those headers (this is the proxy, the only trusted hop) restores the real client
    // IP — SECURITY.md §6 rate-limit "real client IP is a hard requirement" — and makes
    // Request.IsHttps reflect the client's TLS, so the session cookie is correctly
    // marked Secure. (U10 additionally pins CookieSecurePolicy.Always on the
    // session + anti-forgery cookies in the DI block, so the Secure attribute is
    // set even on a non-TLS hop — this header wiring is what makes the forwarded
    // scheme available for the default SameHost path.) Must run before
    // UseExceptionHandler / UseHsts so those see the resolved scheme and remote IP.
    app.UseForwardedHeaders();
    app.UseExceptionHandler("/Home/Error");
    // HSTS (SEC U26, L7): set via the security-header middleware below — MaxAge
    // one year, includeSubDomains OFF. HstsOptions is internal in .NET 10, so we
    // emit the header directly (gated on Request.IsHttps, matching UseHsts()).
}

// No app-level HTTP→HTTPS redirect: in production TLS terminates at the edge
// (Coolify/Let's Encrypt, in front of the plain-HTTP container); the "https"
// dev launch profile binds an https port directly when you want one locally.

// Content-Security-Policy (L1 / OPS §10 / SECURITY.md §6) — shipped in code so
// every response carries it, in every environment (not just a Caddy edge that
// may be misconfigured or absent). The directive set enforces the strict
// no-inline-script rule (OPS §10 "code discipline"): script-src is 'self'
// only — every interactive behavior lives in client/lib/*.ts modules
// (self-wiring ES modules loaded from _Layout.cshtml), never in inline
// <script> blocks or on* attributes in Razor views. style-src retains
// 'unsafe-inline' because the views use inline style= attributes (Bootstrap
// utility patterns, dynamic d-none toggles) and extracting every inline style
// to a stylesheet is not justified for the risk profile.
//
// img-src adds blob: (the WYSIWYG local-preview pane renders a blob: image,
// rich-editor.ts) and data: (inline data-URI thumbnails) on top of 'self'.
//
// F9 (AUTH-15, U3, pin §4c) — the bot-challenge CSP amendment is ADDITIVE and
// FLAG-GATED on the owner's KUMUNITA__SIGNUP__BOT_CHECK flag (the kumunitaSignupBotCheckEnabled
// var bound above, the F7 additive-in-the-same-block precedent). When the flag is ON the
// Turnstile widget (script + iframe + fetch to challenges.cloudflare.com) needs those
// three origins; when the flag is OFF (the default) the CSP is byte-identical to before
// this seam (frozen invariant — no new external origin exposed, OPS §10's deferral stands).
var csp =
    "default-src 'self'; " +
    (kumunitaSignupBotCheckEnabled ? "script-src 'self' https://challenges.cloudflare.com; " : "script-src 'self'; ") +
    "style-src 'self' 'unsafe-inline'; " +
    "img-src 'self' data: blob:; " +
    "font-src 'self' data:; " +
    (kumunitaSignupBotCheckEnabled ? "connect-src 'self' https://challenges.cloudflare.com; " : "connect-src 'self'; ") +
    (kumunitaSignupBotCheckEnabled ? "frame-src https://challenges.cloudflare.com; " : "") +
    "form-action 'self'; " +
    "base-uri 'self'; " +
    "frame-ancestors 'self'; " +
    "object-src 'none'";
app.Use(async (context, next) =>
{
    context.Response.Headers["Content-Security-Policy"] = csp;
    // F7 (WEB-07, prod-hardening) — the two remaining global headers the
    // 2026-10-22 audit flagged: X-Content-Type-Options: nosniff (every
    // response, not just the per-controller serve/download lanes that already
    // set it — the per-controller headers stay, this is the global floor) and
    // Referrer-Policy: no-referrer (no referrer leakage cross-origin by
    // default — the strictest sane value for a self-hosted platform whose
    // privacy model is SECURITY.md's "the audience choice is authoritative").
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    // HSTS (SEC U26, L7) — MaxAge one year, includeSubDomains OFF (no owner
    // decision to cover subdomains we don't control). Emitted only on an https
    // request (the forwarded-scheme pipeline resolves Request.IsHttps for the
    // edge-proxy hop). HstsOptions is internal in .NET 10, so we set the header
    // directly rather than via UseHsts(); a plain-HTTP request must not carry it.
    if (context.Request.IsHttps)
    {
        context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000";
    }
    // Permissions-Policy (SEC U26, L7): a restrictive default — camera/mic/
    // geolocation/payment/usb/web-share are disabled. Fullscreen is opted in
    // (self) because three surfaces use the Fullscreen API: the kiosk display
    // (kiosk.ts), the events calendar (calendar-fullscreen.ts), and the
    // projects board (projects-board.ts). (self) scopes it to the document
    // itself, not to third-party iframes.
    context.Response.Headers["Permissions-Policy"] =
        "camera=(), microphone=(), geolocation=(), payment=(), usb=(), fullscreen=(self), picture-in-picture=(), web-share=()";
    await next();
});

// R02 (IMPROVE-UX, D2) — bare HTML status returns land on the R01 status page.
// UseStatusCodePagesWithReExecute("/status/{0}") has no per-request gate (it
// re-executes on every failing response, and its StatusCodePagesOptions has no
// ShouldTransformResponse — confirmed against the .NET 10 source), so we pass
// the HTML-only handler instead: the same re-execute, but fetch/JSON, /health,
// *.ics, /media/, /kiosk/slide, /settings/kiosk/items and /api/ keep their bare
// status responses. Registered BEFORE UseRouting so the re-executed
// /status/{code} reaches routing -> auth -> MVC (the R01 StatusController).
app.UseStatusCodePages(StatusPageGate.ReExecuteHtmlOnly);

app.UseRouting();

// Rate limiting (H1) — must run AFTER UseRouting so per-endpoint policies
// (declared via [EnableRateLimiting] on the controller action) are resolved
// from the matched endpoint. The partition key is the resolved client IP
// (UseForwardedHeaders restored it earlier in the non-dev pipeline; in dev
// the key is the loopback — still functional for local flood-throttling).
app.UseRateLimiter();

app.UseAuthentication();

// ADR 0302 (IMPROVE-UX R16) — the shared kiosk link's authentication seam:
// on /kiosk + /kiosk/slide, a presented ?link=<token> (R18's carrier) is
// validated through the Core IKioskLinkService (the hash-at-rest seam) and,
// on a hit, a restricted owner principal is minted (Kumunita.Sub = owner,
// kiosk-link role, read-only — the ClaimShaping admissible set, no new claim
// type). On any other path the token is inert (the surface's own gate denies
// it). Registered immediately after UseAuthentication and BEFORE
// BlockedAccountMiddleware — the principal is a signed-in owner, so the
// downstream block / time-limit gates apply to the minted owner (a blocked
// owner's link stops working) while the session / stamp revocation gates pass
// through on the token principal's absence of a kumunita.stamp / kumunita.sid
// cookie item (their backward-compat shape). The rate-limit gate
// ([EnableRateLimiting("kiosk-link")] on KioskController.Index/Slide) runs
// before this (UseRateLimiter, above UseAuthentication).
app.UseMiddleware<KioskLinkMiddleware>();

app.UseMiddleware<BlockedAccountMiddleware>();

// The acting-as switch gate (ADR 0308 D9 + the thin-token invariant, ADR
// 0001 §B): the per-request enforcement of the data-protected kumunita.acting-as
// cookie marker for authenticated principals. The marker is the owner's subject
// id, validated every request against a live grant (invariant C-4 — a revoked
// grant refuses on the very next call); stale → cleared, not honored. Registered
// after UseAuthentication (so the principal is populated) and before the
// session / stamp revocation gates — the acting-as standing is a narrower,
// per-request read that must be filled before the downstream authorization
// resolves through it. See ActingAsMiddleware for the full mechanism.
app.UseMiddleware<ActingAsMiddleware>();

// F5 (AUTH-04, Option B) — session-revocation enforcement: re-reads the DB
// security stamp on every request for authenticated principals and signs them
// out if a rotation (UpdateSecurityStampAsync — password change or kill-all)
// happened after this session was minted. Registered after block enforcement
// (a blocked user is signed out unconditionally, the higher-priority gate)
// and before time-limit / privilege-revocation (the session-level gate is
// broader — any resident — and must fire before the narrower role-specific
// gates so a revoked GlobalAdmin session is killed as a session, not just
// re-read as a role change). See RevocationStampMiddleware for the full
// mechanism and the .NET 10.0.13 source grounding.
app.UseMiddleware<RevocationStampMiddleware>();

// sessions lane — per-session enforcement: re-reads the SessionDoc on every
// request for authenticated principals carrying a kumunita.sid cookie item
// and signs them out if RevokedAt is set; otherwise touches LastActive when
// due (Kumunita:Sessions:TouchIntervalSeconds, default 60 s). Registered
// AFTER RevocationStampMiddleware (the stamp gate is the higher-priority
// whole-account kill; the two mechanisms coexist and are independent — a
// stamp-rotated session is revoked regardless of its SessionDoc.RevokedAt)
// and BEFORE the remaining per-request gates (AdminTwoFactor, TimeLimit,
// PrivilegedStamp, UsageCapture) so a per-session-revoked request is killed
// before the narrower role-specific gates re-read it. See
// SessionRevocationMiddleware for the full mechanism and the 5-state table.
app.UseMiddleware<SessionRevocationMiddleware>();

// SEC H2 (invariant S-2) — the GlobalAdmin 2FA gate: for an authenticated
// GlobalAdmin whose 2FA is not enrolled (and who is not a sample-data
// account), only the enrolment/logout/static routes are reachable; every
// other route is 302-redirected to enrolment. Registered after
// UseAuthentication (so HttpContext.User is populated) and before
// UseAuthorization. Server-side control, not a redirect (veto 2).
app.UseMiddleware<AdminTwoFactorMiddleware>();

// M28 — guardian time-limit enforcement (ADR 0151, D5): a child whose
// guardian-set schedule window says "not now" (evaluated in the child's ADR
// 0019 effective zone) is signed out and lands on /Account/Login?error=time-limit
// before any handler runs. Registered AFTER BlockedAccountMiddleware (a
// fully-blocked account hits the `blocked` landing first) and before
// PrivilegedStampMiddleware / authorization (so the gate sees a current claim
// set). C-M28·1 (sign-out, not a 403) + C-M28·5 (zero new authorization
// surface — the verdict is the pure GuardianTimeLimitEvaluator.IsAllowedNow).
app.UseMiddleware<TimeLimitMiddleware>();

// M4 — privilege-revocation enforcement: re-reads the DB role set on every
// request for principals carrying elevated roles, and signs them out if the
// role set changed while the session was live. Registered after block
// enforcement (a blocked user is signed out unconditionally) and before
// authorization (so the gate sees a current claim set).
app.UseMiddleware<PrivilegedStampMiddleware>();

// M13 — usage capture (D1, ADR 0114): record one UsageEvent per recognized
// request (route template + ActorId, nothing else — C-M13·2). Registered
// after UseAuthentication() + PrivilegedStampMiddleware (so HttpContext.User is
// populated and the current claim set is live) and before UseAuthorization()
// (so a denied request, which never reaches the endpoint, is not captured —
// the C-M13·4 boundary, no noise). A capture failure never fails the request
// (C-M13·5 — the middleware's own try/catch logs and swallows).
app.UseMiddleware<UsageCaptureMiddleware>();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


await app.StartAsync();

// Versioned schema steps apply on boot in ALL environments (ADR 0004 B, OPS.md §2/§3);
// see SchemaBootstrap for the full rationale.
//
// This must run AFTER StartAsync (moved here by M1 step 7, U4, plan:
// plan-m1-step-7-outbox-email-c3.md): on first boot the seeder stages an
// OutboxEmail envelope via Wolverine IMessageContext, which — like the
// AuditPurgeTick publish below — requires the host to be started
// (WolverineRuntime.AssertHasStarted), so any earlier placement breaks first boot.
//
// Capture the first-boot (pristine) signal NOW — before ApplyAsync runs
// MigrateAsync, which creates the identity schema and would flip the pristine
// check to false. The sample-data seeder below is create-once, so it must run
// on first boot only; the gate reads this pre-migration value.
bool firstBoot;
await using (var probeScope = app.Services.CreateAsyncScope())
{
    firstBoot = await DbBootstrap.IsPristineAsync(
        probeScope.ServiceProvider.GetRequiredService<AppDbContext>());
}

// F22 two-role split (ADR 0171): the migration-role connection string (sibling of
// ConnectionStrings:Kumunita). When set, the EF Core Identity migrations run as the
// database owner (kumunita_migrate) and the demoted app role is granted DML on the
// identity tables. When absent (a not-yet-migrated instance, or a single-role dev
// setup), SchemaBootstrap falls back to the single-role baseline (byte-for-byte the
// pre-split behavior). See SchemaBootstrap.ApplyAsync for the full rationale.
var kumunitaMigrateConnection = builder.Configuration.GetConnectionString("KumunitaMigrate");
await SchemaBootstrap.ApplyAsync(app.Services, kumunitaMigrateConnection);

// Sample data (a mock neighborhood): a fresh `docker compose down -v &&
// docker compose up --build` (dev) or a fresh deployed demo instance (ADR 0056)
// comes up already populated with a scoped moderator, a translator, several
// verified residents, groups, announcements, posts/replies, events/RSVPs, tags,
// and a resident blog — so it is immediately exercisable. It runs on the same
// first-boot gate as FirstBootSeeder (the `firstBoot` flag above — the content
// stores are create-once, so re-running on a warm DB would duplicate every
// group/announcement/post) and only when SampleData__Enabled=true — an explicit
// per-instance opt-in, never a side effect of the environment. A real deployment
// never carries the flag, so the seeder is unreachable by construction (ADR 0055/0056).
//
// Two postures, one seeder (ADR 0056):
//  · Development  — the documented weak demo credentials (README table); the
//    seed admin keeps the SeedAdmin__ token lane plus a weak demo password.
//  · Production   — the seed admin stays on its SeedAdmin__ token lane (no weak
//    password), the other demo accounts get random high-entropy passwords, and
//    a single credentials summary is staged to the seed admin's e-mail through
//    the durable outbox. No weak credential is ever stored on a public instance.
//
// This must run AFTER StartAsync for the same reason SchemaBootstrap does
// (scoped EF/identity + mt/document writers, and the component-mandatory write
// lane opens its own session), so the scoped services are resolved in an async
// scope exactly like the tick publishes below.
var sampleDataOpts = app.Services.GetRequiredService<IOptions<SampleDataOptions>>().Value;
var seedAdminOpts  = app.Services.GetRequiredService<IOptions<SeedAdminOptions>>().Value;
if (sampleDataOpts.Enabled && firstBoot)
{
    bool deployPosture = !app.Environment.IsDevelopment()
                         && !string.IsNullOrWhiteSpace(seedAdminOpts.Email);
    await using var sampleScope = app.Services.CreateAsyncScope();
    var sampleSp = sampleScope.ServiceProvider;
    await SampleDataSeeder.SeedAsync(
        sampleSp.GetRequiredService<AppDbContext>(),
        sampleSp.GetRequiredService<IDocumentStore>(),
        sampleSp.GetRequiredService<UserManager<User>>(),
        sampleSp.GetRequiredService<RoleManager<IdentityRole>>(),
        sampleSp.GetRequiredService<Kumunita.Core.UserInfo.IUserInfoService>(),
        deployPosture
            ? sampleSp.GetRequiredService<IMailerStage>()
            : null,
        deployPosture ? seedAdminOpts.Email : null,
        sampleSp.GetRequiredService<ILogger>());
}
else if (sampleDataOpts.Enabled && !firstBoot)
{
    // Warm-boot backfill of the WHOLE sample corpus (ADR 0130 — the ADR 0060
    // event-translation lane generalized). An instance whose first boot predates a
    // later growth of the embedded sample-data.json (ADR 0129) carries the *old*
    // corpus but not the entries added since (new announcements/posts/events/pages/goals/
    // projects, new translations, new RSVPs/memberships). Reconcile on every warm boot:
    // add the missing rows, matched by a stable natural key (Option A — no schema
    // change), create-if-missing only (a match is skipped, never clobbered — the
    // ADR 0042 D1 invariant), idempotent (a second boot finds every row the first
    // created and skips). Sample-data-specific, so — like the ADR 0060 lane it
    // supersedes — it is gated on the SampleData__Enabled flag and is a no-op on a
    // real neighborhood (which never carries the flag). The same two postures as the
    // first-boot seed (ADR 0056): a newly-added deploy account gets a random
    // password, and the seed admin is never given a weak credential (its null password
    // is a no-op, so it keeps its setup-token lane).
    bool deployPosture = !app.Environment.IsDevelopment()
                         && !string.IsNullOrWhiteSpace(seedAdminOpts.Email);
    await using var backfillScope = app.Services.CreateAsyncScope();
    var backfillSp = backfillScope.ServiceProvider;
    await SampleDataSeeder.BackfillSampleCorpusAsync(
        backfillSp.GetRequiredService<AppDbContext>(),
        backfillSp.GetRequiredService<IDocumentStore>(),
        backfillSp.GetRequiredService<UserManager<User>>(),
        backfillSp.GetRequiredService<RoleManager<IdentityRole>>(),
        backfillSp.GetRequiredService<Kumunita.Core.UserInfo.IUserInfoService>(),
        deployPosture
            ? backfillSp.GetRequiredService<IMailerStage>()
            : null,
        deployPosture ? seedAdminOpts.Email : null,
        backfillSp.GetRequiredService<ILogger>());
}

// Kick off the recurring §6.4 jobs (SideEffects/AuditPurgeHandler +
// SideEffects/EventReminderHandler + SideEffects/UsagePurgeHandler) on boot.
// The TimeoutMessage types bake in a 1-day delay, so publishing one fresh tick
// each schedules the first run for tomorrow; each handler self-reschedules
// (returns a new tick) after each run so the cadence continues. Idempotent: the
// purges are a no-op when no rows are expired, and the reminder service is a
// no-op when nothing is in the window (the existing-OutboxEmail-key check is
// the no-double-send guard), so a double-schedule across two consecutive boots
// is harmless.
//
// This must run AFTER StartAsync: Wolverine's IMessageBus asserts that the
// underlying IHost has started (WolverineRuntime.AssertHasStarted), so any publish
// before this point throws in production. It must also run in a scope because
// IMessageBus is registered as scoped (same constraint SchemaBootstrap.ApplyAsync
// has for AppDbContext / IDocumentSession).
await using var startupScope = app.Services.CreateAsyncScope();
var bus = startupScope.ServiceProvider.GetRequiredService<Wolverine.IMessageBus>();
await bus.PublishAsync(new AuditPurgeTick());
await bus.PublishAsync(new EventReminderTick());
// M13 (ADR 0114 D5) — the UsageEvent 365-day retention tick (the
// UsagePurgeHandler self-reschedules after each run; this seed is the
// first-boot scheduling. Without this line the handler never fires and the
// UsageEvent rows accumulate forever — the D5 "no-tier, no-summary" lane
// would silently stop honoring the 365-day constant).
await bus.PublishAsync(new UsagePurgeTick());
// M33 (ADR 0156) — the StorageMetricsSample 365-day capture + retention tick
// (the StorageMetricsCaptureHandler self-reschedules after each run; this
// seed is the first-boot scheduling. Without this line the handler never
// fires and no StorageMetricsSample rows are ever stored, so the
// /admin/storage Trend section is permanently empty — the M13
// UsagePurgeTick seed precedent, M33·3).
await bus.PublishAsync(new StorageMetricsCaptureTick());
// F15 (UPL-04) — the MediaObject catalog + byte-store 365-day retention tick
// (the MediaLifecycleHandler self-reschedules after each run; this seed is the
// first-boot scheduling. Without this line the handler never fires and the
// LocalVolumeFileStore bytes accumulate forever — the M13 UsagePurgeTick seed
// precedent, re-using F1's idempotent DeleteIfExistsAsync byte-delete seam).
await bus.PublishAsync(new MediaLifecycleTick());
// IS34b (IMPROVE-SEC D6 / E5) — the D6 retention sweep tick (the
// RetentionTickHandler self-schedules 1 day ahead after each run; this seed is
// the first-boot scheduling. Without this line the handler never fires and the
// D6 types — SessionDoc, IdentityToken, EscalationToken, EmailDeadLetter,
// OutboxEmail — accumulate forever, the M13 UsagePurgeTick / F15
// MediaLifecycleTick seed precedent).
await bus.PublishAsync(new Kumunita.Core.Privacy.RetentionTick());
// F18 (MAIL-06, T4 code leg) — the in-repo bounce/complaint ingest-rate alarm
// (the MailAlarmsHandler self-reschedules hourly after each run; this seed is
// the first-boot scheduling. Without this line the handler never fires and the
// T4 cross-check never runs — the F15 UsagePurgeTick/MediaLifecycleTick seed
// precedent, re-using F12's IAlertSink seam + F17's SuppressedAddress list).
await bus.PublishAsync(new MailAlarmsTick());
// ADR 0301 (IMPROVE-UX R12) — the scheduled-account-deletion due-job (the
// DeletionDueHandler self-reschedules hourly after each run; this seed is the
// first-boot scheduling. Without this line the handler never fires and a
// resident's scheduled deletion is never executed — the M13 UsagePurgeTick /
// F15 MediaLifecycleTick seed precedent). A no-op when no DeletionRequest row
// is past its DueAt, so a double-schedule across two consecutive boots is
// harmless (the idempotent-sweep shape).
await bus.PublishAsync(new Kumunita.Core.Identity.DeletionDueTick());
// M20 (ADR 0121) — the deferred-notification email flush tick (the
// NotificationFlushHandler self-reschedules at the resolved admin cadence
// QuietCheckMinutes after each run; this seed is the first-boot scheduling).
// The parameterless form is the standard 60-minute cadence (matching the
// QuietCheckMinutes default); from the second run onward the handler reads
// the admin's live value each time. Without this line the flush never fires
// and the held (EmailDeferred) emails are never delivered. Idempotent: the
// flush is a no-op when no rows are due (U04's GATE-4 pin proves this), so a
// double-schedule across two consecutive boots is harmless (the §6.4 shape).
await bus.PublishAsync(new NotificationFlushTick());
// ADR 0308 D3 — the managed-account helper-renewal sweep tick (the
// HelperRenewalTickHandler self-reschedules 1 day ahead after each run; this
// seed is the first-boot scheduling). Without this line the handler never fires
// and a helper grant's 30-days-before-To renewal window never opens — the
// RetentionTickHandler / MailAlarmsHandler seed precedent. A no-op when no
// DelegationGrant is in its renewal window, so a double-schedule across two
// consecutive boots is harmless (the idempotent-sweep shape).
await bus.PublishAsync(new Kumunita.Core.UserInfo.HelperRenewalTick());

try
{
    await app.WaitForShutdownAsync();
}
finally
{
    await app.StopAsync();
}

// F10 (OBS-02, U2) — the PII scrubber (pin §3b/§3c). Pure, stateless,
// fail-closed: a redaction that throws drops the entire event (pin §3b — the
// TurnstileBotChallengeVerifier fail-closed precedent). The three implementable
// pin §3c targets are redacted (request headers, cookies, query-string params);
// the fourth (breadcrumb data) is structurally infeasible in the callback
// (Breadcrumb.Data is IReadOnlyDictionary with private init; SentryEvent.
// Breadcrumbs is IReadOnlyCollection with no setter). It is no longer moot:
// UseSentry wires the Sentry logging integration, so log lines become
// breadcrumbs — the safe control is the floor (IS05,
// o.MinimumBreadcrumbLevel = Warning) plus PII-free log templates (IS07/IS08),
// and this scrubber redacts request PII on the event itself. Public so F10.U3's
// Error_TrackerRegisteredWhenDsnSet test (pin §4a leg-3) can invoke it on a
// synthetic SentryEvent without an InternalsVisibleTo (none exists in this
// repo).
public static class SentryPiiScrubber
{
    private static readonly string[] RedactedHeaderNames =
        ["authorization", "set-cookie", "cookie"];

    private static readonly string[] RedactedQueryParamNames =
        ["token", "id", "sessionid", "csrf", "__requestverificationtoken"];

    private const string RedactedValue = "REDACTED";

    public static Sentry.SentryEvent? Scrub(Sentry.SentryEvent e)
    {
        try
        {
            var req = e.Request;
            if (req is not null)
            {
                // Pin §3c target 1: redact the value of any header whose name
                // matches authorization / set-cookie / cookie (case-insensitive).
                // Headers is IDictionary<string, string> (mutable, getter-only
                // property — mutate the returned dictionary in place).
                foreach (var key in req.Headers.Keys.ToList())
                {
                    if (RedactedHeaderNames.Any(n =>
                        key.Equals(n, StringComparison.OrdinalIgnoreCase)))
                    {
                        req.Headers[key] = RedactedValue;
                    }
                }

                // Pin §3c target 2: redact ALL cookie values (the cookie names
                // are well-known — Kumunita.Auth, .AspNetCore.Identity.Cookie —
                // but the values are the session + anti-forgery tokens).
                // SentryRequest.Cookies is string? (the wire format is
                // "name=value; name2=value2"); the entire value is PII.
                if (!string.IsNullOrWhiteSpace(req.Cookies))
                {
                    req.Cookies = RedactedValue;
                }

                // Pin §3c target 3: redact the value of any query param whose
                // name matches token / id / sessionId / sessionid / csrf /
                // __RequestVerificationToken (case-insensitive). Other params
                // (page, sort, etc.) are not PII and are left intact.
                if (!string.IsNullOrWhiteSpace(req.QueryString))
                {
                    // ParseQuery yields IDictionary<string, StringValues> (a
                    // non-nullable struct wrapping IEnumerable<string> — no ??).
                    var pairs = Microsoft.AspNetCore.WebUtilities.QueryHelpers
                        .ParseQuery(req.QueryString);
                    if (pairs is not null && pairs.Any())
                    {
                        var redacted = pairs
                            .Select(kv =>
                            {
                                var name = kv.Key.ToLowerInvariant();
                                var shouldRedact = RedactedQueryParamNames.Contains(name);
                                var value = shouldRedact
                                    ? RedactedValue
                                    : string.Join(",", (IEnumerable<string?>)kv.Value);
                                return $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(value)}";
                            })
                            .ToList();
                        req.QueryString = string.Join("&", redacted);
                    }
                }
            }

            // Pin §3c target 4 (breadcrumb data): still structurally infeasible
            // here (Breadcrumb.Data is immutable; SentryEvent.Breadcrumbs has no
            // setter), but no longer moot — the Sentry logging integration
            // makes log lines into breadcrumbs. Safety comes from the floor
            // (IS05, o.MinimumBreadcrumbLevel = Warning) + PII-free templates
            // (IS07/IS08); this scrubber redacts request PII on the event.
            // See the DRIFT NOTE above and the handoff section.

            return e;
        }
        catch
        {
            // Fail-closed (pin §3b): a redaction that throws drops the entire
            // event — the PII is not sent, the owner's instance is unchanged,
            // the owner sees a "dropped event" in Sentry's dashboard rather
            // than a leaked PII. The TurnstileBotChallengeVerifier fail-closed
            // precedent (Kumunita.Core/Identity/TurnstileBotChallengeVerifier.cs).
            return null;
        }
    }
}
