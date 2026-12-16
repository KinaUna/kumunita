namespace Kumunita.Core.Authorization;

/// <summary>
/// The one shared acting-as authorship seam (IMPROVE-SOCIETY fix round;
/// ADR 0308 D3/D4/D9): resolves the acting-as author pair
/// <c>(AuthorId, ActedById)</c> and enforces the live grant's scope via
/// <see cref="UserInfo.IUserInfoService.CanActForAsync"/>. It replaces the
/// private <c>ResolveActedById</c> copies scattered across Core services —
/// the copies record the pair but trust the Web layer's authorization gate
/// instead of checking the live grant at the write seam (invariant C-4: the
/// grant is re-resolved from the live rows on every call, so a revoked grant
/// refuses on the very next call).
/// </summary>
public interface IActingAuthorship
{
    /// <summary>The resolved acting-as author pair.</summary>
    /// <param name="AuthorId">While acting: the managed account (ADR 0308 D4
    /// as written — the managed account is the author). Not acting: the actor.</param>
    /// <param name="ActedById">While acting: the helper (recorded as having
    /// acted). Not acting: <c>null</c>.</param>
    readonly record struct AuthorPair(string AuthorId, string? ActedById);

    /// <summary>
    /// Resolve the acting-as author pair for <paramref name="actorId"/>
    /// performing <paramref name="actionId"/> (a closed helper action id from
    /// <see cref="UserInfo.HelperScope"/>):
    /// <list type="bullet">
    /// <item><b>not acting</b> (no marker, or the marker equals the actor):
    /// <c>(actor, null)</c> — the thin-token default (ADR 0308 D9).</item>
    /// <item><b>acting and in scope</b> (a live, unexpired, unrevoked grant
    /// owned by the managed account carries the action): <c>(managed,
    /// helper)</c> — the managed account is the author, the helper is recorded
    /// as having acted (ADR 0308 D4 as written).</item>
    /// <item><b>acting and out of scope</b>: throws
    /// <see cref="UnauthorizedAccessException"/>. The refusal is audited by
    /// <see cref="UserInfo.IUserInfoService.CanActForAsync"/> (audit-by-default:
    /// one <c>delegation.resolve</c> row, Outcome Deny, Via Delegation).</item>
    /// </list>
    /// </summary>
    /// <param name="actorId">The signed-in principal the write lane receives.</param>
    /// <param name="actionId">The closed helper action id (never a free string).</param>
    /// <param name="ct">Cancellation.</param>
    Task<AuthorPair> ResolveAsync(string actorId, string actionId, CancellationToken ct = default);

    /// <summary>
    /// The author-only-edit check (the post-edit / reply-edit lanes, ADR
    /// 0014/0016): whether <paramref name="actorId"/> is the author of a
    /// document whose recorded author is <paramref name="docAuthorId"/>. The
    /// comparison is against the **recorded author id** as stored — a plain
    /// identity comparison; the resolved acting-as pair (the write lanes that
    /// consume this seam) decides which value ends up in <c>AuthorId</c> at
    /// write time, so the edit check only
    /// ever needs to know "does this actor match the stored author?" (the
    /// helper edits as the managed account's author through the same stored
    /// <c>AuthorId</c>, never through the marker).
    /// </summary>
    /// <param name="docAuthorId">The document's recorded author id.</param>
    /// <param name="actorId">The signed-in principal asking to edit.</param>
    Task<bool> IsAuthorAsync(string docAuthorId, string actorId);
}