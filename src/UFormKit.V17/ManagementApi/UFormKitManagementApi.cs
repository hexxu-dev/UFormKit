using Asp.Versioning;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Api.Common.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Umbraco.Cms.Api.Management.OpenApi;

namespace UFormKit.ManagementApi;

public static class UFormKitManagementApi
{
    /// <summary>
    ///     OpenAPI document name, also used by <c>[MapToApi]</c>. Served at
    ///     <c>/umbraco/swagger/uformkit-management/swagger.json</c>.
    /// </summary>
    public const string ApiName = "uformkit-management";

    public const string ApiTitle = "UFormKit Management API";

    /// <summary>Route segment under <c>/umbraco/management/api/v1/</c>.</summary>
    public const string RouteSegment = "uformkit";
}

/// <summary>Registers the UFormKit OpenAPI document next to Umbraco's own.</summary>
public class ConfigureUFormKitSwaggerGenOptions : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        options.SwaggerDoc(
            UFormKitManagementApi.ApiName,
            new OpenApiInfo
            {
                Title = UFormKitManagementApi.ApiTitle,
                Version = "Latest",
                Description = "Manage UForm Kit forms and their submissions.",
            });

        options.OperationFilter<UFormKitBackOfficeSecurityRequirementsOperationFilter>();
    }
}

/// <summary>
///     Gives UFormKit operations stable operationIds (the action name, e.g. <c>GetForms</c>), which
///     generated clients such as the MCP server's Orval client use as method names.
/// </summary>
public class UFormKitOperationIdHandler : OperationIdHandler
{
    public UFormKitOperationIdHandler(IOptions<ApiVersioningOptions> apiVersioningOptions)
        : base(apiVersioningOptions)
    {
    }

    protected override bool CanHandle(ApiDescription apiDescription, ControllerActionDescriptor controllerActionDescriptor) =>
        controllerActionDescriptor.ControllerTypeInfo.Namespace?.StartsWith("UFormKit.ManagementApi", StringComparison.Ordinal) is true;

    public override string Handle(ApiDescription apiDescription) =>
        ((ControllerActionDescriptor)apiDescription.ActionDescriptor).ActionName;
}

/// <summary>Marks the UFormKit operations as requiring a backoffice (or API user) bearer token.</summary>
public class UFormKitBackOfficeSecurityRequirementsOperationFilter : BackOfficeSecurityRequirementsOperationFilterBase
{
    protected override string ApiName => UFormKitManagementApi.ApiName;
}
