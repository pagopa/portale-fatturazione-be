using System.Diagnostics;
using System.Reflection;
using System.Security;
using System.Text.Json;
using Dapper;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.FeatureManagement;
using Microsoft.IdentityModel.Logging;
using Microsoft.OpenApi.Models;
using Polly;
using Polly.Extensions.Http;
using PortaleFatture.BE.Api.Infrastructure.Culture;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;
using PortaleFatture.BE.Core.Common;
using PortaleFatture.BE.Core.Exceptions;
using PortaleFatture.BE.Infrastructure;
using PortaleFatture.BE.Infrastructure.Common.Identity;
using PortaleFatture.BE.Infrastructure.Common.Language.Service;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.SEND;
using PortaleFatture.BE.Infrastructure.Common.SEND.Contestazioni.Services;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiRel.Services;
using PortaleFatture.BE.Infrastructure.Common.SEND.Documenti;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Service;
using PortaleFatture.BE.Infrastructure.Common.SEND.Notifiche.Services;
using PortaleFatture.BE.Infrastructure.Common.SEND.Scadenziari;
using PortaleFatture.BE.Infrastructure.Gateway;
using PortaleFatture.BE.Infrastructure.Gateway.Storage;
using PortaleFatture.BE.Infrastructure.Gateway.Storage.pagoPA;

