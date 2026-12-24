using Kumunita.Core.Privacy;

namespace Kumunita.Core.Posts;

/// <summary>
/// A one-level reply to a post (M3). **No <c>Audience</c> field** (invariant
/// C-M3·1): a reply's visibility inherits its parent post's single <c>Read</c>
/// decision — there is no second authorization evaluation for the reply and
/// the reply produces **no** <c>Authorization.AccessAudit</c> row of its own.
/// <para>
/// <see cref="Modified"/> is the ADR 0016 reply-edit-lane ADD (ADR 0004 §B.1
/// additive — delta-detected, idempotent): written **only** by
/// <see cref="PostService.UpdateReplyAsync"/>, mirroring <c>Post.Modified</c>.
/// </para>
/// </summary>
[DataClass(DataClassKind.PrivateContent, Erasure.Delete, ExportScope.Resident,
    reason: "F1 §2A")]
public sealed class PostReply : Kumunita.Core.Identity.IActedByIdMarker
{
    public string Id { get; set; } = string.Empty;
    public string PostId { get; set; } = string.Empty;
    public string AuthorId { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTimeOffset Created { get; set; }

    // ADR 0016 reply-edit ADD (ADR 0004 §B.1 additive; the single new PostReply
    // field after M3's Created):
    /// <summary>
    /// The reply's last edit time (ADR 0016). Written **only** by the
    /// author-only <see cref="PostService.UpdateReplyAsync"/> lane, mirroring
    /// <c>Post.Modified</c>. Null until first edited (the reply's
    /// <see cref="Created"/> is the initial timestamp).
    /// </summary>
    public DateTimeOffset? Modified { get; set; }

    // ADR 0018 authored-in-language ADD (ADR 0004 §B.1 additive — the second
    // additive PostReply field after ADR 0016's Modified):
    /// <summary>
    /// The BCP-47 code of the language this reply was **authored in** (ADR 0018,
    /// ADR 0005 B) — its **own** tag, independent of the parent post's. Written
    /// **only** at create time (<see cref="PostService.CreateReplyAsync"/>); the
    /// ADR 0016 reply-edit lane (body-only) deliberately does **not** touch it.
    /// Materialized from the instance default when the replier leaves it
    /// unchosen, so no stored row is empty. **Not a translation mechanism**
    /// (ADR 0005 C unchanged); it is the tag a future search surface and any
    /// user-added translations key off.
    /// </summary>
    public string LanguageCode { get; set; } = string.Empty;

    // ADR 0024 author soft-delete ADD (ADR 0004 §B.1 additive — the third
    // additive PostReply field after ADR 0016's Modified and ADR 0018's
    // LanguageCode):
    /// <summary>
    /// Set when the <b>author</b> soft-deletes this reply (ADR 0024);
    /// <c>null</c> while it is live. The record is kept (never hard-deleted)
    /// and the detail view shows a placeholder in place of the body — but it
    /// still counts as a reply (the parent's "reply count" stays honest). A
    /// reply soft-deleted under a live post stays visible (it is its own
    /// document, inheriting the parent's <c>Read</c> decision); when its
    /// parent post is soft-deleted the whole thread leaves the feeds, and
    /// this field is the author's own action on the reply. Additive — Marten's
    /// schema builder picks up the new field on the existing doc-type surface
    /// (ADR 0004 §B.1); no seed reset, no schema-file change.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }

    // RC U03 content-image ADD (ADR 0004 §B.1 additive — the 4th additive
    // PostReply field after ADR 0016's Modified, ADR 0018's LanguageCode,
    // ADR 0024's DeletedAt):
    /// <summary>
    /// The content images referenced by <see cref="Body"/> — the
    /// <c>MediaObject</c> ids appearing as <c>/content-image/{id}</c> links in
    /// the rendered body (RC R·3). Populated server-side by the owning write
    /// lane (RC U04/U05); the serving route's reverse lookup
    /// (<see cref="PostService.FindReplyByImageIdAsync"/>) reads this (RC R·4).
    /// The 4th additive field after <see cref="Modified"/> (ADR 0016),
    /// <see cref="LanguageCode"/> (ADR 0018), <see cref="DeletedAt"/> (ADR 0024)
    /// (ADR 0004 §B.1 — additive, delta-detected, idempotent, no seed reset;
    /// RC R·7).
    /// </summary>
    public IReadOnlyList<string> ImageIds { get; set; } = [];

    // ATT U3 file-attachment ADD (ADR 0034, ADR 0004 §B.1 additive — the 5th
    // additive PostReply field after ADR 0016's Modified, ADR 0018's LanguageCode,
    // ADR 0024's DeletedAt, RC's ImageIds):
    /// <summary>
    /// The attachment file ids referenced by <see cref="Body"/> — the
    /// <c>MediaObject</c> ids appearing as <c>/attachment/{id}</c> links in the
    /// rendered body (C-ATT·1/2). Populated server-side by the owning write
    /// lane (ATT U4); the serving route's reverse lookup
    /// (<see cref="PostService.FindReplyByAttachmentIdAsync"/>) reads this
    /// (C-ATT·4). The 5th additive field after <see cref="Modified"/> (ADR 0016),
    /// <see cref="LanguageCode"/> (ADR 0018), <see cref="DeletedAt"/> (ADR 0024),
    /// <see cref="ImageIds"/> (RC) — **separate from** <see cref="ImageIds"/>
    /// (C-ATT·5; a reply's images stay in <see cref="ImageIds"/>, its files in
    /// <see cref="AttachmentIds"/>) (ADR 0004 §B.1 — additive, delta-detected,
    /// idempotent, no seed reset; ADR 0034, C-ATT·5).
    /// </summary>
    public IReadOnlyList<string> AttachmentIds { get; set; } = [];

    // ADR 0308 D4 acted-by ADD (ADR 0004 §B.1 additive — the 6th additive
    // PostReply field after ADR 0016's Modified, ADR 0018's LanguageCode,
    // ADR 0024's DeletedAt, RC's ImageIds, ATT's AttachmentIds):
    /// <summary>
    /// The helper subject id that <b>acted</b> for <see cref="AuthorId"/>
    /// (ADR 0308 D4 — the display contract's write side; the render is the
    /// follow-on <c>_Byline</c> unit, this field is the storage half).
    /// <c>null</c> by default — no acting-as switch is set, so the replier is
    /// themself (the thin-token invariant, ADR 0308 D9 + ADR 0001 §B: the
    /// acting-as state is read from the per-request <c>IActingAsContext</c>,
    /// never from an identity claim). Written **only** by the batch-1 reply
    /// write lane (<see cref="PostService.CreateReplyAsync"/>, the single
    /// lane-neutral reply method shared by the community and group-post lanes)
    /// while a helper acts for a managed account; it records the pair
    /// alongside <see cref="AuthorId"/> (the managed account the reply is
    /// attributed to). Additive — Marten's schema builder picks up the new
    /// field on the existing doc-type surface (ADR 0004 §B.1); no seed reset,
    /// no schema-file change.
    /// </summary>
    public string? ActedById { get; set; }
}
