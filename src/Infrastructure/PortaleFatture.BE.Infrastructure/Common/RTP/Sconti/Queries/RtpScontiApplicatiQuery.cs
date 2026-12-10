using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries;

/// <summary>
/// Sconti RTP applicati in un mese, per il report "Sconti RTP" (api/rtp/sconti/download).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpScontiApplicatiQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<RtpScontoApplicatoDto>>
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
    /// Codici delle tipologie di sconto; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }
}
