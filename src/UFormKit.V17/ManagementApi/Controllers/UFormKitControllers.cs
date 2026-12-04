using System.Text;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Api.Common.Attributes;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;
using UFormKit.ManagementApi.Models;
using UFormKit.ManagementApi.Services;

namespace UFormKit.ManagementApi.Controllers;

/// <summary>
///     Base for the UFormKit Management API: <c>/umbraco/management/api/v1/uformkit/...</c>,
///     authenticated like the rest of the Management API (backoffice users and API users),
///     and limited to users with access to the Content section, where forms live.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(UFormKitManagementApi.RouteSegment)]
[MapToApi(UFormKitManagementApi.ApiName)]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
[Produces("application/json")]
public abstract class UFormKitControllerBase : ManagementApiControllerBase
{
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    protected UFormKitControllerBase(IUFormKitManagementService service, IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        Service = service;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    protected IUFormKitManagementService Service { get; }

    /// <summary>The calling user's id, recorded in the audit trail of every change.</summary>
    protected int CurrentUserId => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Id ?? Constants.Security.SuperUserId;

    protected IActionResult Failure<T>(UFormKitResult<T> result)
    {
        var status = result.Status switch
        {
            UFormKitOperationStatus.FormNotFound or UFormKitOperationStatus.FolderNotFound or UFormKitOperationStatus.SubmissionNotFound => StatusCodes.Status404NotFound,
            UFormKitOperationStatus.FolderRequired or UFormKitOperationStatus.RedirectPageNotFound or UFormKitOperationStatus.InvalidPaging => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status422UnprocessableEntity,
        };

        return Problem(title: result.Status.ToString(), detail: result.Message, statusCode: status);
    }
}

[ApiExplorerSettings(GroupName = "Info")]
public class UFormKitInfoController : UFormKitControllerBase
{
    public UFormKitInfoController(IUFormKitManagementService service, IBackOfficeSecurityAccessor accessor) : base(service, accessor)
    {
    }

    /// <summary>Installed UFormKit version and API version, for client compatibility checks.</summary>
    [HttpGet("info")]
    [ProducesResponseType<UFormKitInfoResponseModel>(StatusCodes.Status200OK)]
    public IActionResult GetInfo() => Ok(Service.GetInfo());
}

[ApiExplorerSettings(GroupName = "Folder")]
public class UFormKitFolderController : UFormKitControllerBase
{
    public UFormKitFolderController(IUFormKitManagementService service, IBackOfficeSecurityAccessor accessor) : base(service, accessor)
    {
    }

    /// <summary>Lists the UForm Kit folders that forms are created in.</summary>
    [HttpGet("folder")]
    [ProducesResponseType<List<FormFolderResponseModel>>(StatusCodes.Status200OK)]
    public IActionResult GetFolders() => Ok(Service.GetFolders());

    /// <summary>Creates and publishes a UForm Kit folder at the content root.</summary>
    [HttpPost("folder")]
    [ProducesResponseType<FormFolderResponseModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public IActionResult CreateFolder([FromBody] CreateFolderRequestModel request)
    {
        var result = Service.CreateFolder(request.Name, CurrentUserId);
        return result.Success ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }
}

[ApiExplorerSettings(GroupName = "Form")]
public class UFormKitFormController : UFormKitControllerBase
{
    public UFormKitFormController(IUFormKitManagementService service, IBackOfficeSecurityAccessor accessor) : base(service, accessor)
    {
    }

