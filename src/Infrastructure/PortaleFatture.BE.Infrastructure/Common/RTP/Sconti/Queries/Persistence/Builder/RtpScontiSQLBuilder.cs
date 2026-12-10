using PortaleFatture.BE.Infrastructure.Common.RTP.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence.Builder;

/// <summary>
/// Query della pagina "Scontistiche" RTP (PF-1040): listino su [be].[vwRtpSconti] e sconti applicati su
/// [be].[vwRtpScontiApplicati]. Nessun calcolo: si legge, si filtra e si ordina.
/// </summary>
public static class RtpScontiSQLBuilder
{
    private const string VistaListino = "[be].[vwRtpSconti]";

    private const string VistaApplicati = "[be].[vwRtpScontiApplicati]";

    private static readonly string _listino =
    $@"
        SELECT
         [tipologia_sconto] AS TipologiaSconto
        ,[descrizione] AS Descrizione
        ,[anno] AS Anno
        ,[sp_aggregati_da] AS SpAggregatiDa
        ,[sp_aggregati_a] AS SpAggregatiA
        ,[percentuale] AS Percentuale
        ,[note] AS Note
        FROM {VistaListino}
    ";

    /// <summary>
    /// Listino degli sconti con i filtri richiesti. L'anno (@Year) filtra solo le voci che ne hanno uno (gli
    /// sconti di adesione): le fasce TSP, senza anno, restano sempre. L'ordine per tipologia lo dà il
    /// chiamante; dentro la tipologia le voci sono per anno e per fascia.
    /// </summary>
    /// <param name="conAnno">true se va filtrato per anno.</param>
    /// <param name="conTipologie">true se va filtrato per tipologia di sconto (@Tipologie).</param>
    /// <returns>La query SQL completa.</returns>
    public static string SelectListino(bool conAnno, bool conTipologie)
    {
        List<string> where = [];
        if (conAnno)
            where.Add("([anno] IS NULL OR [anno] = @Year)");
        if (conTipologie)
            where.Add("[tipologia_sconto] IN @Tipologie");
        var filtro = where.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", where);
        return _listino + filtro + " ORDER BY [tipologia_sconto], [anno], [sp_aggregati_da]";
    }

    private static readonly string _applicati =
    $@"
        SELECT
         [tipologia_sconto] AS TipologiaSconto
        ,[contract_id] AS ContractId
        ,[institution_id] AS InstitutionId
        ,[tsp_id] AS TspId
        ,[name] AS Name
        ,[year] AS Year
        ,[month] AS Month
        ,[sp_aggregati] AS SpAggregati
        ,[imponibile] AS Imponibile
        ,[percentuale] AS Percentuale
        ,[importo_sconto] AS ImportoSconto
        FROM {VistaApplicati}
    ";

    /// <summary>
    /// Sconti applicati del periodo risolto (ultimo mese disponibile se assente), con l'eventuale filtro per
    /// tipologia, ordinati per ragione sociale, contratto e TSP.
    /// </summary>
    /// <param name="conTipologie">true se va filtrato per tipologia di sconto (@Tipologie).</param>
    /// <returns>La query SQL completa, con le DECLARE del periodo (parametri @Year e @Month).</returns>
    public static string SelectApplicati(bool conTipologie)
    {
        var where = " WHERE [year] = @anno AND [month] = @mese" + (conTipologie ? " AND [tipologia_sconto] IN @Tipologie" : string.Empty);
        return RtpPeriodo.Declare(VistaApplicati) + _applicati + where + " ORDER BY [name], [contract_id], [tsp_id]";
    }
}
