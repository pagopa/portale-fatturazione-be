using MediatR;
using PortaleFatture.BE.Core.Auth;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;

/// <summary>
/// Mesi di un anno con contratti RTP, per il filtro "Mese" dell'anagrafica (api/rtp/contracts/months).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpContrattiMesiQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<int>>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;

    /// <summary>
    /// Anno di cui elencare i mesi; null = l'ultimo anno disponibile.
    /// </summary>
    public int? Year { get; set; }
}
