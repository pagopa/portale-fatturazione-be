using PortaleFatture.BE.Api.Modules.RTP.Sconti.Request;
using PortaleFatture.BE.Api.Modules.RTP.Sconti.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries;

namespace PortaleFatture.BE.Api.Modules.RTP.Sconti.Extensions;

/// <summary>
/// Mapping request → query e DTO → response della pagina "Scontistiche" RTP, più il report Excel.
/// </summary>
public static class RtpScontiExtensions
{
    /// <summary>
    /// Converte la richiesta nella query del listino (il mese non serve). Liste vuote = nessun filtro.
    /// </summary>
    /// <param name="req">La richiesta con anno e tipologie.</param>
    /// <param name="authInfo">Le informazioni di autenticazione dell'utente.</param>
    /// <returns>La query del listino.</returns>
    public static RtpScontiQuery Map(this RtpScontiRequest req, AuthenticationInfo authInfo)
        => new(authInfo)
        {
            Year = req.Year,
            Tipologie = req.Tipologie.IsNullNotAny() ? null : req.Tipologie
        };

    /// <summary>
    /// Converte la richiesta nella query degli sconti applicati (report). Liste vuote = nessun filtro.
    /// </summary>
    /// <param name="req">La richiesta con periodo e tipologie.</param>
    /// <param name="authInfo">Le informazioni di autenticazione dell'utente.</param>
    /// <returns>La query degli sconti applicati.</returns>
    public static RtpScontiApplicatiQuery MapApplicati(this RtpScontiRequest req, AuthenticationInfo authInfo)
        => new(authInfo)
        {
            Year = req.Year,
            Month = req.Month,
            Tipologie = req.Tipologie.IsNullNotAny() ? null : req.Tipologie
        };

    /// <summary>
    /// Converte le voci del listino nella risposta, nello stesso ordine.
    /// </summary>
    /// <param name="voci">Le voci lette dalla vista.</param>
    /// <returns>Le voci della risposta.</returns>
    public static IEnumerable<RtpScontoResponse> Map(this IEnumerable<RtpScontoDto> voci)
        => voci.Select(x => new RtpScontoResponse
        {
            TipologiaSconto = x.TipologiaSconto,
            Descrizione = x.Descrizione,
            Anno = x.Anno,
            SpAggregatiDa = x.SpAggregatiDa,
            SpAggregatiA = x.SpAggregatiA,
            Percentuale = x.Percentuale,
            Note = x.Note
        });

    /// <summary>
    /// Report "Sconti RTP": uno sheet per tipologia di sconto (PSP pagoPA, Altri, TSP), nell'ordine dei
    /// requisiti e sempre tutti e tre, anche vuoti.
    /// </summary>
    /// <param name="righe">Gli sconti applicati da esportare.</param>
    /// <returns>Il file xlsx, posizionato all'inizio.</returns>
    public static MemoryStream ToExcelSconti(this IEnumerable<RtpScontoApplicatoDto> righe)
    {
        var content = righe.FillRtpSheets(x => x.TipologiaSconto, RtpTipologiaSconto.SheetSconti).ToExcel();
        content.Seek(0, SeekOrigin.Begin);
        return content;
    }
}
