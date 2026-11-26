using Microsoft.Data.SqlClient;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// PF-1003: dati di test per il campo <c>fattura.azione</c> di <c>POST api/fatture</c> (ramo EMESSE,
/// <c>FattureQueryRicercaBuilder._sqlView</c>). Condivisi dalla suite integration, dall'adversarial e
/// dalla HTTP.
///
/// <para><b>Le finestre dipendono dalle REL, non dalla data</b> (vista <c>be.vwGestioneFattureFormAnniMesi</c>
/// v1.3 di DATA, 25/11/2026). Ogni finestra parte dal mese dopo l'ultima REL della tipologia di riferimento
/// in <c>pfd.RelTestata</c>, presa sull'<b>intera</b> tabella (<c>MAX(year)</c>, poi <c>MAX(month)</c> di
/// quell'anno):</para>
/// <list type="bullet">
/// <item>ANTICIPO, ACCONTO, PRIMO SALDO: dall'ultima REL PRIMO SALDO + 1 a dicembre dell'anno prossimo;</item>
/// <item>SECONDO SALDO: dall'ultima REL SECONDO SALDO + 1 a dicembre dell'anno prossimo;</item>
/// <item>VAR. SEMESTRALE e SEM. SOSPESI: 12 mesi dall'ultima REL della propria tipologia + 1.</item>
/// </list>
///
/// <para>Per rendere i casi indipendenti dal seed, <see cref="Inserisci"/> mette una <b>REL àncora</b> per
/// ognuna delle quattro tipologie di riferimento, tutte nello stesso mese A = il più recente tra le REL già
/// presenti di quelle tipologie. Così le sei finestre partono tutte dallo stesso mese
/// <see cref="Finestre.Inizio"/> = A + 1, e ogni caso è un offset da lì (0 = primo mese della finestra,
/// −1 = il mese prima). Le àncore sono di un ente fittizio e si cancellano con le fatture.</para>
///
/// Regola attesa (query del 25/11/2026, commit "aggiunta eccezione inps"), nell'ordine del CASE:
/// <list type="number">
/// <item>posticipata o eliminata in <c>cfg.GestioneFatture</c> (Stato 0 o 3) → <c>NULL</c>;</item>
/// <item>ente INPS e tipologia PRIMO SALDO → <c>ELIMINA</c> sempre, anche fuori finestra e anche se inviata;</item>
/// <item>altrimenti l'azione della vista (ELIMINA per ANTICIPO/ACCONTO, POSTICIPA per le altre), <c>NULL</c> fuori
/// finestra. Lo stato di invio non conta: anche una fattura già inviata a SAP ha l'azione.</item>
/// </list>
/// Le posticipate (Stato 0) non compaiono proprio. Il campo <c>fattura.stato</c> riporta <c>gf.Stato</c>
/// così com'è (<c>NULL</c> se la fattura non è in Gestione Fatture).
///
/// Pulizia per marcatori, non per elenco di id: <c>IdentificativoFattura LIKE 'PF1003-%'</c>,
/// <c>IdUtenteInserimento = 'PF1003-TEST'</c>, <c>Causale = 'PF1003-TEST'</c>, REL con
/// <c>contract_id = 'PF1003-REL'</c>. Così anche un'esecuzione interrotta viene ripulita al giro dopo.
/// Id 7801-7899: liberi nel seed e sotto l'identity corrente, che quindi non viene spostata.
/// </summary>
public static class FattureAzioneTestData
{
    public const string Marcatore = "PF1003-TEST";

    // Ente 1: contratto TOKEN-E1, tipo contratto 2 (PAC). Ente 3: TOKEN-E3, tipo contratto 1 (PAL).
    public const string Ente1 = "11111111-1111-1111-1111-111111111111";
    public const string Ente3 = "33333333-3333-3333-3333-333333333333";
    // INPS: contratto TOKEN-INPS (dal seed gestione_fatture.sql), tipo contratto 2 (PAC). L'eccezione
    // PRIMO SALDO → ELIMINA è scritta con questo GUID nella query.
    public const string Inps = "53b40136-65f2-424b-acfb-7fae17e35c60";

    // REL àncora: ente e contratto fittizi, non hanno fatture.
    public const string EnteAncora = "PF1003-REL-ENTE";
    public const string ContrattoAncora = "PF1003-REL";

    /// <summary>Le tipologie di REL da cui la vista ricava le finestre.</summary>
    public static readonly string[] TipologieAncora = ["PRIMO SALDO", "SECONDO SALDO", "VAR. SEMESTRALE", "SEM. SOSPESI"];

