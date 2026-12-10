using Microsoft.AspNetCore.Cors;
using PortaleFatture.BE.Api.Infrastructure;

namespace PortaleFatture.BE.Api.Modules.RTP.Sconti;

/// <summary>
/// Registrazione delle rotte della pagina "Scontistiche" RTP (PF-1040).
/// </summary>
public partial class RtpScontiModule
{
    /// <summary>
    /// Registra le rotte api/rtp/sconti (listino) e api/rtp/sconti/download (report Excel).
    /// </summary>
    /// <param name="endpointRouteBuilder">Il builder delle rotte dell'applicazione.</param>
    public void RegisterEndpoints(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder
           .MapPost("api/rtp/sconti", PostRtpSconti)
           .WithName("Permette di visualizzare il listino degli sconti RTP.")
           .SetOpenApi(Module.DatiScontiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));

        endpointRouteBuilder
           .MapPost("api/rtp/sconti/download", PostRtpScontiDownload)
           .WithName("Permette di scaricare il report degli sconti RTP applicati.")
           .SetOpenApi(Module.DatiScontiLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));
    }
}