    /// <summary>Lists forms, ordered by name.</summary>
    /// <param name="skip">Must be a multiple of <paramref name="take" />.</param>
    /// <param name="take">Page size.</param>
    /// <param name="folderId">Only forms in this folder.</param>
    /// <param name="filter">Only forms whose name contains this text.</param>
    [HttpGet("form")]
    [ProducesResponseType<PagedViewModel<FormSummaryResponseModel>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult GetForms(int skip = 0, int take = 100, Guid? folderId = null, string? filter = null)
    {
        var result = Service.GetForms(skip, take, folderId, filter);
        return result.Success
            ? Ok(new PagedViewModel<FormSummaryResponseModel> { Total = result.Value.Total, Items = result.Value.Items })
            : Failure(result);
    }

    /// <summary>Gets a form with its template, parsed tags, mail settings, messages and settings.</summary>
    [HttpGet("form/{id:guid}")]
    [ProducesResponseType<FormResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult GetForm(Guid id)
    {
        var form = Service.GetForm(id);
        return form is null
            ? Problem(title: nameof(UFormKitOperationStatus.FormNotFound), detail: $"No UForm Kit form with id {id}.", statusCode: StatusCodes.Status404NotFound)
            : Ok(form);
    }

    /// <summary>
    ///     Creates a form. Omitted values get the same defaults as a form created in the backoffice;
    ///     without a template, the starter template and its matching mail settings are used.
    /// </summary>
    [HttpPost("form")]
    [ProducesResponseType<FormResponseModel>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public IActionResult CreateForm([FromBody] CreateFormRequestModel request)
    {
        var result = Service.CreateForm(request, CurrentUserId);
        return result.Success ? StatusCode(StatusCodes.Status201Created, result.Value) : Failure(result);
    }

    /// <summary>Updates a form. Only the values sent are changed; send an empty string to clear a text value.</summary>
    [HttpPut("form/{id:guid}")]
    [ProducesResponseType<FormResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public IActionResult UpdateForm(Guid id, [FromBody] UpdateFormRequestModel request)
    {
        var result = Service.UpdateForm(id, request, CurrentUserId);
        return result.Success ? Ok(result.Value) : Failure(result);
    }

    /// <summary>Publishes a form so it can be rendered on the site.</summary>
    [HttpPost("form/{id:guid}/publish")]
    [ProducesResponseType<FormResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public IActionResult PublishForm(Guid id)
    {
        var result = Service.PublishForm(id, CurrentUserId);
        return result.Success ? Ok(result.Value) : Failure(result);
    }

    /// <summary>Checks a saved form: template tags, field names, and mail tags that match no field.</summary>
    [HttpGet("form/{id:guid}/validation")]
    [ProducesResponseType<TemplateValidationResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult ValidateForm(Guid id)
    {
        var result = Service.ValidateForm(id);
        return result.Success ? Ok(result.Value) : Failure(result);
    }

    /// <summary>Checks a template and mail settings before saving them. Nothing is stored.</summary>
    [HttpPost("form/validate-template")]
    [ProducesResponseType<TemplateValidationResponseModel>(StatusCodes.Status200OK)]
    public IActionResult ValidateTemplate([FromBody] ValidateTemplateRequestModel request) => Ok(Service.ValidateTemplate(request));
}

[ApiExplorerSettings(GroupName = "Submission")]
public class UFormKitSubmissionController : UFormKitControllerBase
{
    public UFormKitSubmissionController(IUFormKitManagementService service, IBackOfficeSecurityAccessor accessor) : base(service, accessor)
    {
    }

    /// <summary>Lists a form's submissions, newest first.</summary>
    /// <param name="formId">The form.</param>
    /// <param name="skip">Must be a multiple of <paramref name="take" />.</param>
    /// <param name="take">Page size.</param>
    /// <param name="from">Only submissions stored at or after this moment.</param>
    /// <param name="to">Only submissions stored at or before this moment.</param>
    [HttpGet("form/{formId:guid}/submission")]
    [ProducesResponseType<PagedViewModel<SubmissionResponseModel>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult GetSubmissions(Guid formId, int skip = 0, int take = 100, DateTime? from = null, DateTime? to = null)
    {
        var result = Service.GetSubmissions(formId, skip, take, from, to);
        return result.Success
            ? Ok(new PagedViewModel<SubmissionResponseModel> { Total = result.Value.Total, Items = result.Value.Items })
            : Failure(result);
    }

    /// <summary>Exports all of a form's submissions (optionally within a date range) as CSV or JSON.</summary>
    /// <param name="formId">The form.</param>
    /// <param name="format"><c>csv</c> (default) or <c>json</c>.</param>
    /// <param name="from">Only submissions stored at or after this moment.</param>
    /// <param name="to">Only submissions stored at or before this moment.</param>
    [HttpGet("form/{formId:guid}/submission/export")]
    [Produces("text/csv", "application/json")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult ExportSubmissions(Guid formId, string format = "csv", DateTime? from = null, DateTime? to = null)
    {
        var isJson = string.Equals(format, "json", StringComparison.OrdinalIgnoreCase);
        if (!isJson && !string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            return Problem(title: "InvalidFormat", detail: "format must be csv or json.", statusCode: StatusCodes.Status400BadRequest);
        }

        var result = Service.GetAllSubmissions(formId, from, to);
        if (!result.Success)
        {
            return Failure(result);
        }

        var fileName = $"uformkit-submissions-{formId}";
        return isJson
            ? File(Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(result.Value, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))), "application/json", fileName + ".json")
            : File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(ToCsv(result.Value!))).ToArray(), "text/csv", fileName + ".csv");
    }

    /// <summary>
    ///     Moves every submission of a form stored before <c>olderThan</c> to the recycle bin.
    ///     Use <c>dryRun</c> to count them first.
    /// </summary>
    [HttpPost("form/{formId:guid}/submission/purge")]
    [ProducesResponseType<PurgeSubmissionsResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public IActionResult PurgeSubmissions(Guid formId, [FromBody] PurgeSubmissionsRequestModel request)
    {
        var result = Service.PurgeSubmissions(formId, request.OlderThan!.Value, request.DryRun, CurrentUserId);
        return result.Success ? Ok(result.Value) : Failure(result);
    }

    /// <summary>Gets one submission.</summary>
    [HttpGet("submission/{id:guid}")]
    [ProducesResponseType<SubmissionResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult GetSubmission(Guid id)
    {
        var submission = Service.GetSubmission(id);
        return submission is null
            ? Problem(title: nameof(UFormKitOperationStatus.SubmissionNotFound), detail: $"No submission with id {id}.", statusCode: StatusCodes.Status404NotFound)
            : Ok(submission);
    }

    /// <summary>Moves one submission to the recycle bin.</summary>
    [HttpDelete("submission/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public IActionResult DeleteSubmission(Guid id)
    {
        var result = Service.DeleteSubmission(id, CurrentUserId);
        return result.Success ? Ok() : Failure(result);
    }

    private static string ToCsv(IEnumerable<SubmissionResponseModel> submissions)
    {
        var csv = new StringBuilder();
        csv.AppendLine("id,formId,createDate,sentAt,message");
        foreach (var s in submissions)
        {
            csv.Append(s.Id).Append(',')
                .Append(s.FormId).Append(',')
                .Append(s.CreateDate.ToString("O")).Append(',')
                .Append(Escape(s.SentAt)).Append(',')
                .Append(Escape(s.MessageText))
                .AppendLine();
        }

        return csv.ToString();
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        // Neutralise spreadsheet formula injection, then quote.
        if ("=+-@\t\r".Contains(value[0]))
        {
            value = "'" + value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
