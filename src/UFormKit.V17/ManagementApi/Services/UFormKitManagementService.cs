using System.Net;
using System.Reflection;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Persistence.Querying;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.AuthorizationStatus;
using Umbraco.Extensions;
using UFormKit.Helpers;
using UFormKit.ManagementApi.Models;
using UFormKit.Models;

namespace UFormKit.ManagementApi.Services;

public enum UFormKitOperationStatus
{
    Success,
    FormNotFound,
    FolderNotFound,
    FolderRequired,
    SubmissionNotFound,
    RedirectPageNotFound,
    SaveFailed,
    PublishFailed,
    DeleteFailed,
    InvalidPaging,
    Forbidden,
    TooManySubmissions,
    InvalidName,
}

public sealed record UFormKitResult<T>(UFormKitOperationStatus Status, T? Value = default, string? Message = null)
{
    public bool Success => Status == UFormKitOperationStatus.Success;

    public static UFormKitResult<T> Ok(T value) => new(UFormKitOperationStatus.Success, value);

    public static UFormKitResult<T> Fail(UFormKitOperationStatus status, string message) => new(status, default, message);
}

/// <summary>
///     Forms, folders and submissions are ordinary Umbraco documents (see <see cref="UFormKitAliases" />).
///     This service is the only place that knows how they map to the API models.
/// </summary>
/// <remarks>
///     Every method takes the calling user and checks their content permissions (start nodes and
///     per-node permissions) on the documents it touches, like Umbraco's own content services.
/// </remarks>
public interface IUFormKitManagementService
{
    UFormKitInfoResponseModel GetInfo();

    Task<IReadOnlyList<FormFolderResponseModel>> GetFoldersAsync(IUser user);

    Task<UFormKitResult<FormFolderResponseModel>> CreateFolderAsync(string name, IUser user);

    Task<UFormKitResult<(IReadOnlyList<FormSummaryResponseModel> Items, long Total)>> GetFormsAsync(int skip, int take, Guid? folderId, string? filter, IUser user);

    Task<UFormKitResult<FormResponseModel>> GetFormAsync(Guid id, IUser user);

    Task<UFormKitResult<FormResponseModel>> CreateFormAsync(CreateFormRequestModel request, IUser user);

    Task<UFormKitResult<FormResponseModel>> UpdateFormAsync(Guid id, UpdateFormRequestModel request, IUser user);

    Task<UFormKitResult<FormResponseModel>> PublishFormAsync(Guid id, IUser user);

    TemplateValidationResponseModel ValidateTemplate(ValidateTemplateRequestModel request);

    Task<UFormKitResult<TemplateValidationResponseModel>> ValidateFormAsync(Guid id, IUser user);

    Task<UFormKitResult<(IReadOnlyList<SubmissionResponseModel> Items, long Total)>> GetSubmissionsAsync(Guid formId, int skip, int take, DateTime? from, DateTime? to, IUser user);

    Task<UFormKitResult<SubmissionResponseModel>> GetSubmissionAsync(Guid id, IUser user);

    Task<UFormKitResult<IReadOnlyList<SubmissionResponseModel>>> GetAllSubmissionsAsync(Guid formId, DateTime? from, DateTime? to, IUser user);

    Task<UFormKitResult<bool>> DeleteSubmissionAsync(Guid id, IUser user);

    Task<UFormKitResult<PurgeSubmissionsResponseModel>> PurgeSubmissionsAsync(Guid formId, DateTime olderThan, bool dryRun, IUser user);
}

public class UFormKitManagementService : IUFormKitManagementService
{
    /// <summary>Version of the UFormKit Management API contract. Bump the major on breaking changes.</summary>
    public const string ApiVersion = "1.0";

    private const int BatchSize = 500;

    /// <summary>Most submissions one export returns; narrow the date range for more.</summary>
    public const int MaxExportSubmissions = 5000;

    private readonly IContentService _contentService;
    private readonly IContentTypeService _contentTypeService;
    private readonly ICoreScopeProvider _scopeProvider;
    private readonly IContentPermissionService _contentPermissionService;

    public UFormKitManagementService(
        IContentService contentService,
        IContentTypeService contentTypeService,
        ICoreScopeProvider scopeProvider,
        IContentPermissionService contentPermissionService)
    {
        _contentService = contentService;
        _contentTypeService = contentTypeService;
        _scopeProvider = scopeProvider;
        _contentPermissionService = contentPermissionService;
    }

    public UFormKitInfoResponseModel GetInfo()
    {
        var informational = typeof(UFormKitManagementService).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;

        return new UFormKitInfoResponseModel
        {
            PackageVersion = informational.Split('+')[0],
            ApiVersion = ApiVersion,
        };
    }

    // ---------------------------------------------------------------- folders

