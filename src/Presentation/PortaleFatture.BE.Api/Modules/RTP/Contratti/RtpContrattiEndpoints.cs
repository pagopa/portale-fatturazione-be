using Microsoft.AspNetCore.Cors;
using PortaleFatture.BE.Api.Infrastructure;

namespace PortaleFatture.BE.Api.Modules.RTP.Contratti;

/// <summary>
/// Registrazione delle rotte dell'anagrafica contratti RTP (PF-1040).
/// </summary>
public partial class RtpContrattiModule
{
    /// <summary>
    /// Registra le rotte api/rtp/contracts*: filtri Anno, Mese e Tipologia, griglia e download Excel.
    /// </summary>
    /// <param name="endpointRouteBuilder">Il builder delle rotte dell'applicazione.</param>
    public void RegisterEndpoints(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder
           .MapGet("api/rtp/contracts/years", GetRtpContrattiAnni)
           .WithName("Permette di visualizzare gli anni dei contratti RTP.")
           .SetOpenApi(Module.DatiContrattiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));

        endpointRouteBuilder
           .MapPost("api/rtp/contracts/months", PostRtpContrattiMesi)
           .WithName("Permette di visualizzare i mesi dei contratti RTP di un anno.")
           .SetOpenApi(Module.DatiContrattiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));

        endpointRouteBuilder
           .MapGet("api/rtp/contracts/tipologie", GetRtpContrattiTipologie)
           .WithName("Permette di visualizzare le tipologie dei contratti RTP.")
           .SetOpenApi(Module.DatiContrattiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));

        endpointRouteBuilder
           .MapPost("api/rtp/contracts", PostRtpContratti)
           .WithName("Permette di visualizzare i contratti RTP.")
           .SetOpenApi(Module.DatiContrattiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));

        endpointRouteBuilder
           .MapPost("api/rtp/contracts/download", PostRtpContrattiDownload)
           .WithName("Permette di scaricare il report Anagrafica dei contratti RTP.")
           .SetOpenApi(Module.DatiContrattiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));
    }
}
