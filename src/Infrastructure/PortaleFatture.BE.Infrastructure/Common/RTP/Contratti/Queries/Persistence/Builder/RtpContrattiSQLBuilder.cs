namespace PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence.Builder;

/// <summary>
/// Query dell'anagrafica contratti RTP sulla vista [be].[vwRtpContracts] (una riga per contratto e mese,
/// PF-1040). Nessun calcolo: si legge, si filtra e si pagina.
/// </summary>
public static class RtpContrattiSQLBuilder
{
    private const string Vista = "[be].[vwRtpContracts]";

    private static readonly string _offSet = " OFFSET (@Page-1)*@Size ROWS FETCH NEXT @Size ROWS ONLY";

    /// <summary>
    /// Clausola di paginazione OFFSET/FETCH (parametri @Page e @Size).
    /// </summary>
    /// <returns>La clausola SQL di paginazione.</returns>
    public static string OffSet() => _offSet;

    /// <summary>
    /// Ordinamento della griglia: per ragione sociale, poi per contratto, così l'ordine resta stabile fra
    /// le pagine anche con enti omonimi.
    /// </summary>
    /// <returns>La clausola ORDER BY.</returns>
    public static string OrderBy() => " ORDER BY [name], [contract_id]";

    private static readonly string _anno =
        $" DECLARE @anno int = COALESCE(@Year, (SELECT MAX([year]) FROM {Vista}));";

    private static readonly string _mese =
        $" DECLARE @mese int = COALESCE(@Month, (SELECT MAX([month]) FROM {Vista} WHERE [year] = @anno));";

    /// <summary>
    /// Risolve l'anno nella variabile @anno: anno assente = ultimo anno della vista.
    /// </summary>
    /// <returns>La DECLARE di @anno (parametro @Year, facoltativo).</returns>
    public static string PeriodoAnno() => _anno;

    /// <summary>
    /// Risolve il periodo nelle variabili @anno e @mese: anno assente = ultimo anno della vista, mese
    /// assente = ultimo mese di quell'anno. Va anteposto alle SELECT che filtrano con <see cref="Where"/>.
    /// </summary>
    /// <returns>Le DECLARE di @anno e @mese (parametri @Year e @Month, facoltativi).</returns>
    public static string Periodo() => _anno + _mese;

    private static readonly string _sql =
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
        ,[data_adesione] AS DataAdesione
        ,[year] AS Year
        ,[month] AS Month
        FROM {Vista}
    ";

    /// <summary>
    /// Seleziona i contratti dalla vista, senza WHERE né ORDER BY.
    /// </summary>
    /// <returns>La query SQL.</returns>
    public static string SelectAll() => _sql;

    /// <summary>
    /// Conta i contratti della vista, senza WHERE.
    /// </summary>
    /// <returns>La query SQL di conteggio.</returns>
    public static string SelectAllCount() => $" SELECT COUNT(*) FROM {Vista}";

    /// <summary>
    /// Filtro della griglia: sempre il periodo risolto da <see cref="Periodo"/>, più tipologie
    /// (@Tipologie) e contratti (@ContractIds) se richiesti.
    /// </summary>
    /// <param name="conTipologie">true se va filtrato per tipologia di contratto.</param>
    /// <param name="conContratti">true se va filtrato per contratto.</param>
    /// <returns>La clausola WHERE.</returns>
    public static string Where(bool conTipologie, bool conContratti)
    {
        List<string> where = ["[year] = @anno", "[month] = @mese"];
        if (conTipologie)
            where.Add("[tipologia_contratto] IN @Tipologie");
        if (conContratti)
            where.Add("[contract_id] IN @ContractIds");
        return " WHERE " + string.Join(" AND ", where);
    }

    /// <summary>
    /// Anni distinti, dal più recente.
    /// </summary>
    /// <returns>La query SQL completa.</returns>
    public static string SelectAnni() => $" SELECT DISTINCT [year] FROM {Vista} ORDER BY [year] DESC";

    /// <summary>
    /// Mesi distinti dell'anno risolto in @anno, in ordine crescente. Va preceduta da <see cref="PeriodoAnno"/>.
    /// </summary>
    /// <returns>La query SQL.</returns>
    public static string SelectMesi() => $" SELECT DISTINCT [month] FROM {Vista} WHERE [year] = @anno ORDER BY [month]";

    /// <summary>
    /// Tipologie di contratto distinte con la loro descrizione. L'ordine lo dà il chiamante (ordine dei requisiti).
    /// </summary>
    /// <returns>La query SQL completa.</returns>
    public static string SelectTipologie() =>
        $" SELECT DISTINCT [tipologia_contratto] AS Codice, [tipologia_contratto_descrizione] AS Descrizione FROM {Vista}";
}