    public async Task<IReadOnlyList<FormFolderResponseModel>> GetFoldersAsync(IUser user) =>
        (await WhereAllowedAsync(user, GetAllOfType(UFormKitAliases.FolderType), ActionBrowse.ActionLetter))
            .Select(folder => new FormFolderResponseModel
            {
                Id = folder.Key,
                Name = folder.Name ?? string.Empty,
                FormCount = (int)_contentService.CountChildren(folder.Id, UFormKitAliases.FormType),
            })
            .ToList();

    public async Task<UFormKitResult<FormFolderResponseModel>> CreateFolderAsync(string name, IUser user)
    {
        // Folders go at the content root and are published straight away.
        var rootAccess = await _contentPermissionService.AuthorizeRootAccessAsync(user, new HashSet<string> { ActionNew.ActionLetter, ActionPublish.ActionLetter });
        if (rootAccess != ContentAuthorizationStatus.Success)
        {
            return UFormKitResult<FormFolderResponseModel>.Fail(UFormKitOperationStatus.Forbidden, "You don't have permission to create and publish documents at the content root.");
        }

        var folder = _contentService.Create(name, Constants.System.Root, UFormKitAliases.FolderType, user.Id);
        if (!_contentService.Save(folder, user.Id).Success)
        {
            return UFormKitResult<FormFolderResponseModel>.Fail(UFormKitOperationStatus.SaveFailed, "The folder could not be saved.");
        }

        // Folders hold no front-end content, but an unpublished parent blocks publishing its forms.
        var publish = _contentService.Publish(folder, new[] { "*" }, user.Id);
        if (!publish.Success)
        {
            return UFormKitResult<FormFolderResponseModel>.Fail(UFormKitOperationStatus.PublishFailed, $"The folder {folder.Key} was saved but could not be published: {publish.Result}.");
        }

        return UFormKitResult<FormFolderResponseModel>.Ok(new FormFolderResponseModel { Id = folder.Key, Name = folder.Name ?? name });
    }

    // ---------------------------------------------------------------- forms

    public async Task<UFormKitResult<(IReadOnlyList<FormSummaryResponseModel> Items, long Total)>> GetFormsAsync(int skip, int take, Guid? folderId, string? filter, IUser user)
    {
        if (!TryGetPage(skip, take, out _, out _))
        {
            return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Fail(UFormKitOperationStatus.InvalidPaging, "take must be 1-1000 and skip a non-negative multiple of take.");
        }

        var query = _scopeProvider.CreateQuery<IContent>().Where(x => x.Trashed == false);

        IEnumerable<IContent> forms;
        if (folderId.HasValue)
        {
            var folder = GetOfType(folderId.Value, UFormKitAliases.FolderType);
            if (folder is null)
            {
                return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Fail(UFormKitOperationStatus.FolderNotFound, $"No UForm Kit folder with id {folderId}.");
            }

            if (!await IsAllowedAsync(user, folder, ActionBrowse.ActionLetter))
            {
                return Forbidden<(IReadOnlyList<FormSummaryResponseModel>, long)>("browse", folder);
            }

            forms = _contentService.GetPagedChildren(folder.Id, 0, int.MaxValue, out _, query, Ordering.By("name"))
                .Where(x => x.ContentType.Alias == UFormKitAliases.FormType);
        }
        else
        {
            forms = GetAllOfType(UFormKitAliases.FormType, query);
        }

        // Match the name in memory: a SQL LIKE would treat % and _ in the filter as wildcards.
        // All forms are read anyway, because permissions are checked per form before paging.
        if (!string.IsNullOrWhiteSpace(filter))
        {
            forms = forms.Where(x => x.Name?.Contains(filter.Trim(), StringComparison.OrdinalIgnoreCase) == true);
        }

        // Filter by the user's permissions before paging, so pages and the total only count forms they can see.
        var allowed = await WhereAllowedAsync(user, forms, ActionBrowse.ActionLetter);
        var items = allowed
            .Skip(skip)
            .Take(take)
            .Select(form => MapSummary(form, new FormSummaryResponseModel()))
            .ToList();

        return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Ok((items, allowed.Count));
    }

