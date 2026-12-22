using FloodOnlineReportingTool.Contracts.Shared;
using Messaging.Options;

namespace Microsoft.Extensions.Hosting;

internal static class MessagingExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        internal IHostApplicationBuilder AddMessagingOptions()
        {
            builder.Services.AddOptions<MessagingOptions>()
                .Configure(options =>
                {
                    options.TopicSuffix = builder.Configuration["Messaging:TopicSuffix"];
                    options.SubscriptionName = builder.Configuration["Inbox:SubscriptionName"] ?? string.Empty;
                    options.PathBase = builder.Configuration["PathBase"];
                    options.BaseUrl = builder.Configuration["BaseUrl"] ?? string.Empty;
                })
                .Validate(options => !string.IsNullOrWhiteSpace(options.SubscriptionName), "'Inbox:SubscriptionName' is required.")
                .Validate(options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out _), "'BaseUrl' must be an absolute URL.")
                .ValidateOnStart();

            return builder;
        }

        internal IHostApplicationBuilder AddRiskManagerOptions()
        {
            builder.Services.AddOptions<RiskManagementOptions>()
                .Configure(options =>
                {
                    var section = builder.Configuration.GetRequiredSection(RiskManagementOptions.SectionName);
                    section.Bind(options);
                })
                .Validate(options => Enum.IsDefined(typeof(Customer), options.Customer), "'RiskManagement:Customer' must be a valid Customer enum value.")
                .ValidateOnStart();
            return builder;
        }
    }
}
