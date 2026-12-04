using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Api.Common.OpenApi;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using UFormKit.Helpers;
using UFormKit.ManagementApi;
using UFormKit.ManagementApi.Services;
using UFormKit.Notifications;

namespace UFormKit;

public class UFormComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.AddNotificationAsyncHandler<ContentSavedNotification, UFormContentSavedNotificationHandler>();
        builder.Services.AddTransient<CaptchaVerificationService>();
        builder.Services.Configure<UFormSettings>(builder.Config.GetSection("UFormKit"));

        // Management API: /umbraco/management/api/v1/uformkit/..., OpenAPI document "uformkit-management".
        builder.Services.AddScoped<IUFormKitManagementService, UFormKitManagementService>();
        builder.Services.ConfigureOptions<ConfigureUFormKitSwaggerGenOptions>();
        builder.Services.AddSingleton<IOperationIdHandler, UFormKitOperationIdHandler>();
    }
}