    public const string Elimina = "ELIMINA";
    public const string Posticipa = "POSTICIPA";

    /// <summary>Offset del mese "dentro tutte le finestre" usato come riferimento dai test (era il mese corrente).</summary>
    public const int Riferimento = 2;

    /// <summary>
    /// Le finestre calcolate dopo l'inserimento delle àncore. <see cref="Inizio"/>: primo mese di tutte le
    /// finestre. <see cref="FineAnnoProssimo"/>: ultimo mese di ANTICIPO/ACCONTO/PRIMO e SECONDO SALDO
    /// (dicembre dell'anno prossimo, dall'orologio del DB). VAR. SEMESTRALE e SEM. SOSPESI finiscono a
    /// <see cref="FineDodiciMesi"/>.
    /// </summary>
    public sealed record Finestre(DateTime Inizio, DateTime FineAnnoProssimo)
    {
        public DateTime FineDodiciMesi => Inizio.AddMonths(11);

        public (int Anno, int Mese) Mese(int offset) { var d = Inizio.AddMonths(offset); return (d.Year, d.Month); }

        public (int Anno, int Mese) MeseRiferimento => Mese(Riferimento);
    }

    /// <summary>Da dove si conta l'offset di un caso.</summary>
    public enum Base { Inizio, FineAnnoProssimo, FineDodiciMesi }

    /// <summary>
    /// Un caso: la fattura, il periodo come offset da una base (<see cref="Base.Inizio"/> = primo mese delle
    /// finestre), lo stato di invio, l'eventuale stato in cfg.GestioneFatture e l'azione attesa.
    /// </summary>
    public sealed record Caso(long Id, string Ente, string Contratto, string Tipologia, Base Da, int OffsetMesi,
        bool? Inviata, int? StatoGestione, string? AzioneAttesa, string Descrizione)
    {
        public override string ToString() => $"{Id} {Tipologia} {Descrizione}";
    }

    private static Caso E1(long id, string tip, int off, string? atteso, string descr, bool? inviata = false, int? stato = null, Base da = Base.Inizio)
        => new(id, Ente1, "TOKEN-E1", tip, da, off, inviata, stato, atteso, descr);

    private static Caso E3(long id, string tip, int off, string? atteso, string descr, bool? inviata = false, int? stato = null, Base da = Base.Inizio)
        => new(id, Ente3, "TOKEN-E3", tip, da, off, inviata, stato, atteso, descr);

    private static Caso In(long id, string tip, int off, string? atteso, string descr, bool? inviata = false, int? stato = null)
        => new(id, Inps, "TOKEN-INPS", tip, Base.Inizio, off, inviata, stato, atteso, descr);

