using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries;

/// <summary>
/// Canoni RTP applicati ai contratti in un mese, per il report "Canoni RTP" (api/rtp/canoni/download).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpCanoniApplicatiQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<RtpCanoneApplicatoDto>>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;

    /// <summary>
    /// Anno; null = l'ultimo anno disponibile.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Mese (1-12); null = l'ultimo mese disponibile dell'anno.
    /// </summary>
    public int? Month { get; set; }

    /// <summary>
    /// Codici delle tipologie di contratto; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }
}
