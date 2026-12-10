using PortaleFatture.BE.Api.Modules.RTP.Canoni.Request;
using PortaleFatture.BE.Api.Modules.RTP.Canoni.Response;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;

namespace PortaleFatture.BE.Api.Modules.RTP.Canoni.Extensions;

/// <summary>
/// Mapping request → query e DTO → response della pagina "Canoni" RTP, più il report Excel.
/// </summary>
public static class RtpCanoniExtensions
{
    /// <summary>
    /// Converte la richiesta nella query del listino. Liste vuote = nessun filtro.
    /// </summary>
    /// <param name="req">La richiesta con periodo e tipologie.</param>
    /// <param name="authInfo">Le informazioni di autenticazione dell'utente.</param>
    /// <returns>La query del listino.</returns>
    public static RtpCanoniQuery Map(this RtpCanoniRequest req, AuthenticationInfo authInfo)
        => new(authInfo)
        {
            Year = req.Year,
            Month = req.Month,
            Tipologie = req.Tipologie.IsNullNotAny() ? null : req.Tipologie
        };

    /// <summary>
    /// Converte la richiesta nella query dei canoni applicati (report). Liste vuote = nessun filtro.
    /// </summary>
    /// <param name="req">La richiesta con periodo e tipologie.</param>
    /// <param name="authInfo">Le informazioni di autenticazione dell'utente.</param>
    /// <returns>La query dei canoni applicati.</returns>
    public static RtpCanoniApplicatiQuery MapApplicati(this RtpCanoniRequest req, AuthenticationInfo authInfo)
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
    public static IEnumerable<RtpCanoneResponse> Map(this IEnumerable<RtpCanoneDto> voci)
        => voci.Select(x => new RtpCanoneResponse
        {
            TipologiaContratto = x.TipologiaContratto,
            Componente = x.Componente,
            Descrizione = x.Descrizione,
            TrxDa = x.TrxDa,
            TrxA = x.TrxA,
            Importo = x.Importo,
            Unita = x.Unita,
            DataInizioValidita = x.DataInizioValidita,
            DataFineValidita = x.DataFineValidita
        });

    /// <summary>
    /// Report "Canoni RTP": uno sheet per tipologia di contratto, nell'ordine dei requisiti e sempre tutti
    /// e tre, anche vuoti.
    /// </summary>
    /// <param name="righe">I canoni applicati da esportare.</param>
    /// <returns>Il file xlsx, posizionato all'inizio.</returns>
    public static MemoryStream ToExcelCanoni(this IEnumerable<RtpCanoneApplicatoDto> righe)
    {
        var content = righe.FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetCanoni).ToExcel();
        content.Seek(0, SeekOrigin.Begin);
        return content;
    }
}
