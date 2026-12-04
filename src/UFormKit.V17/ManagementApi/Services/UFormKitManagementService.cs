using System.Net;
using System.Reflection;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Persistence.Querying;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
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
public interface IUFormKitManagementService
{
    UFormKitInfoResponseModel GetInfo();

    IReadOnlyList<FormFolderResponseModel> GetFolders();

    UFormKitResult<FormFolderResponseModel> CreateFolder(string name, int userId);

    UFormKitResult<(IReadOnlyList<FormSummaryResponseModel> Items, long Total)> GetForms(int skip, int take, Guid? folderId, string? filter);

    FormResponseModel? GetForm(Guid id);

    UFormKitResult<FormResponseModel> CreateForm(CreateFormRequestModel request, int userId);

    UFormKitResult<FormResponseModel> UpdateForm(Guid id, UpdateFormRequestModel request, int userId);

    UFormKitResult<FormResponseModel> PublishForm(Guid id, int userId);

    TemplateValidationResponseModel ValidateTemplate(ValidateTemplateRequestModel request);

    UFormKitResult<TemplateValidationResponseModel> ValidateForm(Guid id);

    UFormKitResult<(IReadOnlyList<SubmissionResponseModel> Items, long Total)> GetSubmissions(Guid formId, int skip, int take, DateTime? from, DateTime? to);

    SubmissionResponseModel? GetSubmission(Guid id);

    UFormKitResult<IReadOnlyList<SubmissionResponseModel>> GetAllSubmissions(Guid formId, DateTime? from, DateTime? to);

    UFormKitResult<bool> DeleteSubmission(Guid id, int userId);

    UFormKitResult<PurgeSubmissionsResponseModel> PurgeSubmissions(Guid formId, DateTime olderThan, bool dryRun, int userId);
}

public class UFormKitManagementService : IUFormKitManagementService
{
    /// <summary>Version of the UFormKit Management API contract. Bump the major on breaking changes.</summary>
    public const string ApiVersion = "1.0";

    private const int BatchSize = 500;

    private readonly IContentService _contentService;
    private readonly IContentTypeService _contentTypeService;
    private readonly ICoreScopeProvider _scopeProvider;

    public UFormKitManagementService(
        IContentService contentService,
        IContentTypeService contentTypeService,
        ICoreScopeProvider scopeProvider)
    {
        _contentService = contentService;
        _contentTypeService = contentTypeService;
        _scopeProvider = scopeProvider;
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

    public IReadOnlyList<FormFolderResponseModel> GetFolders() =>
        GetAllOfType(UFormKitAliases.FolderType)
            .Select(folder => new FormFolderResponseModel
            {
                Id = folder.Key,
                Name = folder.Name ?? string.Empty,
                FormCount = (int)_contentService.CountChildren(folder.Id, UFormKitAliases.FormType),
            })
            .ToList();

    public UFormKitResult<FormFolderResponseModel> CreateFolder(string name, int userId)
    {
        var folder = _contentService.Create(name, Constants.System.Root, UFormKitAliases.FolderType, userId);
        if (!_contentService.Save(folder, userId).Success)
        {
            return UFormKitResult<FormFolderResponseModel>.Fail(UFormKitOperationStatus.SaveFailed, "The folder could not be saved.");
        }

        // Folders hold no front-end content, but an unpublished parent blocks publishing its forms.
        var publish = _contentService.Publish(folder, new[] { "*" }, userId);
        if (!publish.Success)
        {
            return UFormKitResult<FormFolderResponseModel>.Fail(UFormKitOperationStatus.PublishFailed, $"The folder was saved but could not be published: {publish.Result}.");
        }

        return UFormKitResult<FormFolderResponseModel>.Ok(new FormFolderResponseModel { Id = folder.Key, Name = folder.Name ?? name });
    }

    // ---------------------------------------------------------------- forms

    public UFormKitResult<(IReadOnlyList<FormSummaryResponseModel> Items, long Total)> GetForms(int skip, int take, Guid? folderId, string? filter)
    {
        if (!TryGetPage(skip, take, out var pageIndex, out var pageSize))
        {
            return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Fail(UFormKitOperationStatus.InvalidPaging, "take must be 1-1000 and skip a non-negative multiple of take.");
        }

        var query = _scopeProvider.CreateQuery<IContent>().Where(x => x.Trashed == false);
        if (!string.IsNullOrWhiteSpace(filter))
        {
            query = query.Where(x => x.Name!.Contains(filter));
        }

        var ordering = Ordering.By("name");
        IEnumerable<IContent> forms;
        long total;

        if (folderId.HasValue)
        {
            var folder = GetOfType(folderId.Value, UFormKitAliases.FolderType);
            if (folder is null)
            {
                return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Fail(UFormKitOperationStatus.FolderNotFound, $"No UForm Kit folder with id {folderId}.");
            }

            forms = _contentService.GetPagedChildren(folder.Id, pageIndex, pageSize, out total, query, ordering);
        }
        else
        {
            var formType = _contentTypeService.Get(UFormKitAliases.FormType);
            if (formType is null)
            {
                return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Ok((Array.Empty<FormSummaryResponseModel>(), 0));
            }

            forms = _contentService.GetPagedOfType(formType.Id, pageIndex, pageSize, out total, query, ordering);
        }

        var items = forms
            .Where(x => x.ContentType.Alias == UFormKitAliases.FormType)
            .Select(form => MapSummary(form, new FormSummaryResponseModel()))
            .ToList();

        return UFormKitResult<(IReadOnlyList<FormSummaryResponseModel>, long)>.Ok((items, total));
    }

    public FormResponseModel? GetForm(Guid id)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        return form is null ? null : MapForm(form);
    }

