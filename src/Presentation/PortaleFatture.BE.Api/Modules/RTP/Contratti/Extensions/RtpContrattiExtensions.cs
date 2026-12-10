using PortaleFatture.BE.Api.Modules.RTP.Contratti.Request;
using PortaleFatture.BE.Api.Modules.RTP.Contratti.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;

namespace PortaleFatture.BE.Api.Modules.RTP.Contratti.Extensions;

/// <summary>
/// Mapping request → query e DTO → response dell'anagrafica contratti RTP, più il report Excel.
/// </summary>
public static class RtpContrattiExtensions
{
    /// <summary>
    /// Converte la richiesta della griglia o del download nella query di ricerca. Liste vuote = nessun filtro.
    /// </summary>
    /// <param name="req">La richiesta con periodo e filtri.</param>
    /// <param name="authInfo">Le informazioni di autenticazione dell'utente.</param>
    /// <param name="page">Il numero di pagina, facoltativo (assente nel download).</param>
    /// <param name="pageSize">La dimensione della pagina, facoltativa (assente nel download).</param>
    /// <returns>La query di ricerca.</returns>
    public static RtpContrattiQueryGetByRicerca Map(this RtpContrattiRequest req, AuthenticationInfo authInfo, int? page = null, int? pageSize = null)
    {
        return new RtpContrattiQueryGetByRicerca(authInfo)
        {
            Page = page,
            Size = pageSize,
            Year = req.Year,
            Month = req.Month,
            Tipologie = req.Tipologie.IsNullNotAny() ? null : req.Tipologie,
            ContractIds = req.ContractIds.IsNullNotAny() ? null : req.ContractIds
        };
    }

    /// <summary>
    /// Converte la richiesta dell'anno nella query dei mesi.
    /// </summary>
    /// <param name="req">La richiesta con l'anno.</param>
    /// <param name="authInfo">Le informazioni di autenticazione dell'utente.</param>
    /// <returns>La query dei mesi.</returns>
    public static RtpContrattiMesiQuery MapMesi(this RtpAnnoRequest req, AuthenticationInfo authInfo)
        => new(authInfo) { Year = req.Year };

    /// <summary>
    /// Converte le voci di un filtro a codici nella risposta, nello stesso ordine.
    /// </summary>
    /// <param name="voci">Le voci lette dalla vista.</param>
    /// <returns>Le voci della risposta.</returns>
    public static IEnumerable<RtpCodiceDescrizioneResponse> Map(this IEnumerable<RtpCodiceDescrizioneDto> voci)
        => voci.Select(x => new RtpCodiceDescrizioneResponse { Codice = x.Codice, Descrizione = x.Descrizione });

    /// <summary>
    /// Converte la lista dei contratti nella risposta della griglia.
    /// </summary>
    /// <param name="dto">I contratti della pagina e il conteggio totale.</param>
    /// <returns>La risposta della griglia.</returns>
    public static RtpContrattiListResponse Map(this RtpContrattiListDto dto)
    {
        return new RtpContrattiListResponse
        {
            Count = dto.Count,
            Contratti = dto.Contratti?.Select(x => new RtpContrattoResponse
            {
                ContractId = x.ContractId,
                InstitutionId = x.InstitutionId,
                Name = x.Name,
                TaxCode = x.TaxCode,
                TipologiaContratto = x.TipologiaContratto,
                TipologiaContrattoDescrizione = x.TipologiaContrattoDescrizione,
                TspId = x.TspId,
                TspName = x.TspName,
                DataAdesione = x.DataAdesione,
                Year = x.Year,
                Month = x.Month
            })
        };
    }

    /// <summary>
    /// Report "Anagrafica": uno sheet per tipologia di contratto, nell'ordine dei requisiti e sempre tutti
    /// e tre, anche vuoti. Le righe sono le stesse della griglia, senza paginazione.
    /// </summary>
    /// <param name="dto">I contratti da esportare.</param>
    /// <returns>Il file xlsx, posizionato all'inizio.</returns>
    public static MemoryStream ToExcelAnagrafica(this RtpContrattiListDto dto)
    {
        var content = (dto.Contratti ?? []).FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetAnagrafica).ToExcel();
        content.Seek(0, SeekOrigin.Begin);
        return content;
    }
}