    /// <summary>
    /// I casi. Non dipendono dal DB: il periodo si calcola con <see cref="Periodo"/>. Ente, tipologia e
    /// periodo sono distinti per ogni caso (salvo 7804/7807, voluto): <c>cfg.GestioneFatture</c> si aggancia
    /// per ente+tipologia+anno+mese e due casi sullo stesso periodo si influenzerebbero.
    /// </summary>
    public static IReadOnlyList<Caso> Casi() =>
    [
        // --- La regola per tipologia, nel mese di riferimento (dentro tutte le finestre) ---
        E3(7801, "ANTICIPO", Riferimento, Elimina, "dentro la finestra"),
        E3(7802, "ACCONTO", Riferimento, Elimina, "dentro la finestra"),
        E1(7803, "PRIMO SALDO", Riferimento, Posticipa, "dentro la finestra"),
        E1(7804, "SECONDO SALDO", Riferimento, Posticipa, "dentro la finestra"),
        E1(7805, "VAR. SEMESTRALE", Riferimento, Posticipa, "dentro la finestra"),
        E1(7806, "SEM. SOSPESI", Riferimento, Posticipa, "dentro la finestra"),
        // Seconda fattura sullo stesso ente/tipologia/periodo di 7804: nessuna duplicazione dalla join.
        E1(7807, "SECONDO SALDO", Riferimento, Posticipa, "stesso periodo di 7804"),

        // --- Stato di invio: dal 25/11/2026 non toglie piu' l'azione ---
        E1(7811, "SECONDO SALDO", 3, Posticipa, "gia' inviata a SAP", inviata: true),
        E1(7812, "PRIMO SALDO", 3, Posticipa, "in elaborazione (FatturaInviata NULL)", inviata: null),
        E1(7813, "ANTICIPO", 3, Elimina, "gia' inviata a SAP (ente 1: su ente 3 c'e' la riga Stato 1 di 7821)", inviata: true),
        E1(7814, "SECONDO SALDO", -2, null, "gia' inviata e fuori finestra: decide la finestra", inviata: true),

        // --- Stato in cfg.GestioneFatture ---
        E3(7821, "ANTICIPO", 3, Elimina, "ripristinata (Stato 1): si puo' agire di nuovo", stato: 1),
        E3(7822, "ACCONTO", 3, Elimina, "cancellata (Stato 2): si puo' agire di nuovo", stato: 2),
        E1(7823, "SEM. SOSPESI", 3, null, "eliminata non ancora elaborata (Stato 3)", stato: 3),
        E1(7824, "VAR. SEMESTRALE", 3, null, "posticipata (Stato 0): fuori dalla griglia", stato: 0),

        // --- Inizio delle finestre: il primo mese e' il mese dopo l'ultima REL ---
        E3(7831, "ANTICIPO", 0, Elimina, "primo mese della finestra"),
        E3(7832, "ANTICIPO", -1, null, "mese dell'ultima REL PRIMO SALDO: prima della finestra"),
        E3(7833, "ACCONTO", -1, null, "mese dell'ultima REL PRIMO SALDO: prima della finestra"),
        E1(7834, "SECONDO SALDO", 0, Posticipa, "primo mese della finestra"),
        E1(7835, "SECONDO SALDO", -1, null, "mese dell'ultima REL: prima della finestra"),
        E1(7836, "PRIMO SALDO", 0, Posticipa, "primo mese della finestra"),
        E1(7837, "PRIMO SALDO", -1, null, "mese dell'ultima REL: prima della finestra"),
        E1(7838, "VAR. SEMESTRALE", -1, null, "mese dell'ultima REL: prima della finestra"),
        E1(7839, "SEM. SOSPESI", -1, null, "mese dell'ultima REL: prima della finestra"),

        // --- Fine delle finestre ---
        E1(7841, "SECONDO SALDO", 0, Posticipa, "dicembre dell'anno prossimo (ultimo mese)", da: Base.FineAnnoProssimo),
        E3(7842, "ANTICIPO", 0, Elimina, "dicembre dell'anno prossimo (ultimo mese)", da: Base.FineAnnoProssimo),
        E3(7843, "ANTICIPO", 1, null, "gennaio fra due anni (oltre la finestra)", da: Base.FineAnnoProssimo),
        E1(7844, "VAR. SEMESTRALE", 0, Posticipa, "dodicesimo mese (ultimo)", da: Base.FineDodiciMesi),
        E1(7845, "VAR. SEMESTRALE", 1, null, "tredicesimo mese (oltre la finestra)", da: Base.FineDodiciMesi),
        E1(7846, "SEM. SOSPESI", 0, Posticipa, "dodicesimo mese (ultimo)", da: Base.FineDodiciMesi),
        E1(7847, "SEM. SOSPESI", 1, null, "tredicesimo mese (oltre la finestra)", da: Base.FineDodiciMesi),

        // --- Eccezione INPS: PRIMO SALDO -> sempre ELIMINA. Un periodo per caso. ---
        In(7851, "PRIMO SALDO", Riferimento, Elimina, "INPS dentro la finestra: ELIMINA invece di POSTICIPA (cfr. 7803)"),
        In(7852, "PRIMO SALDO", -1, Elimina, "INPS fuori finestra: l'eccezione non guarda la vista (cfr. 7837)"),
        In(7853, "PRIMO SALDO", 3, Elimina, "INPS gia' inviata a SAP", inviata: true),
        In(7854, "PRIMO SALDO", 4, null, "INPS eliminata (Stato 3): lo stato vince sull'eccezione", stato: 3),
        In(7855, "PRIMO SALDO", 5, null, "INPS posticipata (Stato 0): fuori dalla griglia", stato: 0),
        In(7856, "PRIMO SALDO", 6, Elimina, "INPS ripristinata (Stato 1)", stato: 1),
        In(7857, "PRIMO SALDO", 7, Elimina, "INPS cancellata (Stato 2)", stato: 2),
        In(7858, "SECONDO SALDO", Riferimento, Posticipa, "INPS altra tipologia di saldo: niente eccezione"),
        In(7859, "ANTICIPO", Riferimento, Elimina, "INPS anticipo: ELIMINA dalla vista"),
        In(7860, "SECONDO SALDO", -2, null, "INPS altra tipologia fuori finestra: niente eccezione"),
    ];

    /// <summary>
    /// Margine minimo, in mesi, fra l'inizio delle finestre e dicembre dell'anno prossimo. I casi arrivano
    /// fino a <see cref="Base.Inizio"/> + 7 e quelli di fine devono restare distinti da quelli d'inizio.
    /// </summary>
    public const int MargineMinimo = 9;