    public UFormKitResult<FormResponseModel> CreateForm(CreateFormRequestModel request, int userId)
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
            var folders = GetAllOfType(UFormKitAliases.FolderType).ToList();
            if (folders.Count != 1)
            {
                return UFormKitResult<FormResponseModel>.Fail(
                    UFormKitOperationStatus.FolderRequired,
                    folders.Count == 0
                        ? "The site has no UForm Kit folder. Create one first, then create the form in it."
                        : $"The site has {folders.Count} UForm Kit folders. Pass folderId to choose one.");
            }

            folder = folders[0];
        }

        var form = _contentService.Create(request.Name, folder.Key, UFormKitAliases.FormType, userId);

        var useStarterTemplate = request.Template is null;
        form.SetValue(UFormKitAliases.Form.Template, request.Template ?? UFormKitFormDefaults.Template);
        if (useStarterTemplate)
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

        var applied = ApplyChanges(form, null, request.Mail, request.Messages, request.Settings);
        if (!applied.Success)
        {
            return applied;
        }

        return SaveAndMaybePublish(form, request.Publish, userId);
    }

    public UFormKitResult<FormResponseModel> UpdateForm(Guid id, UpdateFormRequestModel request, int userId)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<FormResponseModel>(id);
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            form.Name = request.Name;
        }

        var applied = ApplyChanges(form, request.Template, request.Mail, request.Messages, request.Settings);
        if (!applied.Success)
        {
            return applied;
        }

        return SaveAndMaybePublish(form, request.Publish, userId);
    }

    public UFormKitResult<FormResponseModel> PublishForm(Guid id, int userId)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<FormResponseModel>(id);
        }

        return Publish(form, userId);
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

    public UFormKitResult<TemplateValidationResponseModel> ValidateForm(Guid id)
    {
        var form = GetOfType(id, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<TemplateValidationResponseModel>(id);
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

    public UFormKitResult<(IReadOnlyList<SubmissionResponseModel> Items, long Total)> GetSubmissions(Guid formId, int skip, int take, DateTime? from, DateTime? to)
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

        var items = _contentService
            .GetPagedChildren(form.Id, pageIndex, pageSize, out var total, SubmissionQuery(from, to, null), NewestFirst())
            .Select(s => MapSubmission(s, form.Key))
            .ToList();

        return UFormKitResult<(IReadOnlyList<SubmissionResponseModel>, long)>.Ok((items, total));
    }

    public SubmissionResponseModel? GetSubmission(Guid id)
    {
        var submission = GetOfType(id, UFormKitAliases.SubmissionType);
        if (submission is null)
        {
            return null;
        }

        var form = _contentService.GetById(submission.ParentId);
        return MapSubmission(submission, form?.Key ?? Guid.Empty);
    }

    public UFormKitResult<IReadOnlyList<SubmissionResponseModel>> GetAllSubmissions(Guid formId, DateTime? from, DateTime? to)
    {
        var form = GetOfType(formId, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<IReadOnlyList<SubmissionResponseModel>>(formId);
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

    public UFormKitResult<bool> DeleteSubmission(Guid id, int userId)
    {
        var submission = GetOfType(id, UFormKitAliases.SubmissionType);
        if (submission is null)
        {
            return UFormKitResult<bool>.Fail(UFormKitOperationStatus.SubmissionNotFound, $"No submission with id {id}.");
        }

        return _contentService.MoveToRecycleBin(submission, userId).Success
            ? UFormKitResult<bool>.Ok(true)
            : UFormKitResult<bool>.Fail(UFormKitOperationStatus.DeleteFailed, "The submission could not be moved to the recycle bin.");
    }

    public UFormKitResult<PurgeSubmissionsResponseModel> PurgeSubmissions(Guid formId, DateTime olderThan, bool dryRun, int userId)
    {
        var form = GetOfType(formId, UFormKitAliases.FormType);
        if (form is null)
        {
            return FormNotFound<PurgeSubmissionsResponseModel>(formId);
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
                if (!_contentService.MoveToRecycleBin(submission, userId).Success)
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

    private IEnumerable<IContent> GetAllOfType(string contentTypeAlias)
    {
        var contentType = _contentTypeService.Get(contentTypeAlias);
        if (contentType is null)
        {
            return Enumerable.Empty<IContent>();
        }

        var query = _scopeProvider.CreateQuery<IContent>().Where(x => x.Trashed == false);
        return _contentService.GetPagedOfType(contentType.Id, 0, int.MaxValue, out _, query, Ordering.By("name"));
    }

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

    private UFormKitResult<FormResponseModel> ApplyChanges(IContent form, string? template, FormMailModel? mail, FormMessagesModel? messages, FormSettingsModel? settings)
    {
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
            return UFormKitResult<FormResponseModel>.Fail(UFormKitOperationStatus.PublishFailed, $"The form was saved but not published ({result.Result}).{detail}");
        }

        return UFormKitResult<FormResponseModel>.Ok(MapForm(_contentService.GetById(form.Key) ?? form));
    }

    private static UFormKitResult<T> FormNotFound<T>(Guid id) =>
        UFormKitResult<T>.Fail(UFormKitOperationStatus.FormNotFound, $"No UForm Kit form with id {id}.");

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
            SentAt = submission.GetValue<string>(UFormKitAliases.Submission.SentAt),
            Message = message,
            MessageText = WebUtility.HtmlDecode(message.Replace("<br />", "\n")),
        };
    }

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
