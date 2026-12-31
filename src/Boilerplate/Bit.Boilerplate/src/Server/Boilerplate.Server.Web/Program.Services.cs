//+:cnd:noEmit
using Microsoft.Net.Http.Headers;
using Microsoft.Extensions.Options;
//#if (api == "Integrated")
using Boilerplate.Server.Api;
//#else
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Boilerplate.Shared.Features.Diagnostic;
//#if (redis == true)
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.StackExchangeRedis;
using StackExchange.Redis;
//#endif
//#endif
using Boilerplate.Client.Web;
using Boilerplate.Client.Core;
using Boilerplate.Server.Shared;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Boilerplate.Server.Web.Infrastructure.Services;
using Boilerplate.Client.Core.Infrastructure.Services.Contracts;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Server.Web;

public static partial class Program
{
    public static void AddServerWebProjectServices(this WebApplicationBuilder builder)
    {
        // Services being registered here can get injected in server project only.
        var services = builder.Services;
        var configuration = builder.Configuration;

        if (AppEnvironment.IsDevelopment())
        {
            builder.Logging.AddDiagnosticLogger();
        }

        services.AddClientWebProjectServices(configuration);

        //#if (api == "Integrated")
        builder.AddServerApiProjectServices();
        //#else
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        builder.AddServerSharedServices();
        //#if (redis == true)

        // Every instance reads the same keys, and a deployment doesn't lose them: left alone, each container keeps its own
        // in its file system. Absent when the app host runs without a container runtime.
        if (string.IsNullOrEmpty(configuration.GetConnectionString("redis-persistent")) is false)
        {
            builder.AddKeyedRedisClient("redis-persistent", settings => settings.DisableHealthChecks = true);
            services.AddDataProtection();
            services.AddOptions<KeyManagementOptions>().Configure<IServiceProvider>((options, serviceProvider) =>
                options.XmlRepository = new RedisXmlRepository(() => serviceProvider.GetRequiredKeyedService<IConnectionMultiplexer>("redis-persistent").GetDatabase(), "serverweb:data-protection-keys"));
        }

        //#endif
        services.AddHttpForwarder();
        var healthChecksBuilder = builder.AddDefaultHealthChecks();
        var serverWebSettings = configuration.Get<ServerWebSettings>()!;
        var serverApiAddress = string.IsNullOrWhiteSpace(serverWebSettings.ServerSideHttpClientBaseAddress) is false
            ? serverWebSettings.ServerSideHttpClientBaseAddress
            : configuration.GetServerAddress();
        if (Uri.TryCreate($"{serverApiAddress.TrimEnd('/')}/alive", UriKind.Absolute, out var serverApiAliveUrl))
        {
            var publicServerAddressHeaders = GetPublicServerAddressHeaders(configuration, serverWebSettings.ServerSideHttpClientBaseAddress, requestBaseUrl: null);

            // Degraded: an api outage is no reason to drain this instance.
            healthChecksBuilder.AddUrlGroup(serverApiAliveUrl,
                name: "serverApi",
                failureStatus: Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded,
                tags: [HealthCheckCategories.Platform],
                timeout: TimeSpan.FromSeconds(5),
                configureClient: (_, httpClient) =>
                {
                    foreach (var (name, value) in publicServerAddressHeaders)
                    {
                        httpClient.DefaultRequestHeaders.Add(name, value);
                    }
                });
        }
        // JwtBearer reads the api's signing keys over https alone, and would say so only on the first request, without naming the setting.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .PostConfigure(options =>
            {
                if (options.RequireHttpsMetadata && options.Authority?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) is not true)
                    throw new InvalidOperationException($"ServerAddress is {options.Authority}. Outside Development it has to be the api's https address.");
            })
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.Authority = configuration.GetServerAddress();
            options.RequireHttpsMetadata = builder.Environment.IsDevelopment() is false;

            // A token names the origin it was minted at, which need not be the address this server dials the api on -
            // so the accepted issuers are the discovery document's (all JwtBearer takes on its own), the api addresses
            // this server uses, and the deployment's TrustedOrigins.
            var serverSharedSettings = configuration.Get<ServerSharedSettings>()!;
            string?[] apiAddresses = [configuration.GetServerAddress(), configuration.Get<ServerWebSettings>()!.ServerSideHttpClientBaseAddress];

            options.TokenValidationParameters = new()
            {
                ClockSkew = TimeSpan.Zero,
                RequireSignedTokens = true,

                ValidateIssuerSigningKey = true,

                RequireExpirationTime = true,

                ValidateAudience = true,
                ValidAudience = configuration["Identity:Audience"],

                ValidateIssuer = true,
                IssuerValidator = (issuer, _, parameters) =>
                {
                    var isTrusted = parameters.ValidIssuers?.Contains(issuer, StringComparer.Ordinal) is true
                        || apiAddresses.Any(address => Uri.TryCreate(address, UriKind.Absolute, out var apiUri)
                                                       && string.Equals(apiUri.GetLeftPart(UriPartial.Authority), issuer, StringComparison.OrdinalIgnoreCase))
                        || serverSharedSettings.IsTrustedIssuer(issuer, currentRequest: null);

                    return isTrusted ? issuer : throw new SecurityTokenInvalidIssuerException($"'{issuer}' is not an origin the api issues tokens for.");
                }
            };

            options.Events = new()
            {
                OnMessageReceived = async context =>
                {
                    // The server accepts the accessToken from the authorization header, the app hub's query string or the cookie.
                    context.Token ??= context.HttpContext.GetAccessToken();
                },
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal!;
                    var identity = (ClaimsIdentity)principal.Identity!;

                    foreach (var feat in AppFeatures.GetRoleImpliedFeatures(principal.IsInRole))
                    {
                        identity.AddClaim(new Claim(AppClaimTypes.FEATURES, feat.Value));
                    }
                }
            };
        });
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        services.AddSingleton<IValidateOptions<ServerWebSettings>, ServerWebSettingsValidator>();
        services.AddOptions<ServerWebSettings>()
            .Bind(configuration)
            .ValidateOnStart();

        //#if (api == "Integrated")
        // The api's AppSettingsStore fills the source, and lets this process's settings through it too.
        configuration.AddSavedAppSettings<ServerWebSettings>();
        //#else
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        services.AddSingleton(configuration.AddSavedAppSettings<ServerWebSettings>());
        services.AddHostedService<ServerWebAppSettingsRefresher>();
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        // Scoped, so a page rendered after a value was saved on the App settings page has it. A singleton, or code that
        // runs once at startup, reads IOptions<ServerWebSettings> instead.
        services.AddScoped(sp => sp.GetRequiredService<IOptionsMonitor<ServerWebSettings>>().CurrentValue);
        services.AddScoped<ClientWebSettings>(sp => sp.GetRequiredService<ServerWebSettings>());
        services.AddScoped<ClientCoreSettings>(sp => sp.GetRequiredService<ServerWebSettings>());
        services.AddScoped<SharedSettings>(sp => sp.GetRequiredService<ServerWebSettings>());

        services.AddSingleton<IAuthorizationMiddlewareResultHandler, PageAuthorizationResultHandler>();

        AddBlazor(builder);
    }

    private static void AddBlazor(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddScoped<IPrerenderStateService, WebServerPrerenderStateService>();
        services.AddScoped<CircuitHandler, WebServerPrerenderStateService.InCircuitHandler>();
        //#if (framework == 'net11.0')
        services.AddSingleton<CircuitPauseOnShutdown>();
        services.AddScoped<CircuitHandler, CircuitPauseOnShutdown.Handler>();
        //#endif
        NonExpiringCircuitTickets.Add(services);
        services.AddScoped<ClientExceptionHandlerBase, WebServerExceptionHandler>();
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        services.AddScoped<SharedExceptionHandler>(sp => sp.GetRequiredService<ClientExceptionHandlerBase>());
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        services.AddScoped<IAuthTokenProvider, ServerSideAuthTokenProvider>();

        services.AddScoped(sp =>
        {
            var timeZoneService = ActivatorUtilities.CreateInstance<TimeZoneService>(sp);
            timeZoneService.StartIn(sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request.Query["time-zone"].ToString());

            return timeZoneService;
        });

        services.AddSingleton(_ => new SocketsHttpHandler
        {
            UseCookies = false,
            EnableMultipleHttp2Connections = true,
            EnableMultipleHttp3Connections = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(15),
            AutomaticDecompression = System.Net.DecompressionMethods.All,
            SslOptions = new()
            {
                EnabledSslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13
            }
        });

        services.AddScoped<HttpClient>(sp =>
        {
            // This HTTP client is utilized during pre-rendering and within Blazor Auto/Server sessions for API calls. 
            // Key headers such as Authorization and AcceptLanguage headers are added in Client/Core/Services/HttpMessageHandlers. 
            // Additionally, forwarded headers are handled to ensure proper forwarding, if the backend is hosted behind a CDN. 
            // User agent and referrer headers are also included to provide the API with necessary request context. 

            var serverSettings = sp.GetRequiredService<ServerWebSettings>();
            var serverAddressString = string.IsNullOrWhiteSpace(serverSettings.ServerSideHttpClientBaseAddress) is false ?
                serverSettings.ServerSideHttpClientBaseAddress : configuration.GetServerAddress();

            if (Uri.TryCreate(serverAddressString, UriKind.RelativeOrAbsolute, out var serverAddress) is false)
                throw new InvalidOperationException($"'{serverAddressString}' is not a valid address. Set ServerAddress (or ServerSideHttpClientBaseAddress) in appsettings.json.");

            var currentRequest = (sp.GetRequiredService<IHttpContextAccessor>().HttpContext ?? throw new InvalidOperationException()).Request;

            if (serverAddress.IsAbsoluteUri is false)
            {
                serverAddress = new Uri(currentRequest.GetBaseUrl(), serverAddress);
            }

            var handlerFactory = sp.GetRequiredService<HttpMessageHandlersChainFactory>();
            var httpClient = new HttpClient(handlerFactory.Invoke(new NonDisposingHandler(sp.GetRequiredService<SocketsHttpHandler>())))
            {
                BaseAddress = serverAddress
            };

            var forwardedHeadersSection = configuration.GetSection("ForwardedHeaders");
            var forwardedHeadersOptions = forwardedHeadersSection.Exists() ? forwardedHeadersSection.DynamicBind<ForwardedHeadersOptions>() : null;

            // Headers that describe WHO the caller is are decided here, never forwarded from what the caller sent:
            // the api resolves the client ip (and therefore the identity rate limiter's partition and UserSession.IP)
            // from X-Forwarded-For, the request scheme from X-Forwarded-Proto, and the web app's origin from X-Origin.
            // The names are literals on purpose - deriving them from forwardedHeadersOptions would skip the exclusion
            // entirely whenever the ForwardedHeaders section is absent and that object is null.
            HashSet<string> clientControlledForwardingHeaders = new(StringComparer.OrdinalIgnoreCase)
            {
                "X-Forwarded-For", "X-Forwarded-Proto", "X-Forwarded-Host", "X-Forwarded-Prefix", "X-Origin"
            };
            if (forwardedHeadersOptions is not null)
            {
                clientControlledForwardingHeaders.Add(forwardedHeadersOptions.ForwardedForHeaderName);
                clientControlledForwardingHeaders.Add(forwardedHeadersOptions.ForwardedProtoHeaderName);
                clientControlledForwardingHeaders.Add(forwardedHeadersOptions.ForwardedHostHeaderName);
                clientControlledForwardingHeaders.Add(forwardedHeadersOptions.ForwardedPrefixHeaderName);
            }

            foreach (var xHeader in currentRequest.Headers.Where(h => h.Key.StartsWith("X-", StringComparison.InvariantCultureIgnoreCase) &&
                                                                      clientControlledForwardingHeaders.Contains(h.Key) is false))
            {
                httpClient.DefaultRequestHeaders.Add(xHeader.Key, string.Join(',', xHeader.Value.AsEnumerable()));
            }

            if (currentRequest.HttpContext.Connection.RemoteIpAddress is not null)
            {
                httpClient.DefaultRequestHeaders.Add(forwardedHeadersOptions?.ForwardedForHeaderName ?? "X-Forwarded-For",
                                                     currentRequest.HttpContext.Connection.RemoteIpAddress.ToString());
            }

            foreach (var (name, value) in GetPublicServerAddressHeaders(configuration, serverSettings.ServerSideHttpClientBaseAddress, currentRequest.GetBaseUrl()))
            {
                httpClient.DefaultRequestHeaders.Add(name, value);
            }

            //#if (cloudflare == true)
            // Where the CDN placed the visitor, which the api writes to the user's sessions. An ascii value only: a request
            // header that leaves this server can't carry any other, and one that did would fail the whole call.
            foreach (var locationHeader in (string[])["cf-ipcountry", "cf-ipcity"])
            {
                if (currentRequest.Headers.TryGetValue(locationHeader, out var location) && System.Text.Ascii.IsValid(location.ToString()))
                {
                    httpClient.DefaultRequestHeaders.Add(locationHeader, location.ToString());
                }
            }
            //#endif

            if (currentRequest.Headers.TryGetValue(HeaderNames.UserAgent, out var headerValues))
            {
                foreach (var ua in currentRequest.Headers.UserAgent)
                {
                    httpClient.DefaultRequestHeaders.UserAgent.TryParseAdd(ua);
                }
            }

            if (currentRequest.Headers.TryGetValue(HeaderNames.Referer, out headerValues))
            {
                httpClient.DefaultRequestHeaders.Add(HeaderNames.Referer, string.Join(',', headerValues.AsEnumerable()));
            }

            httpClient.DefaultRequestHeaders.Add("X-Origin", currentRequest.GetBaseUrl().ToString());

            return httpClient;
        });

        // The addresses the browser follows, such as an image's or an upload's, are the api's public one: the browser can't reach ServerSideHttpClientBaseAddress.
        services.AddScoped<AbsoluteServerAddressProvider>(sp =>
        {
            var requestBaseUrl = sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request.GetBaseUrl();

            return new() { GetAddress = () => new Uri(requestBaseUrl ?? sp.GetRequiredService<HttpClient>().BaseAddress!, configuration.GetServerAddress()) };
        });

        var razorComponentsBuilder = services.AddRazorComponents();
        // The circuit has hub options of its own, separate from the AddSignalR ones in Boilerplate.Server.Api.
        razorComponentsBuilder.AddInteractiveServerComponents()
                              .AddHubOptions(options =>
                              {
                                  configuration.GetRequiredSection("CircuitHubOptions").Bind(options);
                                  options.AddFilter<CircuitHttpContextFilter>();
                              });
        razorComponentsBuilder.AddInteractiveWebAssemblyComponents();
    }

    /// <summary>
    /// The <see cref="SocketsHttpHandler"/> above is shared by every pre-rendering request and every Blazor Server
    /// session, so its connections are re-used instead of a new pool being opened each time. But each of those gets its
    /// own <see cref="HttpClient"/>, and an HttpClient disposes its whole handler chain - which would close the shared
    /// handler for everyone else. This wrapper sits in between and simply doesn't pass the dispose along.
    /// </summary>
    private sealed class NonDisposingHandler(HttpMessageHandler innerHandler) : DelegatingHandler(innerHandler)
    {
        protected override void Dispose(bool disposing)
        {
            // Nothing to do on purpose: the shared handler is owned by the DI container, not by this client.
        }
    }

    /// <summary>
    /// For a call that reaches the api at <see cref="ServerWebSettings.ServerSideHttpClientBaseAddress"/>, the scheme and
    /// the host of its public address, in the forwarded headers a CDN in front of it would set. Reached at a private
    /// address without them, the api takes that address for its own: it redirects the call to https wherever it knows an
    /// https port, and builds the token issuer and the links it hands back, such as the external sign-in one, from it.
    /// A relative <c>ServerAddress</c> is taken against the address the request came in at. None when the calls go to the
    /// public address itself, or with a relative <c>ServerAddress</c> and no request to take it against.
    /// </summary>
    internal static (string Name, string Value)[] GetPublicServerAddressHeaders(IConfiguration configuration, string? serverSideHttpClientBaseAddress, Uri? requestBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(serverSideHttpClientBaseAddress)
            || Uri.TryCreate(requestBaseUrl, configuration.GetServerAddress(), out var publicServerAddress) is false)
            return [];

        var forwardedHeadersSection = configuration.GetSection("ForwardedHeaders");
        var forwardedHeadersOptions = forwardedHeadersSection.Exists() ? forwardedHeadersSection.DynamicBind<ForwardedHeadersOptions>() : new();

        return [(forwardedHeadersOptions.ForwardedProtoHeaderName, publicServerAddress.Scheme),
                (forwardedHeadersOptions.ForwardedHostHeaderName, publicServerAddress.Authority)];
    }
}
