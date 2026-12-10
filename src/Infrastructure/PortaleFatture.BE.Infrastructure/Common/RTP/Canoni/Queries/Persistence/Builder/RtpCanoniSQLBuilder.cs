using PortaleFatture.BE.Infrastructure.Common.RTP.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence.Builder;

/// <summary>
/// Query della pagina "Canoni" RTP (PF-1040): listino su [be].[vwRtpCanoni] e canone applicato su
/// [be].[vwRtpCanoniApplicati]. Nessun calcolo: si legge, si filtra e si ordina.
/// </summary>
public static class RtpCanoniSQLBuilder
{
    private const string VistaListino = "[be].[vwRtpCanoni]";

    private const string VistaApplicati = "[be].[vwRtpCanoniApplicati]";

    private static readonly string _listino =
    $@"
        SELECT
         [tipologia_contratto] AS TipologiaContratto
        ,[componente] AS Componente
        ,[descrizione] AS Descrizione
        ,[trx_da] AS TrxDa
        ,[trx_a] AS TrxA
        ,[importo] AS Importo
        ,[unita] AS Unita
        ,[data_inizio_validita] AS DataInizioValidita
        ,[data_fine_validita] AS DataFineValidita
        FROM {VistaListino}
    ";

    /// <summary>
    /// Listino dei canoni con i filtri richiesti. La validità è un'intersezione con il periodo
    /// (@Inizio-@Fine, estremi inclusi; fine validità null = ancora valida). L'ordine per tipologia lo dà il
    /// chiamante; dentro la tipologia le voci sono per estremo inferiore della fascia (fisso prima della fee).
    /// </summary>
    /// <param name="conPeriodo">true se va filtrato per validità sul periodo.</param>
    /// <param name="conTipologie">true se va filtrato per tipologia di contratto (@Tipologie).</param>
    /// <returns>La query SQL completa.</returns>
    public static string SelectListino(bool conPeriodo, bool conTipologie)
    {
        List<string> where = [];
        if (conPeriodo)
            where.Add("[data_inizio_validita] <= @Fine AND ([data_fine_validita] IS NULL OR [data_fine_validita] >= @Inizio)");
        if (conTipologie)
            where.Add("[tipologia_contratto] IN @Tipologie");
        var filtro = where.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", where);
        return _listino + filtro + " ORDER BY [tipologia_contratto], [trx_da], [componente]";
    }

    private static readonly string _applicati =
    $@"
        SELECT
         [contract_id] AS ContractId
        ,[institution_id] AS InstitutionId
        ,[name] AS Name
        ,[tax_code] AS TaxCode
        ,[tipologia_contratto] AS TipologiaContratto
        ,[tipologia_contratto_descrizione] AS TipologiaContrattoDescrizione
        ,[tsp_id] AS TspId
        ,[tsp_name] AS TspName
        ,[year] AS Year
        ,[month] AS Month
        ,[trx_anno_precedente] AS TrxAnnoPrecedente
        ,[fascia] AS Fascia
        ,[canone] AS Canone
        ,[num_rtp] AS NumRtp
        ,[num_rtp_oltre_soglia] AS NumRtpOltreSoglia
        ,[fee] AS Fee
        ,[totale] AS Totale
        FROM {VistaApplicati}
    ";

    /// <summary>
    /// Canoni applicati del periodo risolto (ultimo mese disponibile se assente), con l'eventuale filtro per
    /// tipologia, ordinati per ragione sociale e contratto.
    /// </summary>
    /// <param name="conTipologie">true se va filtrato per tipologia di contratto (@Tipologie).</param>
    /// <returns>La query SQL completa, con le DECLARE del periodo (parametri @Year e @Month).</returns>
    public static string SelectApplicati(bool conTipologie)
    {
        var where = " WHERE [year] = @anno AND [month] = @mese" + (conTipologie ? " AND [tipologia_contratto] IN @Tipologie" : string.Empty);
        return RtpPeriodo.Declare(VistaApplicati) + _applicati + where + " ORDER BY [name], [contract_id]";
    }
}