    /// <summary>Periodo (anno, mese) di un caso.</summary>
    public static (int Anno, int Mese) Periodo(Finestre f, Caso c)
    {
        var baseData = c.Da switch
        {
            Base.FineAnnoProssimo => f.FineAnnoProssimo,
            Base.FineDodiciMesi => f.FineDodiciMesi,
            _ => f.Inizio
        };
        var d = baseData.AddMonths(c.OffsetMesi);
        return (d.Year, d.Month);
    }

    // Tipologie che nel seed non hanno configurazione per il tipo contratto 2: senza, l'INNER JOIN con
    // pfw.FatturaTestataConfig scarterebbe le fatture prima ancora di calcolare l'azione.
    // ANTICIPO serve per 7813 e 7859 (tipo contratto 2); l'IF NOT EXISTS lascia stare una config gia' presente.
    private static readonly string[] ConfigDaAggiungere = ["PRIMO SALDO", "VAR. SEMESTRALE", "SEM. SOSPESI", "ANTICIPO"];

    /// <summary>
    /// Inserisce àncore, configurazioni, fatture e righe di Gestione Fatture, e restituisce le finestre.
    /// Fallisce (non salta) se un'altra REL rimasta nel DB rende la finestra troppo corta per i casi.
    /// </summary>
    public static Finestre Inserisci(string connectionString)
    {
        Pulisci(connectionString);
        using var conn = new SqlConnection(connectionString);
        conn.Open();

        var f = InserisciAncore(conn);
        ControllaCasi(f);

        foreach (var tip in ConfigDaAggiungere)
            Esegui(conn, """
                IF NOT EXISTS (SELECT 1 FROM pfw.FatturaTestataConfig WHERE FKProdotto = 'prod-pn' AND FKIdTipoContratto = 2 AND FkTipologiaFattura = @tip)
                INSERT INTO pfw.FatturaTestataConfig
                 (FKProdotto, FKIdTipoContratto, FkTipologiaFattura, FKTipoDocumentoFattura, FKTipoDocumentoNotaCredito, FKIdMetodoPagamento, Divisa, Causale)
                VALUES ('prod-pn', 2, @tip, 'TD01', 'TD04', 5, 'EUR', @marcatore)
                """, ("@tip", tip), ("@marcatore", Marcatore));

        foreach (var c in Casi())
        {
            var (anno, mese) = Periodo(f, c);
            Esegui(conn, """
                SET IDENTITY_INSERT pfd.FattureTestata ON;
                INSERT INTO pfd.FattureTestata
                 (IdFattura, FkIdEnte, FkTipologiaFattura, AnnoRiferimento, MeseRiferimento, FatturaInviata,
                  FkProdotto, FkIdTipoDocumento, DataFattura, IdentificativoFattura, TotaleFattura, Divisa, MetodoPagamento, Progressivo, CodiceContratto)
                VALUES (@id, @ente, @tip, @anno, @mese, @inviata,
                  'prod-pn', 'TD01', DATEFROMPARTS(@anno, @mese, 1), CONCAT('PF1003-', @id), 100.00, 'EUR', 'MP5', @id, @contratto);
                SET IDENTITY_INSERT pfd.FattureTestata OFF;
                INSERT INTO pfd.FattureRighe (FkIdFattura, NumeroLinea, Testo, CodiceMateriale, Quantita, PrezzoUnitario, Imponibile, RigaBollo, PeriodoRiferimento)
                VALUES (@id, 1, 'riga PF-1003', 'MAT-A', 1, 100.00, 100.00, 0, CONCAT(FORMAT(@mese, '00'), '/', @anno));
                """,
                ("@id", c.Id), ("@ente", c.Ente), ("@tip", c.Tipologia), ("@anno", anno), ("@mese", mese),
                ("@inviata", (object?)c.Inviata ?? DBNull.Value), ("@contratto", c.Contratto));

            if (c.StatoGestione is int stato)
                Esegui(conn, """
                    INSERT INTO cfg.GestioneFatture (FkIdEnte, FkTipologiaFattura, Anno, Mese, FkIdFattura, IdUtenteInserimento, Stato, Azione)
                    VALUES (@ente, @tip, @anno, @mese, @id, @marcatore, @stato, @azione)
                    """,
                    ("@ente", c.Ente), ("@tip", c.Tipologia), ("@anno", anno), ("@mese", mese), ("@id", c.Id),
                    ("@marcatore", Marcatore), ("@stato", stato),
                    ("@azione", stato switch { 0 => "POSTICIPATA", 1 => "RIPRISTINATA", 2 => "CANCELLATA", _ => "ELIMINATA" }));
        }
        return f;
    }

