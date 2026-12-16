using Kumunita.Core.UserInfo;

namespace Kumunita.Core.Authorization;

/// <summary>
/// The default <see cref="IActingAuthorship"/> implementation (IMPROVE-SOCIETY
/// fix round; ADR 0308 D3/D4/D9): resolves the acting-as author pair
/// from the request-scoped <see cref="IActingAsContext"/> marker and enforces the
/// live grant's scope via <see cref="IUserInfoService.CanActForAsync"/> — the
/// write seam re-checks the grant per call (invariant C-4), it never trusts an
/// earlier gate's decision. The refusal posture (one <c>delegation.resolve</c>
/// audit row, Outcome Deny, Via Delegation) is <see cref="IUserInfoService"/>'s
/// — this seam does not re-implement it.
/// </summary>
public sealed class ActingAuthorship(
    IActingAsContext? actingAs,
    IUserInfoService userInfo) : IActingAuthorship
{
    /// <inheritdoc />
    public async Task<IActingAuthorship.AuthorPair> ResolveAsync(
        string actorId, string actionId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actorId);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionId);

        var marker = actingAs?.ActingAsOwnerId;

        // Not acting: no marker, or the marker names the actor itself — the
        // pair never diverges and the author is themself (the thin-token
        // default, ADR 0308 D9; no marker ⇒ no grant, F01).
        if (string.IsNullOrWhiteSpace(marker)
            || string.Equals(marker, actorId, StringComparison.Ordinal))
        {
            return new IActingAuthorship.AuthorPair(actorId, null);
        }

        // Acting: the live grant's scope is re-resolved per call (invariant
        // C-4). CanActForAsync answers from the live rows and writes the
        // refusal's audit row on a false — this seam turns the false into the
        // refusal exception and never re-implements the audit posture.
        var inScope = await userInfo.CanActForAsync(actorId, marker, actionId)
            .ConfigureAwait(false);
        if (!inScope)
        {
            throw new UnauthorizedAccessException(
                $"The acting-as grant does not carry the action '{actionId}' for managed account '{marker}'.");
        }

        // The FD2 pair (ADR 0308 D4 as written): while acting, AuthorId = the
        // managed account and ActedById = the helper.
        return new IActingAuthorship.AuthorPair(marker, actorId);
    }

    /// <inheritdoc />
    public Task<bool> IsAuthorAsync(string docAuthorId, string actorId)
    {
        // The author-only-edit check compares against the **recorded author
        // id** as stored (ADR 0014/0016): the write lanes (F03–F06) decide
        // which value ends up in AuthorId while acting (the managed account,
        // ADR 0308 D4), so the edit check is a plain identity comparison of
        // the actor against the stored author — never against the marker.
        var same = !string.IsNullOrWhiteSpace(docAuthorId)
            && string.Equals(docAuthorId, actorId, StringComparison.Ordinal);
        return Task.FromResult(same);
    }
}