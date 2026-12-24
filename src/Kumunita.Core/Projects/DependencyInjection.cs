using Kumunita.Core.Authorization;
using Kumunita.Core.Localization;
using Kumunita.Core.Mentions;
using Kumunita.Core.Notifications;
using Kumunita.Core.Tags;
using Kumunita.Core.UserInfo;
using Microsoft.Extensions.DependencyInjection;

namespace Kumunita.Core;

/// <summary>
/// C10 (IMPROVE-CODE) — the <c>Projects</c> bounded context's DI registration,
/// extracted from the Core composition root along the <b>module
/// self-registration</b> seam (FACES: <i>Adaptive</i>). Composed by
/// <see cref="ServiceCollectionExtensions.AddKumunitaCore"/>. The Projects
/// bounded context's service seams (M5, ADR 0067) — IProjectService,
/// IBoardService (C08 split, ADR 0287), ITodoService (C08 split). Each composes
/// the same frozen seams. Core stays HTTP-free (ADR 0006-D).
/// </summary>
public static class ProjectsModule
{
    /// <summary>Registers the <c>Projects</c> bounded context's seams.</summary>
    public static IServiceCollection AddProjects(this IServiceCollection services)
    {
        services.AddTransient<Projects.IProjectService>(sp => new Projects.ProjectService(
            sp.GetRequiredService<Marten.IDocumentStore>(),
            sp.GetRequiredService<IAuthorizationService>(),
            sp.GetRequiredService<IUserInfoService>(),
            sp.GetRequiredService<IActingAsContext>(), // ADR 0308 D4 — the acting-as marker (the Web unit's scoped instance; the no-switch default otherwise)
            sp.GetRequiredService<IActingAuthorship>(), // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
            sp.GetRequiredService<INotificationEmitter>(),
            sp.GetRequiredService<ITranslationProvider>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<ITagService>(),
            sp.GetRequiredService<IMentionService>())); // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)

        // IMPROVE-CODE C08 (ADR 0287): the Board and Todo sibling seams, split
        // from IProjectService — each composes the same frozen seams.
        services.AddTransient<Projects.IBoardService>(sp => new Projects.BoardService(
            sp.GetRequiredService<Marten.IDocumentStore>(),
            sp.GetRequiredService<IAuthorizationService>(),
            sp.GetRequiredService<IUserInfoService>(),
            sp.GetRequiredService<IActingAsContext>(), // ADR 0308 D4 — the acting-as marker (the Web unit's scoped instance; the no-switch default otherwise)
            sp.GetRequiredService<IActingAuthorship>(), // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
            sp.GetRequiredService<INotificationEmitter>(),
            sp.GetRequiredService<ITranslationProvider>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<ITagService>(),
            sp.GetRequiredService<IMentionService>())); // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
        // C3-03 (ADR 0293) — the lane / to-do movement seam (the C3-00 named-seam shape; the C08 test-compat facade on BoardService keeps compiling). Registered alongside IBoardService; the Web movement actions code against it directly.
        services.AddTransient<Projects.IBoardLaneService>(sp => new Projects.BoardLaneService(
            sp.GetRequiredService<Marten.IDocumentStore>(),
            sp.GetRequiredService<IAuthorizationService>(),
            sp.GetRequiredService<IUserInfoService>(),
            sp.GetRequiredService<IActingAsContext>(), // ADR 0308 D4 — the acting-as marker (the Web unit's scoped instance; the no-switch default otherwise)
            sp.GetRequiredService<IActingAuthorship>(), // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
            sp.GetRequiredService<INotificationEmitter>(),
            sp.GetRequiredService<ITranslationProvider>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<ITagService>(),
            sp.GetRequiredService<IMentionService>())); // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
        services.AddTransient<Projects.ITodoService>(sp => new Projects.TodoService(
            sp.GetRequiredService<Marten.IDocumentStore>(),
            sp.GetRequiredService<IAuthorizationService>(),
            sp.GetRequiredService<IUserInfoService>(),
            sp.GetRequiredService<IActingAsContext>(), // ADR 0308 D4 — the acting-as marker (the Web unit's scoped instance; the no-switch default otherwise)
            sp.GetRequiredService<IActingAuthorship>(), // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
            sp.GetRequiredService<INotificationEmitter>(),
            sp.GetRequiredService<ITranslationProvider>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<ITagService>(),
            sp.GetRequiredService<IMentionService>())); // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
        // C3-03 (ADR 0293) — the to-do comment-lane seam (the C08 test-compat
        // facade shape; the ITodoService forwarders keep compiling).
        services.AddTransient<Projects.ITodoCommentService>(sp => new Projects.TodoCommentService(
            sp.GetRequiredService<Marten.IDocumentStore>(),
            sp.GetRequiredService<IAuthorizationService>(),
            sp.GetRequiredService<IUserInfoService>(),
            sp.GetRequiredService<IActingAsContext>(), // ADR 0308 D4 — the acting-as marker (the Web unit's scoped instance; the no-switch default otherwise)
            sp.GetRequiredService<IActingAuthorship>(), // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)
            sp.GetRequiredService<INotificationEmitter>(),
            sp.GetRequiredService<ITranslationProvider>(),
            sp.GetRequiredService<ILocalizationService>(),
            sp.GetRequiredService<ITagService>(),
            sp.GetRequiredService<IMentionService>())); // ADR 0308 D4 (the fix round) — the shared acting-as authorship seam (the write lanes resolve the pair through it)

        return services;
    }
}
