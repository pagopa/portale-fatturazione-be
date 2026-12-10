using Microsoft.AspNetCore.Cors;
using PortaleFatture.BE.Api.Infrastructure;

namespace PortaleFatture.BE.Api.Modules.RTP.Canoni;

/// <summary>
/// Registrazione delle rotte della pagina "Canoni" RTP (PF-1040).
/// </summary>
public partial class RtpCanoniModule
{
    /// <summary>
    /// Registra le rotte api/rtp/canoni (listino) e api/rtp/canoni/download (report Excel).
    /// </summary>
    /// <param name="endpointRouteBuilder">Il builder delle rotte dell'applicazione.</param>
    public void RegisterEndpoints(IEndpointRouteBuilder endpointRouteBuilder)
    {
        endpointRouteBuilder
           .MapPost("api/rtp/canoni", PostRtpCanoni)
           .WithName("Permette di visualizzare il listino dei canoni RTP.")
           .SetOpenApi(Module.DatiCanoniLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));

        endpointRouteBuilder
           .MapPost("api/rtp/canoni/download", PostRtpCanoniDownload)
           .WithName("Permette di scaricare il report dei canoni RTP applicati.")
           .SetOpenApi(Module.DatiCanoniLabelRtp)
           .WithMetadata(new EnableCorsAttribute(policyName: Module.CORSLabel));
    }
}
