using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;

/// <summary>
/// Ricerca dei contratti RTP di un mese, per la griglia e per il download Excel dell'anagrafica.
/// </summary>
/// <param name="authenticationInfo">Le informazioni di autenticazione dell'utente che effettua la richiesta.</param>
public class RtpContrattiQueryGetByRicerca(IAuthenticationInfo authenticationInfo) : IRequest<RtpContrattiListDto>
{
    /// <summary>
    /// Le informazioni di autenticazione dell'utente che effettua la richiesta.
    /// </summary>
    public IAuthenticationInfo AuthenticationInfo { get; internal set; } = authenticationInfo;

    /// <summary>
    /// Numero di pagina (da 1). La paginazione si applica solo se sono valorizzati sia Page sia Size.
    /// </summary>
    public int? Page { get; set; }

    /// <summary>
    /// Dimensione della pagina. La paginazione si applica solo se sono valorizzati sia Page sia Size.
    /// </summary>
    public int? Size { get; set; }

    /// <summary>
    /// Anno; null = l'ultimo anno disponibile.
    /// </summary>
    public int? Year { get; set; }

    /// <summary>
    /// Mese (1-12); null = l'ultimo mese disponibile dell'anno. La griglia mostra sempre un solo mese:
    /// la vista ha una riga per contratto e mese.
    /// </summary>
    public int? Month { get; set; }

    /// <summary>
    /// Codici delle tipologie di contratto; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? Tipologie { get; set; }

    /// <summary>
    /// Contratti da cercare; null o vuoto = nessun filtro.
    /// </summary>
    public string[]? ContractIds { get; set; }
}