    public async Task<UFormKitResult<FormResponseModel>> GetFormAsync(Guid id, IUser user)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<FormResponseModel>(id);
        }

        return await IsAllowedAsync(user, form, ActionBrowse.ActionLetter)
            ? UFormKitResult<FormResponseModel>.Ok(MapForm(form))
            : Forbidden<FormResponseModel>("browse", form);
    }

    public async Task<UFormKitResult<FormResponseModel>> CreateFormAsync(CreateFormRequestModel request, IUser user)
    {
        IContent? folder;
        if (request.FolderId.HasValue)
        {
            folder = GetOfType(request.FolderId.Value, UFormKitAliases.FolderType);
            if (folder is null)
            {
                return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.FolderNotFound, $"No UForm Kit folder with id {request.FolderId}.");
            }
        }
        else
        {
            var folders = await WhereAllowedAsync(user, GetAllOfType(UFormKitAliases.FolderType), ActionBrowse.ActionLetter);
            if (folders.Count != 1)
            {
                return UFormKitResult<FormResponseModel>.Fail(
                    UFormKitOperationStatus.FolderRequired,
                    folders.Count == 0
                        ? "There is no UForm Kit folder you can access. Create one first, then create the form in it."
                        : $"There are {folders.Count} UForm Kit folders. Pass folderId to choose one.");
            }

            folder = folders[0];
        }

        // A new form gets its permissions from the folder it is created in.
        if (!await IsAllowedAsync(user, folder, ActionNew.ActionLetter))
        {
            return Forbidden<FormResponseModel>("create forms in", folder);
        }

        if (request.Publish && !await IsAllowedAsync(user, folder, ActionPublish.ActionLetter))
        {
            return Forbidden<FormResponseModel>("publish forms in", folder);
        }

        var form = _contentService.Create(request.Name, folder.Key, UFormKitAliases.FormType, user.Id);

        form.SetValue(UFormKitAliases.Form.Template, UFormKitFormDefaults.Template);
        if (request.Template is null)
        {
            foreach (var (alias, value) in UFormKitFormDefaults.StarterMail)
            {
                form.SetValue(alias, value);
            }
        }

        foreach (var (alias, value) in UFormKitFormDefaults.Messages)
        {
            form.SetValue(alias, value);
        }

        var applied = ApplyChanges(form, request.Template, request.Mail, request.Messages, request.Settings, user);
        if (!applied.Success)
        {
            return applied;
        }

        var created = SaveAndMaybePublish(form, request.Publish, user.Id);
        if (created.Status == UFormKitOperationStatus.PublishFailed)
        {
            // The form exists now; a retry of the create would make a duplicate.
            return UFormKitResult<FormResponseModel>.Fail(
                UFormKitOperationStatus.PublishFailed,
                $"{created.Message} The form was created with id {form.Key}: fix it with an update of that form (and publish it), do not create it again.");
        }

        return created;
    }

    public async Task<UFormKitResult<FormResponseModel>> UpdateFormAsync(Guid id, UpdateFormRequestModel request, IUser user)
    {
        if (request.Name is not null && string.IsNullOrWhiteSpace(request.Name))
        {
            return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.InvalidName, "name cannot be blank. Omit it to keep the current name.");
        }

        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<FormResponseModel>(id);
        }

        if (!await IsAllowedAsync(user, form, ActionUpdate.ActionLetter))
        {
            return Forbidden<FormResponseModel>("update", form);
        }

        if (request.Publish && !await IsAllowedAsync(user, form, ActionPublish.ActionLetter))
        {
            return Forbidden<FormResponseModel>("publish", form);
        }

        if (request.Name is not null)
        {
            form.Name = request.Name.Trim();
        }

        var applied = ApplyChanges(form, request.Template, request.Mail, request.Messages, request.Settings, user);
        if (!applied.Success)
        {
            return applied;
        }

        return SaveAndMaybePublish(form, request.Publish, user.Id);
    }

    public async Task<UFormKitResult<FormResponseModel>> PublishFormAsync(Guid id, IUser user)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<FormResponseModel>(id);
        }

        return await IsAllowedAsync(user, form, ActionPublish.ActionLetter)
            ? Publish(form, user.Id)
            : Forbidden<FormResponseModel>("publish", form);
    }

    public TemplateValidationResponseModel ValidateTemplate(ValidateTemplateRequestModel request)
    {
        var mail = request.Mail ?? new FormMailModel();
        return MapValidation(TemplateValidator.Validate(new TemplateValidationInput
        {
            Template = request.Template,
            To = mail.To,
            From = mail.From,
            Subject = mail.Subject,
            MessageBody = mail.MessageBody,
            ReplyTo = mail.ReplyTo,
            Cc = mail.Cc,
            Bcc = mail.Bcc,
            FileAttachments = mail.FileAttachments,
            // A draft may not have mail settings yet; only flag missing ones when some were given.
            CheckRequiredMailFields = request.Mail is not null,
        }));
    }

    public async Task<UFormKitResult<TemplateValidationResponseModel>> ValidateFormAsync(Guid id, IUser user)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<TemplateValidationResponseModel>(id);
        }

        if (!await IsAllowedAsync(user, form, ActionBrowse.ActionLetter))
        {
            return Forbidden<TemplateValidationResponseModel>("browse", form);
        }

        return UFormKitResult<TemplateValidationResponseModel>.Ok(MapValidation(TemplateValidator.Validate(new TemplateValidationInput
        {
            Template = Get(form, UFormKitAliases.Form.Template),
            To = Get(form, UFormKitAliases.Form.To),
            From = Get(form, UFormKitAliases.Form.From),
            Subject = Get(form, UFormKitAliases.Form.Subject),
            MessageBody = Get(form, UFormKitAliases.Form.MessageBody),
            ReplyTo = Get(form, UFormKitAliases.Form.ReplyTo),
            Cc = Get(form, UFormKitAliases.Form.Cc),
            Bcc = Get(form, UFormKitAliases.Form.Bcc),
            FileAttachments = Get(form, UFormKitAliases.Form.FileAttachments),
            CheckRequiredMailFields = true,
        })));
    }

    // ---------------------------------------------------------------- submissions

    public async Task<UFormKitResult<(IReadOnlyList<SubmissionResponseModel> Items, long Total)>> GetSubmissionsAsync(Guid formId, int skip, int take, DateTime? from, DateTime? to, IUser user)
    {
        if (!TryGetPage(skip, take, out var pageIndex, out var pageSize))
        {
            return UFormKitResult<(IReadOnlyList<SubmissionResponseModel>, long)>.Fail(UFormKitOperationStatus.InvalidPaging, "take must be 1-1000 and skip a non-negative multiple of take.");
        }

        var form = GetOfType(formId, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<(IReadOnlyList<SubmissionResponseModel>, long)>(formId);
        }

        if (!await IsAllowedAsync(user, form, ActionBrowse.ActionLetter))
        {
            return Forbidden<(IReadOnlyList<SubmissionResponseModel>, long)>("browse", form);
        }

        var items = _contentService
            .GetPagedChildren(form.Id, pageIndex, pageSize, out var total, SubmissionQuery(from, to, null), NewestFirst())
            .Select(s => MapSubmission(s, form.Key))
            .ToList();

        return UFormKitResult<(IReadOnlyList<SubmissionResponseModel>, long)>.Ok((items, total));
    }

    public async Task<UFormKitResult<SubmissionResponseModel>> GetSubmissionAsync(Guid id, IUser user)
    {
        var submission = GetOfType(id, UFormKitAliases.SubmissionType);
        if (submission is null)
        {
            return SubmissionNotFound<SubmissionResponseModel>(id);
        }

        if (!await IsAllowedAsync(user, submission, ActionBrowse.ActionLetter))
        {
            return Forbidden<SubmissionResponseModel>("browse", submission);
        }

        var form = _contentService.GetById(submission.ParentId);
        return UFormKitResult<SubmissionResponseModel>.Ok(MapSubmission(submission, form?.Key ?? Guid.Empty));
    }

    public async Task<UFormKitResult<IReadOnlyList<SubmissionResponseModel>>> GetAllSubmissionsAsync(Guid formId, DateTime? from, DateTime? to, IUser user)
    {
        var form = GetOfType(formId, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<IReadOnlyList<SubmissionResponseModel>>(formId);
        }

        if (!await IsAllowedAsync(user, form, ActionBrowse.ActionLetter))
        {
            return Forbidden<IReadOnlyList<SubmissionResponseModel>>("browse", form);
        }

        _contentService.GetPagedChildren(form.Id, 0, 1, out var count, SubmissionQuery(from, to, null));
        if (count > MaxExportSubmissions)
        {
            return UFormKitResult<IReadOnlyList<SubmissionResponseModel>>.Fail(
                UFormKitOperationStatus.TooManySubmissions,
                $"The form has {count} submissions in that range; an export returns at most {MaxExportSubmissions}. Narrow it with from and to, or page with the submission list.");
        }

        var result = new List<SubmissionResponseModel>();
        long pageIndex = 0;
        long total;
        do
        {
            var page = _contentService.GetPagedChildren(form.Id, pageIndex++, BatchSize, out total, SubmissionQuery(from, to, null), NewestFirst());
            result.AddRange(page.Select(s => MapSubmission(s, form.Key)));
        }
        while (pageIndex * BatchSize < total);

        return UFormKitResult<IReadOnlyList<SubmissionResponseModel>>.Ok(result);
    }

    public async Task<UFormKitResult<bool>> DeleteSubmissionAsync(Guid id, IUser user)
    {
        var submission = GetOfType(id, UFormKitAliases.SubmissionType);
        if (submission is null)
        {
            return SubmissionNotFound<bool>(id);
        }

        if (!await IsAllowedAsync(user, submission, ActionDelete.ActionLetter))
        {
            return Forbidden<bool>("delete", submission);
        }

        return _contentService.MoveToRecycleBin(submission, user.Id).Success
            ? UFormKitResult<bool>.Ok(true)
            : UFormKitResult<bool>.Fail(UFormKitOperationStatus.DeleteFailed, "The submission could not be moved to the recycle bin.");
    }

    public async Task<UFormKitResult<PurgeSubmissionsResponseModel>> PurgeSubmissionsAsync(Guid formId, DateTime olderThan, bool dryRun, IUser user)
    {
        var form = GetOfType(formId, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<PurgeSubmissionsResponseModel>(formId);
        }

        // Submissions inherit their permissions from the form.
        var permission = dryRun ? ActionBrowse.ActionLetter : ActionDelete.ActionLetter;
        if (!await IsAllowedAsync(user, form, permission))
        {
            return Forbidden<PurgeSubmissionsResponseModel>(dryRun ? "browse" : "delete submissions of", form);
        }

        var query = SubmissionQuery(null, null, olderThan);
        if (dryRun)
        {
            _contentService.GetPagedChildren(form.Id, 0, 1, out var wouldDelete, query);
            return UFormKitResult<PurgeSubmissionsResponseModel>.Ok(new PurgeSubmissionsResponseModel { FormId = formId, Count = (int)wouldDelete, DryRun = true });
        }

        // Always read page 0: every batch moved to the recycle bin drops out of the next read.
        var deleted = 0;
        while (true)
        {
            var batch = _contentService.GetPagedChildren(form.Id, 0, BatchSize, out _, query).ToList();
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var submission in batch)
            {
                if (!_contentService.MoveToRecycleBin(submission, user.Id).Success)
                {
                    return UFormKitResult<PurgeSubmissionsResponseModel>.Fail(
                        UFormKitOperationStatus.DeleteFailed,
                        $"Stopped after {deleted} submissions: submission {submission.Key} could not be moved to the recycle bin.");
                }

                deleted++;
            }
        }

        return UFormKitResult<PurgeSubmissionsResponseModel>.Ok(new PurgeSubmissionsResponseModel { FormId = formId, Count = deleted, DryRun = false });
    }

    // ---------------------------------------------------------------- permissions

    private async Task<bool> IsAllowedAsync(IUser user, IContent content, string permission) =>
        await _contentPermissionService.AuthorizeAccessAsync(user, content.Key, permission) == ContentAuthorizationStatus.Success;

    private async Task<List<IContent>> WhereAllowedAsync(IUser user, IEnumerable<IContent> items, string permission)
    {
        var allowed = new List<IContent>();
        foreach (var item in items)
        {
            if (await IsAllowedAsync(user, item, permission))
            {
                allowed.Add(item);
            }
        }

        return allowed;
    }

    private static UFormKitResult<T> Forbidden<T>(string action, IContent content) =>
        UFormKitResult<T>.Fail(UFormKitOperationStatus.Forbidden, $"You don't have permission to {action} document {content.Key}.");

    /// <summary>
    ///     Two existing UFormKit features reach beyond the form: <c>query:</c> options run SQL on the site
    ///     database and show the results on the public page, and file attachment paths can name any file
    ///     the site can read. Only administrators may add either through the API; values already on the
    ///     form can be sent back unchanged.
    /// </summary>
    private static string? ServerAccessProblem(IContent form, string? template, string? fileAttachments)
    {
        if (template is not null)
        {
            var existing = TemplateValidator.DatabaseQueries(TemplateValidator.ScanTags(Get(form, UFormKitAliases.Form.Template) ?? string.Empty)).ToHashSet();
            if (TemplateValidator.DatabaseQueries(TemplateValidator.ScanTags(template)).Any(q => !existing.Contains(q)))
            {
                return "Only administrators can add select options loaded with \"query:\", because they run SQL on the site database.";
            }
        }

        if (fileAttachments is not null)
        {
            var existing = TemplateValidator.AttachmentPathsOutsideWebRoot(Get(form, UFormKitAliases.Form.FileAttachments)).ToHashSet();
            if (TemplateValidator.AttachmentPathsOutsideWebRoot(fileAttachments).Any(p => !existing.Contains(p)))
            {
                return "Only administrators can attach files from outside the website's web root (rooted, drive or UNC paths, or paths with \"..\"). Use a path relative to the web root, such as media/brochure.pdf.";
            }
        }

        return null;
    }

    // ---------------------------------------------------------------- helpers

    private static bool TryGetPage(int skip, int take, out long pageIndex, out int pageSize)
    {
        pageIndex = 0;
        pageSize = take;
        if (skip < 0 || take <= 0 || take > 1000 || skip % take != 0)
        {
            return false;
        }

        pageIndex = skip / take;
        return true;
    }

    private IContent? GetOfType(Guid key, string contentTypeAlias)
    {
        var content = _contentService.GetById(key);
        return content is not null && !content.Trashed && content.ContentType.Alias == contentTypeAlias ? content : null;
    }

    private IEnumerable<IContent> GetAllOfType(string contentTypeAlias, IQuery<IContent>? query = null)
    {
        var contentType = _contentTypeService.Get(contentTypeAlias);
        if (contentType is null)
        {
            return Enumerable.Empty<IContent>();
        }

        query ??= _scopeProvider.CreateQuery<IContent>().Where(x => x.Trashed == false);
        return _contentService.GetPagedOfType(contentType.Id, 0, int.MaxValue, out _, query, Ordering.By("name"));
    }

    /// <remarks>Umbraco 17 stores dates in UTC; callers pass UTC values.</remarks>
    private IQuery<IContent> SubmissionQuery(DateTime? from, DateTime? to, DateTime? before)
    {
        var query = _scopeProvider.CreateQuery<IContent>().Where(x => x.Trashed == false);
        if (from.HasValue)
        {
            var value = from.Value;
            query = query.Where(x => x.CreateDate >= value);
        }

        if (to.HasValue)
        {
            var value = to.Value;
            query = query.Where(x => x.CreateDate <= value);
        }

        if (before.HasValue)
        {
            var value = before.Value;
            query = query.Where(x => x.CreateDate < value);
        }

        return query;
    }

    private static Ordering NewestFirst() => Ordering.By("createDate", Direction.Descending);

    private UFormKitResult<FormResponseModel> ApplyChanges(IContent form, string? template, FormMailModel? mail, FormMessagesModel? messages, FormSettingsModel? settings, IUser user)
    {
        if (!user.IsAdmin() && ServerAccessProblem(form, template, mail?.FileAttachments) is { } problem)
        {
            return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.Forbidden, problem);
        }

        if (template is not null)
        {
            form.SetValue(UFormKitAliases.Form.Template, template);
        }

        if (mail is not null)
        {
            SetIfNotNull(form, UFormKitAliases.Form.To, mail.To);
            SetIfNotNull(form, UFormKitAliases.Form.From, mail.From);
            SetIfNotNull(form, UFormKitAliases.Form.Subject, mail.Subject);
            SetIfNotNull(form, UFormKitAliases.Form.Cc, mail.Cc);
            SetIfNotNull(form, UFormKitAliases.Form.Bcc, mail.Bcc);
            SetIfNotNull(form, UFormKitAliases.Form.ReplyTo, mail.ReplyTo);
            SetIfNotNull(form, UFormKitAliases.Form.MessageBody, mail.MessageBody);
            SetIfNotNull(form, UFormKitAliases.Form.FileAttachments, mail.FileAttachments);
            SetIfNotNull(form, UFormKitAliases.Form.UseHtmlContentType, mail.UseHtmlContentType);
            SetIfNotNull(form, UFormKitAliases.Form.ExcludeLinesWithBlankMailTags, mail.ExcludeLinesWithBlankMailTags);
            SetIfNotNull(form, UFormKitAliases.Form.ExcludeLinks, mail.ExcludeLinks);
        }

        if (messages is not null)
        {
            foreach (var (alias, accessor) in MessageMap)
            {
                SetIfNotNull(form, alias, accessor.Get(messages));
            }
        }

        if (settings is not null)
        {
            SetIfNotNull(form, UFormKitAliases.Form.UseRecaptcha, settings.UseRecaptcha);
            SetIfNotNull(form, UFormKitAliases.Form.UseHoneypot, settings.UseHoneypot);
            SetIfNotNull(form, UFormKitAliases.Form.UseCloudflareTurnstile, settings.UseCloudflareTurnstile);
            SetIfNotNull(form, UFormKitAliases.Form.DoNotStoreData, settings.DoNotStoreData);
            SetIfNotNull(form, UFormKitAliases.Form.DemoMode, settings.DemoMode);
            SetIfNotNull(form, UFormKitAliases.Form.BlockIpAddresses, settings.BlockIpAddresses);

            if (settings.ClearRedirectToPage == true)
            {
                form.SetValue(UFormKitAliases.Form.RedirectToPage, null);
            }
            else if (settings.RedirectToPageId.HasValue)
            {
                var page = _contentService.GetById(settings.RedirectToPageId.Value);
                if (page is null || page.Trashed)
                {
                    return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.RedirectPageNotFound, $"No document with id {settings.RedirectToPageId} to redirect to.");
                }

                form.SetValue(UFormKitAliases.Form.RedirectToPage, Udi.Create(Constants.UdiEntityType.Document, page.Key).ToString());
            }
        }

        return UFormKitResult<FormResponseModel>.Ok(null!);
    }

    private UFormKitResult<FormResponseModel> SaveAndMaybePublish(IContent form, bool publish, int userId)
    {
        if (!_contentService.Save(form, userId).Success)
        {
            return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.SaveFailed, "The form could not be saved.");
        }

        return publish ? Publish(form, userId) : UFormKitResult<FormResponseModel>.Ok(MapForm(form));
    }

    private UFormKitResult<FormResponseModel> Publish(IContent form, int userId)
    {
        var result = _contentService.Publish(form, new[] { "*" }, userId);
        if (!result.Success)
        {
            var invalid = result.InvalidProperties?.Select(p => p.Alias).ToList() ?? new List<string>();
            var detail = invalid.Count > 0 ? $" Missing or invalid properties: {string.Join(", ", invalid)}." : string.Empty;
            return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.PublishFailed, $"Form {form.Key} was saved but not published ({result.Result}).{detail}");
        }

        return UFormKitResult<FormResponseModel>.Ok(MapForm(_contentService.GetById(form.Key) ?? form));
    }

    private static UFormKitResult<T> FormNotFound<T>(Guid id) =>
        UFormKitResult<T>.Fail(UFormKitOperationStatus.FormNotFound, $"No UForm Kit form with id {id}.");

    private static UFormKitResult<T> SubmissionNotFound<T>(Guid id) =>
        UFormKitResult<T>.Fail(UFormKitOperationStatus.SubmissionNotFound, $"No submission with id {id}.");

    private static void SetIfNotNull(IContent content, string alias, string? value)
    {
        if (value is not null)
        {
            content.SetValue(alias, value);
        }
    }

    private static void SetIfNotNull(IContent content, string alias, bool? value)
    {
        if (value.HasValue)
        {
            content.SetValue(alias, value.Value);
        }
    }

    private static string? Get(IContent content, string alias) => content.GetValue<string>(alias);

    private static bool GetBool(IContent content, string alias) => content.GetValue<bool>(alias);

    private T MapSummary<T>(IContent form, T model) where T : FormSummaryResponseModel
    {
        var parent = form.ParentId > 0 ? _contentService.GetById(form.ParentId) : null;
        model.Id = form.Key;
        model.Name = form.Name ?? string.Empty;
        model.FolderId = parent?.Key;
        model.IsPublished = form.Published;
        model.CreateDate = form.CreateDate;
        model.UpdateDate = form.UpdateDate;
        model.SubmissionCount = (int)_contentService.CountChildren(form.Id, UFormKitAliases.SubmissionType);
        return model;
    }

    private FormResponseModel MapForm(IContent form)
    {
        var model = MapSummary(form, new FormResponseModel());
        var template = Get(form, UFormKitAliases.Form.Template) ?? string.Empty;

        model.HasUnpublishedChanges = form.Published && form.Edited;
        model.Template = template;
        model.Tags = TemplateValidator.ScanTags(template).Select(MapTag).ToList();
        model.RenderSnippet = $"@await Component.InvokeAsync(\"UForm\", new {{ id = \"{form.Key}\" }})";

        model.Mail = new FormMailModel
        {
            To = Get(form, UFormKitAliases.Form.To),
            From = Get(form, UFormKitAliases.Form.From),
            Subject = Get(form, UFormKitAliases.Form.Subject),
            Cc = Get(form, UFormKitAliases.Form.Cc),
            Bcc = Get(form, UFormKitAliases.Form.Bcc),
            ReplyTo = Get(form, UFormKitAliases.Form.ReplyTo),
            MessageBody = Get(form, UFormKitAliases.Form.MessageBody),
            FileAttachments = Get(form, UFormKitAliases.Form.FileAttachments),
            UseHtmlContentType = GetBool(form, UFormKitAliases.Form.UseHtmlContentType),
            ExcludeLinesWithBlankMailTags = GetBool(form, UFormKitAliases.Form.ExcludeLinesWithBlankMailTags),
            ExcludeLinks = GetBool(form, UFormKitAliases.Form.ExcludeLinks),
        };

        model.Messages = new FormMessagesModel();
        foreach (var (alias, accessor) in MessageMap)
        {
            accessor.Set(model.Messages, Get(form, alias));
        }

        var redirect = Get(form, UFormKitAliases.Form.RedirectToPage);
        model.Settings = new FormSettingsModel
        {
            UseRecaptcha = GetBool(form, UFormKitAliases.Form.UseRecaptcha),
            UseHoneypot = GetBool(form, UFormKitAliases.Form.UseHoneypot),
            UseCloudflareTurnstile = GetBool(form, UFormKitAliases.Form.UseCloudflareTurnstile),
            DoNotStoreData = GetBool(form, UFormKitAliases.Form.DoNotStoreData),
            DemoMode = GetBool(form, UFormKitAliases.Form.DemoMode),
            BlockIpAddresses = Get(form, UFormKitAliases.Form.BlockIpAddresses),
            RedirectToPageId = !string.IsNullOrEmpty(redirect) && UdiParser.TryParse(redirect, out GuidUdi? udi) ? udi!.Guid : null,
        };

        return model;
    }

    private static FormTagResponseModel MapTag(ScannedTag tag) => new()
    {
        Type = tag.Type,
        BaseType = tag.BaseType,
        Name = tag.RawName,
        IsRequired = tag.IsRequired(),
        Options = tag.Options.ToList(),
        Values = tag.Values.ToList(),
        Content = string.IsNullOrEmpty(tag.Content) ? null : tag.Content,
    };

    private static TemplateValidationResponseModel MapValidation(TemplateValidationResult result) => new()
    {
        IsValid = result.IsValid,
        Tags = result.Tags.Select(MapTag).ToList(),
        Issues = result.Issues.Select(i => new TemplateValidationIssueModel
        {
            Severity = i.Severity.ToString().ToLowerInvariant(),
            Code = i.Code,
            Message = i.Message,
            Field = i.Field,
        }).ToList(),
    };

    private static SubmissionResponseModel MapSubmission(IContent submission, Guid formKey)
    {
        var message = submission.GetValue<string>(UFormKitAliases.Submission.Message) ?? string.Empty;
        return new SubmissionResponseModel
        {
            Id = submission.Key,
            FormId = formKey,
            CreateDate = submission.CreateDate,
            SentAt = FormatSentAt(submission.GetValue(UFormKitAliases.Submission.SentAt)),
            Message = message,
            MessageText = WebUtility.HtmlDecode(message.Replace("<br />", "\n")),
        };
    }

    /// <summary>
    ///     The sent time is a datetime Label holding the server's local time. Read as a string it is
    ///     formatted with the server culture (12/7/2026 2:32:28 PM), so format it the way it was written.
    /// </summary>
    private static string? FormatSentAt(object? value) => value switch
    {
        DateTime dateTime => dateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
        null => null,
        _ => value.ToString(),
    };

    private sealed record MessageAccessor(Func<FormMessagesModel, string?> Get, Action<FormMessagesModel, string?> Set);

    private static readonly (string Alias, MessageAccessor Accessor)[] MessageMap =
    {
        (UFormKitAliases.Form.SendersMessageSuccess, new(m => m.SendersMessageSuccess, (m, v) => m.SendersMessageSuccess = v)),
        (UFormKitAliases.Form.SendersMessageFailedToSend, new(m => m.SendersMessageFailedToSend, (m, v) => m.SendersMessageFailedToSend = v)),
        (UFormKitAliases.Form.ValidationErrorsOccurred, new(m => m.ValidationErrorsOccurred, (m, v) => m.ValidationErrorsOccurred = v)),
        (UFormKitAliases.Form.ThereAreTermsThatTheSenderMustAccept, new(m => m.ThereAreTermsThatTheSenderMustAccept, (m, v) => m.ThereAreTermsThatTheSenderMustAccept = v)),
        (UFormKitAliases.Form.ThereIsAFieldThatTheSenderMustFillIn, new(m => m.ThereIsAFieldThatTheSenderMustFillIn, (m, v) => m.ThereIsAFieldThatTheSenderMustFillIn = v)),
        (UFormKitAliases.Form.ThereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength, new(m => m.ThereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength, (m, v) => m.ThereIsAFieldWithInputThatIsLongerThanTheMaximumAllowedLength = v)),
        (UFormKitAliases.Form.ThereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength, new(m => m.ThereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength, (m, v) => m.ThereIsAFieldWithInputThatIsShorterThanTheMinimumAllowedLength = v)),
        (UFormKitAliases.Form.UploadingAFileFailsForAnyReason, new(m => m.UploadingAFileFailsForAnyReason, (m, v) => m.UploadingAFileFailsForAnyReason = v)),
        (UFormKitAliases.Form.UploadedFileIsNotAllowedForFileType, new(m => m.UploadedFileIsNotAllowedForFileType, (m, v) => m.UploadedFileIsNotAllowedForFileType = v)),
        (UFormKitAliases.Form.UploadedFileIsTooLarge, new(m => m.UploadedFileIsTooLarge, (m, v) => m.UploadedFileIsTooLarge = v)),
        (UFormKitAliases.Form.DateFormatThatTheSenderEnteredIsInvalid, new(m => m.DateFormatThatTheSenderEnteredIsInvalid, (m, v) => m.DateFormatThatTheSenderEnteredIsInvalid = v)),
        (UFormKitAliases.Form.DateIsEarlierThanMinimumLimit, new(m => m.DateIsEarlierThanMinimumLimit, (m, v) => m.DateIsEarlierThanMinimumLimit = v)),
        (UFormKitAliases.Form.DateIsLaterThanMaximumLimit, new(m => m.DateIsLaterThanMaximumLimit, (m, v) => m.DateIsLaterThanMaximumLimit = v)),
        (UFormKitAliases.Form.NumberFormatThatTheSenderEnteredIsInvalid, new(m => m.NumberFormatThatTheSenderEnteredIsInvalid, (m, v) => m.NumberFormatThatTheSenderEnteredIsInvalid = v)),
        (UFormKitAliases.Form.NumberIsSmallerThanMinimumLimit, new(m => m.NumberIsSmallerThanMinimumLimit, (m, v) => m.NumberIsSmallerThanMinimumLimit = v)),
        (UFormKitAliases.Form.NumberIsLargerThanMaximumLimit, new(m => m.NumberIsLargerThanMaximumLimit, (m, v) => m.NumberIsLargerThanMaximumLimit = v)),
        (UFormKitAliases.Form.EmailAddressThatTheSenderEnteredIsInvalid, new(m => m.EmailAddressThatTheSenderEnteredIsInvalid, (m, v) => m.EmailAddressThatTheSenderEnteredIsInvalid = v)),
        (UFormKitAliases.Form.UrlThatTheSenderEnteredIsInvalid, new(m => m.UrlThatTheSenderEnteredIsInvalid, (m, v) => m.UrlThatTheSenderEnteredIsInvalid = v)),
        (UFormKitAliases.Form.TelephoneNumberThatTheSenderEnteredIsInvalid, new(m => m.TelephoneNumberThatTheSenderEnteredIsInvalid, (m, v) => m.TelephoneNumberThatTheSenderEnteredIsInvalid = v)),
    };
}
