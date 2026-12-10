using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries;

/// <summary>
/// Listino dei canoni RTP per la griglia della pagina "Canoni" (api/rtp/canoni).
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpCanoniQuery(IAuthenticationInfo authenticationInfo) : IRequest<IEnumerable<RtpCanoneDto>>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;

    /// <summary>
    /// Anno: restano le voci valide almeno un giorno dell'anno (o del mese, se c'è); null = listino completo.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Mese (1-12): restringe la validità al mese; ignorato se manca l'anno.
    /// </summary>
    public int? Month { get; set; }

    /// <summary>
    /// Codici delle tipologie di contratto; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }
}
