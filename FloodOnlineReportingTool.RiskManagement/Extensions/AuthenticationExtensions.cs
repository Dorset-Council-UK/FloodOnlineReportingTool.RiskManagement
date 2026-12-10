using Azure.Identity;
using FloodOnlineReportingTool.RiskManagement.Authorization;
using FloodOnlineReportingTool.RiskManagement.Endpoints.Account;
using FloodOnlineReportingTool.RiskManagement.Exceptions;
using FloodOnlineReportingTool.RiskManagement.Options;
using FloodOnlineReportingTool.RiskManagement.Services;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Identity.Web;
using Polly;

namespace Microsoft.AspNetCore.Builder;

internal static class AuthenticationExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        /// <summary>
        /// Configures authentication, authorization and policies.
        /// </summary>
        internal IHostApplicationBuilder AddAuthentication()
        {
            var azureAdSection = builder.Configuration
                .GetRequiredSection(Microsoft.Identity.Web.Constants.AzureAd);

            var reportStatusApiSection = builder.Configuration
                .GetRequiredSection(DownstreamAPIOptions.SectionName)
                .GetRequiredSection(DownstreamAPIOptions.ReportStatusApi);
            var geoserverApiSection = builder.Configuration
                .GetRequiredSection(DownstreamAPIOptions.SectionName)
                .GetRequiredSection(DownstreamAPIOptions.GeoServerApi);
            var geoserverPublicApiSection = builder.Configuration
                .GetRequiredSection(DownstreamAPIOptions.SectionName)
                .GetRequiredSection(DownstreamAPIOptions.GeoServerApiPublic);
            var azureApiGeoApiSection = builder.Configuration
                .GetRequiredSection(DownstreamAPIOptions.SectionName)
                .GetRequiredSection(DownstreamAPIOptions.AzureApiGeoApi);
            var azureApiGeoApiKey = azureApiGeoApiSection
                .GetValue<string>("ApiKey")
                ?? throw new InvalidOperationException($"Configuration value '{DownstreamAPIOptions.SectionName}:{DownstreamAPIOptions.AzureApiGeoApi}:ApiKey' is required.");
            var graphSection = builder.Configuration
                .GetRequiredSection(DownstreamAPIOptions.SectionName)
                .GetRequiredSection(DownstreamAPIOptions.MicrosoftGraph);

            // Setup Authentication
            builder.Services
                .AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
                .AddMicrosoftIdentityWebApp(azureAdSection)
                .EnableTokenAcquisitionToCallDownstreamApi()
                .AddMicrosoftGraph(graphSection)
                .AddDownstreamApi(RiskManagementOptions.ReportStatusApi, reportStatusApiSection)
                .AddDownstreamApi(DownstreamAPIOptions.GeoServerApi, geoserverApiSection)
                .AddDownstreamApi(DownstreamAPIOptions.GeoServerApiPublic, geoserverPublicApiSection)
                .AddDownstreamApi(
                    DownstreamAPIOptions.AzureApiGeoApi,
                    options =>
                    {
                        azureApiGeoApiSection.Bind(options);
                        options.CustomizeHttpRequestMessage = (message) =>
                        {
                            const string subscriptionHeaderName = "Ocp-Apim-Subscription-Key";

                            if (!message.Headers.Contains(subscriptionHeaderName))
                            {
                                message.Headers.Add(subscriptionHeaderName, azureApiGeoApiKey);
                            }
                        };
                    })
                .AddInMemoryTokenCaches();

            builder.Services.AddResilientHttpClients();

            // Add Blazor cascading authentication state
            builder.Services.AddCascadingAuthenticationState();

            // Setup Authorization
            builder.Services
                .AddAuthorizationBuilder()
                .AddPolicy(PolicyNames.Reader, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context =>
                        context.User.IsInRole(RoleNames.Reader) ||
                        context.User.IsInRole(RoleNames.Writer) ||
                        context.User.IsInRole(RoleNames.Admin)))
                .AddPolicy(PolicyNames.Writer, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context =>
                        context.User.IsInRole(RoleNames.Writer) ||
                        context.User.IsInRole(RoleNames.Admin)))
                .AddPolicy(PolicyNames.Admin, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireRole(RoleNames.Admin))
                .AddPolicy(PolicyNames.GroupsRead, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context =>
                        context.User.IsInRole(RoleNames.GroupsRead) ||
                        context.User.IsInRole(RoleNames.GroupsManage)))
                .AddPolicy(PolicyNames.GroupsManage, policy => policy
                    .RequireAuthenticatedUser()
                    .RequireRole(RoleNames.GroupsManage))
                .SetFallbackPolicy(policy: null); // Anonymous access allowed unless [Authorize] is used

            // Register GeoServer client
            builder.Services.AddScoped<IGeoServerClient, GeoServerClient>();

            return builder;
        }
    }

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Configures resilient HttpClients for default and OpenIdConnect backchannel.
        /// </summary>
        internal IServiceCollection AddResilientHttpClients()
        {
            // Default HttpClient resilience
            services
                .AddHttpClient(Options.DefaultName)
                .AddStandardResilienceHandler();

            // OpenIdConnect backchannel resilience
            const string clientName = "OpenIdConnectResilient";
            services
                .AddHttpClient(clientName)
                .AddStandardResilienceHandler();

            services
                .AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
                .Configure<IHttpClientFactory>((options, httpClientFactory) =>
                {
                    options.Backchannel = httpClientFactory.CreateClient(clientName);
                });

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>
        /// Configures authentication-related HTTP endpoints for the application, including sign in, sign out, and Microsoft Identity challenge routes.
        /// </summary>
        /// <returns>The <see cref="WebApplication"/> instance with authentication endpoints mapped.</returns>
        internal WebApplication MapAuthenticationEndpoints()
        {
            app.MapGet("signin", AccountEndpoints.SignIn)
                .WithTags("Account")
                .WithDisplayName("Sign in")
                .WithSummary("Signs the user into the application")
                .AllowAnonymous();

            app.MapGet("signout", AccountEndpoints.SignOut)
                .WithTags("Account")
                .WithDisplayName("Sign out")
                .WithSummary("Signs the user out of the application.")
                .AllowAnonymous();

            app.MapGet("MicrosoftIdentity/Account/Challenge", AccountEndpoints.Challenge)
                .WithTags("Account")
                .WithDisplayName("Challenges the user.")
                .WithSummary("Challenge generating a redirect to Azure AD to sign in the user.")
                .AllowAnonymous();

            return app;
        }
    }
}
