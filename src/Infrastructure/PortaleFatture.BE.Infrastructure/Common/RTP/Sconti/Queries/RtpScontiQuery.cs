using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries;

/// <summary>
/// Listino degli sconti RTP per la griglia della pagina "Scontistiche" (api/rtp/sconti).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpScontiQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<RtpScontoDto>>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;

    /// <summary>
    /// Anno: restano gli sconti di adesione di quell'anno e le fasce TSP, che non hanno anno; null = listino completo.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Codici delle tipologie di sconto; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }
}