namespace PortaleFatture.BE.Api.Infrastructure;
public static class ConfigurationExtensions
{
    private static readonly ModuleManager _moduleManager = new();
    public static IServiceCollection AddModules(this WebApplicationBuilder builder)
    {
        // verifica
        var services = builder.Services;
        var configuration = builder.Configuration;
        var isProd = builder.Environment.IsProduction();

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Configure(configuration.GetSection("Kestrel"));
        });

        PortaleFattureOptions options = new();
        configuration.GetSection(nameof(PortaleFattureOptions)).Bind(options);

        if (isProd)
        {
            AsyncHelper.RunSync(options.VaultClientSettings);

            builder.Logging.AddApplicationInsights(
                configureTelemetryConfiguration: (config) =>
                config.ConnectionString = options.ApplicationInsights,
                configureApplicationInsightsLoggerOptions: (options) => { }
                ); 
 
            //builder.Logging.AddFilter<Microsoft.Extensions.Logging.ApplicationInsights.ApplicationInsightsLoggerProvider>(
            //    "", LogLevel.Information);
        }

        SqlMapper.AddTypeHandler(typeof(FattureListaDto), new JsonTypeHandler());

        services.AddSingleton<IPortaleFattureOptions>(options);

        // Feature flag (sezione "FeatureManagement"): flag assente = funzionalita' spenta. V. FeatureFlags.
        services.AddFeatureManagement();

        services.AddAssemblyToModuleRegistration(typeof(ConfigurationExtensions).Assembly);

        services.AddLogging(o => o.AddConfiguration(configuration.GetSection(Module.LoggingLabel)));

        services
            .AddJwtOrApiKeyAuthentication(options!)
            .AddIdentities(options!);

        services
            .AddEndpointsApiExplorer()
            .AddSwaggerGen(o =>
            {
                o.SwaggerDoc("v1", new OpenApiInfo { Title = "Portale Fatture", Version = "v1" });
                o.AddSecurityDefinition("nonce", new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Query,
                    Name = "nonce",
                    Description = "Nonce query string expected session key"
                });
                o.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference
                            {
                                Type = ReferenceType.SecurityScheme,
                                Id = "nonce"
                            }
                        },
                        Array.Empty<string>()
                    }
                }); 
                o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.ApiKey,
                    Scheme = "Bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "JSON Web Token based security"
                });
                o.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference
                            {
                                Type = ReferenceType.SecurityScheme,
                                Id = "Bearer"
                            }
                        },
                        Array.Empty<string>()
                    }
                });
            })
            .AddCors(opt =>
            {
                opt.AddPolicy(Module.CORSLabel, o =>
                    o
                    .WithOrigins(options.CORSOrigins!.Split(";"))
                    .AllowAnyHeader()
                    .AllowAnyMethod());
            })
            .AddGateways()
            .AddInfrastructure()
            .AddLocalization();

        return services;
    }

    public static IServiceCollection AddGateways(this IServiceCollection services)
    {
        static IAsyncPolicy<HttpResponseMessage> ExponentialRetryPolicy()
        {
            return HttpPolicyExtensions
                .HandleTransientHttpError()
                .OrResult(msg => msg.StatusCode == System.Net.HttpStatusCode.NotFound)
                .WaitAndRetryAsync(10, retryAttempt => TimeSpan.FromSeconds(1));
        }

        services.AddHttpClient(Module.GatewayLabel, (_, client) =>
        {
            client.DefaultRequestHeaders.Add("ConsistencyLevel", "eventual");
        })
        .SetHandlerLifetime(TimeSpan.FromMinutes(5))
        .AddPolicyHandler(ExponentialRetryPolicy());

        // storages
        services.AddSingleton<IRelStorageService, RelStorageService>();
        services.AddSingleton<IDocumentStorageService, DocumentStorageService>();
        services.AddSingleton<IDocumentStorageSASService, DocumentStorageSASService>();
        services.AddSingleton<IContestazioniStorageService, ContestazioniStorageService>();
        services.AddSingleton<PortaleFatture.BE.Infrastructure.Gateway.Storage.AppIO.IAppIoFinancialReportStorageService, PortaleFatture.BE.Infrastructure.Gateway.Storage.AppIO.AppIoFinancialReportStorageService>();


        // rel righe storage
        services.AddSingleton<IRelRigheStorageService, RelRigheStorageService>();
        services.AddSingleton<IRelRigheSospeseStorageService, RelRigheSospeseStorageService>();

        // call azure function
        services.AddSingleton<IBlobStorageNotifiche, BlobStorageNotifiche>();

        // save notifiche
        services.AddSingleton<IFunctionNotificheCaller, FunctionNotificheCaller>();

        services.AddSingleton<IManualiStorageSASService, ManualiStorageSASService>();

        var serviceProvider = services.BuildServiceProvider();
        var options = serviceProvider.GetRequiredService<IPortaleFattureOptions>();
        var logger = serviceProvider.GetRequiredService<ILogger<SynapseService>>();
        
        services.AddSingleton<ISynapseService>(new SynapseService(
            options.Synapse!.SynapseWorkspaceName,
            options.Synapse.ResourceGroupName,
            options.Synapse.SubscriptionId,
            logger)
            );
        
        services.AddSingleton<IServiceWorkFlowFatture>(new ServiceWorkFlowFatture());

        // Registrazione LAZY (factory) e non eager: l'istanza nasce alla prima richiesta che usa il
        // servizio, non all'avvio dell'applicazione. Azure AI Language e' OPZIONALE: senza endpoint il
        // costruttore non solleva ma espone IsConfigured = false, e le tre rotte rispondono 503.
        // La prima versione registrava eager un costruttore che sollevava, e un ambiente senza la
        // sezione Language non faceva partire l'API — non "rompeva le tre rotte": impediva l'avvio del
        // processo (misurato: 206 test di integrazione rossi su 568, tutti quelli che avviano l'app).
        // `options.Language?.` e non `!.`: il `!` silenzia il compilatore, non il runtime.
        //
        // Nessuna chiave: l'autenticazione e' solo con l'identita' Entra ID (DefaultAzureCredential,
        // creata dentro LanguageService — v. il suo costruttore per ruolo ed endpoint richiesti).
        //
        // ATTENZIONE NB: SynapseService, registrato qui sopra, è EAGER e usa `options.Synapse!` — quindi
        //    se un domani mancasse la sezione Synapse sarebbe una NullReferenceException all'avvio. Non
        //    si manifesta solo perché quella sezione è sempre configurata, e perché il suo costruttore
        //    non lancia (assegna e basta).
        services.AddSingleton<ILanguageService>(sp => new LanguageService(
            options.Language?.Endpoint,
            sp.GetRequiredService<ILogger<LanguageService>>(),
            options.Language?.TimeoutSeconds ?? 45,
            options.Language?.MaxChars ?? 5_120,
            options.Language?.MaxCharsSummarize ?? 125_000
        ));

        return services;
    }

    public static IServiceCollection AddAssemblyToModuleRegistration(this IServiceCollection services, Assembly assembly)
    {
        _moduleManager.AddModulesFromAssembly(assembly);
        _moduleManager.RegisterModules(services);

        return services;
    }

    private static IApplicationBuilder MapEndpoints(this WebApplication application)
    {
        return _moduleManager.MapEndpoints(application);
    }

    [DebuggerStepThrough]
    public static WebApplication UseModules(this WebApplication application)
    { 

        application
            .UseCulture()
            .UseSwagger()
            .UseSwaggerUI()
            .UseCors(Module.CORSLabel)
            .UseHttpsRedirection()
            .UseExceptionHandler(exceptionHandlerApp =>
                exceptionHandlerApp.Run(context =>
                {
                    var exceptionHandlerPathFeature = context.Features.Get<IExceptionHandlerPathFeature>();
                    var exception = exceptionHandlerPathFeature?.Error;
                    var problem = exception switch
                    {
                        UploadException => Results.Problem(statusCode: StatusCodes.Status409Conflict, detail: exception.Message),
                        SessionException => Results.Problem(statusCode: StatusCodes.Status419AuthenticationTimeout, detail: exception.Message),
                        ConfigurationException => Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: exception.Message),
                        SecurityException => Results.Problem(statusCode: StatusCodes.Status401Unauthorized),
                        RoleException => Results.Problem(statusCode: StatusCodes.Status403Forbidden),
                        DomainException => Results.Problem(statusCode: StatusCodes.Status500InternalServerError, detail: exception.Message),
                        ValidationException => Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: exception.Message),
                        NotFoundException => Results.Problem(statusCode: StatusCodes.Status404NotFound, detail: exception.Message),
                        // ORDINE SIGNIFICATIVO: UpstreamTimeoutException deriva da UpstreamServiceException,
                        // quindi va elencata PRIMA, altrimenti la base la cattura e il 504 non esce mai.
                        // 504 = non ha risposto in tempo;
                        // 502 = ha risposto male (quota, credenziale, rete).
                        // Entrambi diversi dal 404 ("nessun risultato") e dal 500 ("errore nostro").
                        UpstreamTimeoutException => Results.Problem(statusCode: StatusCodes.Status504GatewayTimeout, detail: exception.Message),
                        UpstreamServiceException => Results.Problem(statusCode: StatusCodes.Status502BadGateway, detail: exception.Message),
                        not null => Results.Problem(statusCode: StatusCodes.Status500InternalServerError, detail: exception.Message),
                        _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError, detail: "Generic error, contact system administrator")
                    };
                    return problem.ExecuteAsync(context);
                }));

        application.UseForwardedHeaders(new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        });

        application
            .MapHealthChecks(Module.HealthcheckLabel)
            .WithMetadata(new AllowAnonymousAttribute());

        application
            .UseAuthentication()
            .UseAuthorization();

        application
            .MapEndpoints();

        application.UseMiddleware<NonceMultiTabsMiddleware>();

        return application;
    }

    private static IServiceCollection AddInfrastructure(
    this IServiceCollection services)
    { 
        services
            .AddPersistence(); 

        services
            .AddPortaleFattureHealthChecks();

        services.AddMediatR(x => x.RegisterServicesFromAssembly(typeof(RootInfrastructure).Assembly));

        services.Configure<JsonOptions>(options =>
        {
            options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            options.SerializerOptions.WriteIndented = true;
            options.SerializerOptions.IncludeFields = true;
        });

        services.AddHttpClient();
        services.AddSingleton<ISelfCareHttpClient, SelfCareHttpClient>();
        services.AddSingleton<IPagoPAHttpClient, PagoPAHttpClient>();
        services.AddSingleton<ISelfCareOnBoardingHttpClient, SelfCareOnBoardingHttpClient>();
        //services.AddSingleton<ISelfCareOnBoardingHttpClient, MockSelfCareOnBoardingHttpClient>();
        //services.AddSingleton<ISupportAPIServiceHttpClient, MockSupportAPIServiceHttpClient>();
        //re-run
        services.AddSingleton<ISupportAPIServiceHttpClient, SupportAPIServiceHttpClient>();
        services.AddSingleton<IMicrosoftGraphHttpClient, MicrosoftGraphHttpClient>();

        var hostingEnvironment = services
            .BuildServiceProvider()
            .GetRequiredService<IWebHostEnvironment>();
        var rootPath = hostingEnvironment.ContentRootPath;
        services.AddSingleton<IDocumentBuilder>(new DocumentBuilder(rootPath));
        return services;
    }

    private static IServiceCollection AddIdentities(this IServiceCollection services, IPortaleFattureOptions options)
    {
        var jwtAuth = options.JWT!;
        services
            .AddScoped<ITokenService>(_ => new JwtTokenService(jwtAuth))
            .AddScoped<IIdentityUsersService, IdentityUsersService>()
            .AddSingleton<ISelfCareTokenService, SelfCareTokenService>()
            .AddSingleton<IPagoPATokenService, PagoPATokenService>()
            .AddSingleton<IProfileService, ProfileService>()
            .AddSingleton<IAesEncryption>(new AesEncryption(jwtAuth.Secret!));

        services
            .AddAuthorization();

        return services;
    }

    private static IServiceCollection AddJwtOrApiKeyAuthentication(this IServiceCollection services, IPortaleFattureOptions foptions)
    {
        IdentityModelEventSource.ShowPII = true;
        services
           .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
           .AddJwtBearer(options => options.JwtAuthenticationConfiguration(foptions.JWT!));

        services.AddAuthorizationBuilder()
        .AddPolicy(Module.SelfCarePolicy, policy =>
            policy
                .RequireClaim(Module.SelfCarePolicyClaim, AuthType.SELFCARE)
                .RequireClaim(Module.SelfCarePolicyProfiloClaim,
                    Profilo.PubblicaAmministrazione,
                    Profilo.GestorePubblicoServizio,
                    Profilo.SocietaControlloPubblico,
                    Profilo.PrestatoreServiziPagamento,
                    Profilo.AssicurazioniIVASS,
                    Profilo.StazioneAppaltanteANAC,
                    Profilo.PartnerTecnologico)
                )
        .AddPolicy(Module.PagoPAPolicy, policy =>
            policy
                .RequireClaim(Module.SelfCarePolicyClaim, AuthType.PAGOPA))
        .AddPolicy(Module.PagoPARtpPolicy, policy =>
            policy
                .RequireClaim(Module.SelfCarePolicyClaim, AuthType.PAGOPA)
                .RequireClaim(CustomClaim.Prodotto, ProductRoles.PagoPARtp))
        .AddPolicy(Module.SelfCareRecapitistaPolicy, policy =>
            policy
                .RequireClaim(Module.SelfCarePolicyClaim, AuthType.SELFCARE)
                .RequireClaim(Module.SelfCarePolicyProfiloClaim, 
                    Profilo.Recapitista) 
                )
        .AddPolicy(Module.SelfCareConsolidatorePolicy, policy =>
            policy
                .RequireClaim(Module.SelfCarePolicyClaim, AuthType.SELFCARE)
                .RequireClaim(Module.SelfCarePolicyProfiloClaim,
                    Profilo.Consolidatore)
                );
        services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();
        return services;
    }

    public static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        var options = services
            .BuildServiceProvider()
            .GetRequiredService<IPortaleFattureOptions>();

        var dbConnectionString = options.ConnectionString ??
              throw new ConfigurationException("Db connection string not configured");

        var fattureSchema = options.FattureSchema ??
                      throw new ConfigurationException($"Db schema fatture not existent");

        var selfCareSchema = options.SelfCareSchema ??
              throw new ConfigurationException($"Db schema fatture not existent");

        services.AddSingleton<ISelfCareDbContextFactory>(new DbContextFactory(dbConnectionString, selfCareSchema));
        services.AddSingleton<IFattureDbContextFactory>(new DbContextFactory(dbConnectionString, fattureSchema));
        services.AddSingleton<IScadenziarioService, ScadenziarioService>();

        return services;
    }

    private static IServiceCollection AddPortaleFattureHealthChecks(
        this IServiceCollection services)
    {
        services
            .AddHealthChecks();
        return services;
    }


    [DebuggerStepThrough]
    private static RouteHandlerBuilder SetOpenApi(this RouteHandlerBuilder builder, string[] tags, string? name = null,
        string? displayName = null, string? description = null, string? summary = null, string? securityPolicy = null,
        params object[] metadata)
    {
        var result = builder
            .WithOpenApi()
            .RequireCors(Module.CORSLabel)
            .WithTags(tags);

        if (securityPolicy is not null)
            builder.RequireAuthorization(securityPolicy);
        else
            builder.RequireAuthorization();

        if (name is not null)
            result = result.WithSummary(name);

        if (displayName is not null)
            result = result.WithName(displayName);

        if (description is not null)
            result = result.WithDescription(description);

        if (summary is not null)
            result = result.WithSummary(summary);

        if (metadata.Any())
            result = result.WithMetadata(metadata);

        return result;
    }

    [DebuggerStepThrough]
    public static RouteHandlerBuilder SetOpenApi(this RouteHandlerBuilder builder, string groupName,
        string? name = null,
        string? displayName = null, string? description = null, string? summary = null, string? securityPolicy = null,
        params object[] metadata)
    {
        return builder
            .SetOpenApi(new[] { groupName }, name, displayName, description, summary,
            securityPolicy, metadata);
    }
}