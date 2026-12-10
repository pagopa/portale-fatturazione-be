using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;

/// <summary>
/// Tipologie di contratto RTP presenti nell'anagrafica, per il filtro "Tipologia contratto" (api/rtp/contracts/tipologie).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpContrattiTipologieQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<RtpCodiceDescrizioneDto>>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;
}
