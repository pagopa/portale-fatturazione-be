using MediatR;
using PortaleFatture.BE.Core.Auth;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;

/// <summary>
/// Anni con contratti RTP, per il filtro "Anno" dell'anagrafica (api/rtp/contracts/years).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpContrattiAnniQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<int>>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;
}
