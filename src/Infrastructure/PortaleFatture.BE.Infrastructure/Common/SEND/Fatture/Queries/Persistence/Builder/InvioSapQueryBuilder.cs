namespace PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence.Builder;

/// <summary>
/// SQL di lettura dell'Invio a SAP: solo SELECT sulle viste <c>be.vw*</c> di DATA (principio §2.1 di
/// be-invio-sap.md). Gli alias coincidono con le proprieta' dei DTO in <c>Dto/InvioSapDto.cs</c>.
/// </summary>
internal static class InvioSapQueryBuilder
{
    public const string OrdineTipologia = @"CASE TipologiaFattura
            WHEN 'ANTICIPO' THEN 1 WHEN 'ACCONTO' THEN 2 WHEN 'PRIMO SALDO' THEN 3 WHEN 'SECONDO SALDO' THEN 4
            WHEN 'VAR. SEMESTRALE' THEN 5 WHEN 'SEM. SOSPESI' THEN 6 WHEN 'VAR. ANNUALE' THEN 7 ELSE 8 END";

    public const string SelectGriglia = @"
        SELECT TipologiaFattura, StatoFattura, NumeroFatture, Anno, Mese, [Importo Totale] AS ImportoTotale
          FROM [be].[vwInvioSAPGriglia]";

    public static string OrderByGriglia => $" ORDER BY Anno, Mese, {OrdineTipologia}, TipologiaFattura, CASE WHEN StatoFattura IS NULL THEN 2 ELSE CAST(StatoFattura AS int) END";

    /// <summary>Anni presenti in griglia, dal piu' recente: popolano il filtro Anno della pagina.</summary>
    public const string SelectAnni = @"
        SELECT DISTINCT Anno
          FROM [be].[vwInvioSAPGriglia]
         ORDER BY Anno DESC";

    /// <summary>Mesi presenti in griglia per l'anno scelto: popolano il filtro Mese della pagina.</summary>
    public const string SelectMesi = @"
        SELECT DISTINCT Mese
          FROM [be].[vwInvioSAPGriglia]
         WHERE Anno = @Anno
         ORDER BY Mese";

    /// <summary>
    /// Tipologie presenti in griglia per l'anno scelto, ristrette ai mesi se il filtro Mese e' valorizzato: popolano
    /// il filtro Tipologia. Ordine del ciclo di fatturazione, come i righi della griglia. GROUP BY e non DISTINCT,
    /// perche' con DISTINCT l'ORDER BY puo' usare solo colonne della SELECT.
    /// </summary>
    public const string SelectTipologie = @"
        SELECT TipologiaFattura
          FROM [be].[vwInvioSAPGriglia]
         WHERE Anno = @Anno";

    public static string GroupOrderByTipologie => $" GROUP BY TipologiaFattura ORDER BY {OrdineTipologia}, TipologiaFattura";

    /// <summary>Il rigo <c>DA_INVIARE</c> della chiave Tipologia/Anno/Mese (D10): il suo <c>NumeroFatture</c>.</summary>
    public const string SelectNumeroFattureRigoDaInviare = @"
        SELECT NumeroFatture
          FROM [be].[vwInvioSAPGriglia]
         WHERE Anno = @Anno AND Mese = @Mese AND TipologiaFattura = @TipologiaFattura AND StatoFattura = 0";

    public const string SelectDettaglio = @"
        SELECT IdFattura, FkIdTipoDocumento, FkTipologiaFattura, FkIdEnte, RagioneSociale, DataFattura,
               IdentificativoFattura, TotaleFattura, AnnoRiferimento, MeseRiferimento, IdDocumento, Progressivo,
               FatturaInviata, Semestre, DataUltimaGenerazione, NomeFile, NoteInvio
          FROM [be].[vwInvioSAPDettaglio]";

    public const string CountDettaglio = @"
        SELECT COUNT(*)
          FROM [be].[vwInvioSAPDettaglio]";

    public const string OrderByDettaglio = " ORDER BY RagioneSociale, IdFattura";

    // bigint: con Page vicino a int.MaxValue il prodotto (Page - 1) * PageSize in int va in overflow (500).
    public const string OffSet = " OFFSET (CAST(@Page AS bigint) - 1) * @PageSize ROWS FETCH NEXT @PageSize ROWS ONLY";

    public const string SelectStatoFatture = @"
        SELECT IdFattura, AnnoRiferimento, MeseRiferimento, FkTipologiaFattura, FatturaInviata
          FROM [be].[vwInvioSAPDettaglio]
         WHERE IdFattura IN @IdFatture";

    /// <summary>
    /// "Seleziona tutto": le fatture del rigo nello stato richiesto (<c>@Inviata</c>: 1 inviate, 0 da inviare), senza
    /// le escluse. La stessa condizione e' usata per contarle (prima della transazione) e per inserirle nel dettaglio
    /// del batch: i due numeri devono coincidere.
    /// </summary>
    public const string CountSelezioneTotale = @"
        SELECT COUNT(*)
          FROM [be].[vwInvioSAPDettaglio] v";

    public static string WhereSelezioneTotale(bool conEscluse) => @"
         WHERE v.AnnoRiferimento = @Anno
           AND v.MeseRiferimento = @Mese
           AND v.FkTipologiaFattura = @TipologiaFattura
           AND v.FatturaInviata = @Inviata" + (conEscluse ? @"
           AND v.IdFattura NOT IN @IdFattureEscluse" : string.Empty);

    public const string SelectReinviate = @"
        SELECT IdFattura, TipoDocumento, TipologiaFattura, IdEnte, RagioneSociale, DataFattura, TotaleFattura,
               AnnoRiferimento, MeseRiferimento, Progressivo, NumeroDocStorno, Note
          FROM [be].[vwInvioSAPReportFattureReInviate]";

    // v1.2: una riga per invio. Gli invii della stessa fattura vanno in ordine di data della nota: le due forme della
    // data (C7, con spazio o ISO) iniziano entrambe con AAAA-MM-GG, quindi l'ordine testuale tiene.
    public const string OrderByReinviate = " ORDER BY AnnoRiferimento, MeseRiferimento, TipologiaFattura, RagioneSociale, IdFattura, JSON_VALUE(Note, '$.Data'), Progressivo";

    public const string SelectLock = @"
        SELECT IdAzione, Azione, LockStartUTC, LockTimeoutUTC, BatchId
          FROM [be].[vwLockAttiviAzioniPF]
         WHERE IdAzione = @IdAzione";

    /// <summary>Escape dei caratteri speciali del LIKE (<c>\ % _ [</c>) per la clausola <c>ESCAPE '\'</c>.</summary>
    public static string EscapeLike(string valore) =>
        valore.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_").Replace("[", @"\[");
}