    /// <summary>
    /// Una REL per tipologia di riferimento nel mese A, il più recente tra le REL già presenti di quelle
    /// tipologie: dopo l'inserimento l'ultima REL di ognuna è A, e tutte le finestre partono da A + 1.
    /// </summary>
    public static Finestre InserisciAncore(SqlConnection conn)
    {
        using var cmd = new SqlCommand("""
            SELECT MAX(DATEFROMPARTS([year], [month], 1)), DATEFROMPARTS(YEAR(GETDATE()) + 1, 12, 1)
              FROM pfd.RelTestata
             WHERE TipologiaFattura IN ('PRIMO SALDO', 'SECONDO SALDO', 'VAR. SEMESTRALE', 'SEM. SOSPESI')
            """, conn);
        DateTime ancora, fine;
        using (var r = cmd.ExecuteReader())
        {
            r.Read();
            fine = r.GetDateTime(1);
            // Senza REL nel DB l'àncora va comunque messa: un anno prima della fine lascia spazio a tutti i casi.
            ancora = r.IsDBNull(0) ? fine.AddMonths(-12) : r.GetDateTime(0);
        }

        foreach (var tip in TipologieAncora)
            Esegui(conn, """
                INSERT INTO pfd.RelTestata (internal_organization_id, contract_id, TipologiaFattura, [year], [month])
                VALUES (@ente, @contratto, @tip, @anno, @mese)
                """, ("@ente", EnteAncora), ("@contratto", ContrattoAncora), ("@tip", tip),
                ("@anno", ancora.Year), ("@mese", ancora.Month));

        return new Finestre(ancora.AddMonths(1), fine);
    }

    /// <summary>
    /// Solo le àncore, per le suite che verificano la vista senza le fatture del PF-1003 (form di Gestione
    /// Fatture). Da accoppiare con <see cref="PulisciAncore"/>.
    /// </summary>
    public static Finestre InserisciAncore(string connectionString)
    {
        PulisciAncore(connectionString);
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        return InserisciAncore(conn);
    }

    public static void PulisciAncore(string connectionString)
    {
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        Esegui(conn, "DELETE FROM pfd.RelTestata WHERE contract_id = @contratto", ("@contratto", ContrattoAncora));
    }

    private static void ControllaCasi(Finestre f)
    {
        var margine = (f.FineAnnoProssimo.Year - f.Inizio.Year) * 12 + f.FineAnnoProssimo.Month - f.Inizio.Month;
        if (margine < MargineMinimo)
            Assert.Fail($"Finestra troppo corta per i casi PF-1003: parte da {f.Inizio:MM/yyyy} e finisce a "
                + $"{f.FineAnnoProssimo:MM/yyyy} ({margine} mesi, ne servono {MargineMinimo}). C'e' quasi certamente una "
                + "REL rimasta da un'altra suite in un anno futuro: cercarla in pfd.RelTestata e cancellarla.");

        var doppi = Casi()
            .GroupBy(c => (c.Ente, c.Tipologia, Periodo(f, c)))
            .Where(g => g.Count() > 1 && !g.Select(c => c.Id).Order().SequenceEqual(new long[] { 7804, 7807 }))
            .Select(g => string.Join(", ", g.Select(c => c.Id)))
            .ToList();
        if (doppi.Count > 0)
            Assert.Fail($"Casi PF-1003 sullo stesso ente/tipologia/periodo: {string.Join("; ", doppi)}.");
    }

    public static void Pulisci(string connectionString)
    {
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        Esegui(conn, """
            DELETE FROM cfg.GestioneFatture WHERE IdUtenteInserimento = @marcatore;
            DELETE r FROM pfd.FattureRighe r JOIN pfd.FattureTestata t ON t.IdFattura = r.FkIdFattura WHERE t.IdentificativoFattura LIKE 'PF1003-%';
            DELETE FROM pfd.FattureTestata WHERE IdentificativoFattura LIKE 'PF1003-%';
            DELETE FROM pfw.FatturaTestataConfig WHERE Causale = @marcatore;
            DELETE FROM pfd.RelTestata WHERE contract_id = @contratto;
            """, ("@marcatore", Marcatore), ("@contratto", ContrattoAncora));
    }

    private static void Esegui(SqlConnection conn, string sql, params (string Nome, object? Valore)[] parametri)
    {
        using var cmd = new SqlCommand(sql, conn);
        foreach (var (nome, valore) in parametri)
            cmd.Parameters.AddWithValue(nome, valore ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
