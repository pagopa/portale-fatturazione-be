using Microsoft.Data.SqlClient;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Dati di test per le <c>posizioni</c> di <c>POST api/fatture</c> (ramo EMESSE). Servono a verificare che
/// le posizioni restino identiche, campo per campo e nell'ordine, quando passano dal JSON annidato
/// (<c>FOR JSON</c> per fattura) a un result set tabellare (26/11/2026).
///
/// Il seed ha solo 15 righe, quasi sempre una per fattura: non basta per provare ordine, arrotondamenti,
/// segno degli storni e casi nulli. Qui ogni fattura copre un rischio preciso:
/// <list type="bullet">
/// <item>7901: 4 righe inserite in ordine sparso, con <c>CodiciMateriali.Ordinamento</c> opposto a
/// <c>NumeroLinea</c>; importi float che arrotondano; <c>Testo</c> e periodi nulli;</item>
/// <item>7902: storni <c>STORNO-NA</c> e <c>STORNO-ND</c> (imponibile negativo), <c>STORNO-XX</c> (resta
/// positivo), codici senza riga in <c>CodiciMateriali</c>;</item>
/// <item>7903: nessuna riga, quindi <c>posizioni = null</c>;</item>
/// <item>7904: posticipata (<c>cfg.GestioneFatture.Stato = 0</c>) con righe: non deve comparire. È su un
/// ente e una tipologia (ente 3, ANTICIPO) che nessun'altra fattura usa, perché <c>cfg.GestioneFatture</c> si
/// aggancia per ente, tipologia e periodo, non per id fattura;</item>
/// <item>7905: tre righe con lo stesso <c>NumeroLinea</c>, ordinate oggi da <c>Ordinamento</c> (una senza
/// codice in anagrafica, quindi <c>NULL</c>, prima); è il caso reale della fattura 33348 di UAT;</item>
/// <item>7906: un altro ente e un'altra tipologia (ACCONTO), per il filtro tipologia;</item>
/// <item>7907: totale zero, esclusa dalla testata: le sue righe non devono finire altrove;</item>
/// <item>7908: stesso ente e tipologia ma 2023/10: le sue righe non devono comparire nel 2023/11;</item>
/// <item>7909: già inviata a SAP, per il filtro <c>inviata</c>;</item>
/// <item>7910: testi che la collation fonderebbe, per il dizionario dei testi.</item>
/// </list>
///
/// Periodo 2023/11 (7908 nel 2023/10), libero nel seed. Id 7901-7910 sotto l'identity corrente. Pulizia per marcatori:
/// <c>IdentificativoFattura LIKE 'PFPOS-%'</c>, <c>CodiceMateriale LIKE 'PF-POS-%'</c>,
/// <c>IdUtenteInserimento = 'PF-POS-TEST'</c>.
/// </summary>
public static class FatturePosizioniTestData
{
    public const int Anno = 2023;
    public const int Mese = 11;
    public const string Marcatore = "PF-POS-TEST";

    public const long Ordine = 7901, Storni = 7902, SenzaRighe = 7903, Posticipata = 7904, PariMerito = 7905, Acconto = 7906;

    /// <summary>Casi adversarial: totale zero (esclusa), periodo precedente, già inviata a SAP.</summary>
    public const long TotaleZero = 7907, AltroPeriodo = 7908, Inviata = 7909;

    /// <summary>
    /// Testi che la collation del DB considera uguali pur essendo diversi (maiuscole, spazio finale), più
    /// NULL, stringa vuota, un testo oltre i 4.000 caratteri e un testo già usato da un'altra fattura. Con il
    /// dizionario dei testi ognuno deve tornare identico sulla propria riga.
    /// </summary>
    public const long Dizionario = 7910;

    public static readonly string TestoLungo = new string('L', 5000) + " fine";

    /// <summary>I testi attesi su <see cref="Dizionario"/>, nell'ordine di NumeroLinea.</summary>
    public static readonly string[] TestiDizionario = ["Abc", "abc", "x", "x ", "è", "e", "", "", TestoLungo, "terza"];

    /// <summary>Le fatture del periodo che api/fatture deve restituire senza filtri.</summary>
    public static readonly long[] AtteseSenzaFiltri = [Ordine, Storni, SenzaRighe, PariMerito, Acconto, Inviata, Dizionario];

    public static readonly long[] Tutte = [Ordine, Storni, SenzaRighe, Posticipata, PariMerito, Acconto, TotaleZero, AltroPeriodo, Inviata, Dizionario];

    public const string Ente1 = "11111111-1111-1111-1111-111111111111";
    public const string Ente3 = "33333333-3333-3333-3333-333333333333";

    // Ordinamento opposto al NumeroLinea delle righe di 7901: l'ordine per anagrafica e quello per linea
    // danno risultati diversi, così il test vede quale dei due vince.
    private static readonly (string Codice, int Ordinamento)[] Codici =
        [("PF-POS-0", 1), ("PF-POS-1", 2), ("PF-POS-2", 3), ("PF-POS-3", 4)];

    private record Riga(long IdFattura, int NumeroLinea, string? Testo, string Codice, int Quantita,
        double Prezzo, double Imponibile, string? PeriodoRiferimento, string? PeriodoFatturazione);

    private static readonly Riga[] Righe =
    [
        new(Ordine, 3, "terza",   "PF-POS-1", 1, 0.125,       2.675,  "11/2023", "11/2023"),
        new(Ordine, 1, null,      "PF-POS-3", 2, 1234567.891, -3.333, null,      "11/2023"),
        new(Ordine, 4, "quarta",  "PF-POS-0", 1, 10,          10,     "11/2023", null),
        new(Ordine, 2, "seconda", "PF-POS-2", 3, 0.005,       0.015,  "10/2023", "11/2023"),

        new(Storni, 1, "storno na", "STORNO-NA", 1, 10.5, 10.5, "11/2023", "11/2023"),
        new(Storni, 2, "storno nd", "STORNO-ND", 1, 7.25, 7.25, "11/2023", "11/2023"),
        new(Storni, 3, "storno xx", "STORNO-XX", 1, 3,    3,    "11/2023", "11/2023"),
        new(Storni, 4, "normale",   "PF-POS-1",  5, 1.1,  5.5,  "11/2023", "11/2023"),

        new(Posticipata, 1, "non deve uscire", "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),

        new(PariMerito, 1, "pari B",            "PF-POS-2",    1, 1, 1, "11/2023", "11/2023"),
        new(PariMerito, 1, "pari A",            "PF-POS-1",    1, 2, 2, "11/2023", "11/2023"),
        new(PariMerito, 1, "pari senza codice", "PF-POS-NOCM", 1, 3, 3, "11/2023", "11/2023"),
        new(PariMerito, 2, "dopo",              "PF-POS-0",    1, 4, 4, "11/2023", "11/2023"),

        new(Acconto, 2, "acconto due", "PF-POS-0", 1, 20, 20, "11/2023", "11/2023"),
        new(Acconto, 1, "acconto uno", "PF-POS-1", 1, 30, 30, "11/2023", "11/2023"),

        new(TotaleZero,   1, "totale zero",   "PF-POS-0", 1, 0, 0, "11/2023", "11/2023"),
        new(AltroPeriodo, 1, "altro periodo", "PF-POS-0", 1, 9, 9, "10/2023", "10/2023"),
        new(Inviata,      1, "inviata",       "PF-POS-0", 1, 8, 8, "11/2023", "11/2023"),

        new(Dizionario,  1, "Abc",      "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  2, "abc",      "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  3, "x",        "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  4, "x ",       "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  5, "è",        "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  6, "e",        "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  7, null,       "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  8, "",         "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario,  9, TestoLungo, "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
        new(Dizionario, 10, "terza",    "PF-POS-0", 1, 1, 1, "11/2023", "11/2023"),
    ];

    public static void Inserisci(string connectionString)
    {
        Pulisci(connectionString);
        using var conn = new SqlConnection(connectionString);
        conn.Open();

        foreach (var (codice, ordinamento) in Codici)
            Esegui(conn, "INSERT INTO pfw.CodiciMateriali (CodiceMateriale, Descrizione, Ordinamento) VALUES (@c, @m, @o)",
                ("@c", codice), ("@m", Marcatore), ("@o", ordinamento));

        Testata(conn, Ordine, Ente1, "TOKEN-E1", "SECONDO SALDO");
        Testata(conn, Storni, Ente1, "TOKEN-E1", "SECONDO SALDO");
        Testata(conn, SenzaRighe, Ente1, "TOKEN-E1", "SECONDO SALDO");
        Testata(conn, Posticipata, Ente3, "TOKEN-E3", "ANTICIPO");
        Testata(conn, PariMerito, Ente1, "TOKEN-E1", "SECONDO SALDO");
        Testata(conn, Acconto, Ente3, "TOKEN-E3", "ACCONTO");
        Testata(conn, TotaleZero, Ente1, "TOKEN-E1", "SECONDO SALDO", totale: 0m);
        Testata(conn, AltroPeriodo, Ente1, "TOKEN-E1", "SECONDO SALDO", mese: Mese - 1);
        Testata(conn, Inviata, Ente1, "TOKEN-E1", "SECONDO SALDO", inviata: true);
        Testata(conn, Dizionario, Ente1, "TOKEN-E1", "SECONDO SALDO");

        foreach (var r in Righe)
            Esegui(conn, """
                INSERT INTO pfd.FattureRighe (FkIdFattura, NumeroLinea, Testo, CodiceMateriale, Quantita, PrezzoUnitario, Imponibile, RigaBollo, PeriodoRiferimento, PeriodoFatturazione)
                VALUES (@id, @linea, @testo, @codice, @qta, @prezzo, @imponibile, 0, @rif, @fatt)
                """,
                ("@id", r.IdFattura), ("@linea", r.NumeroLinea), ("@testo", r.Testo), ("@codice", r.Codice),
                ("@qta", r.Quantita), ("@prezzo", r.Prezzo), ("@imponibile", r.Imponibile),
                ("@rif", r.PeriodoRiferimento), ("@fatt", r.PeriodoFatturazione));

        Esegui(conn, """
            INSERT INTO cfg.GestioneFatture (FkIdEnte, FkTipologiaFattura, Anno, Mese, FkIdFattura, IdUtenteInserimento, Stato, Azione)
            VALUES (@ente, 'ANTICIPO', @anno, @mese, @id, @marcatore, 0, 'POSTICIPATA')
            """, ("@ente", Ente3), ("@anno", Anno), ("@mese", Mese), ("@id", Posticipata), ("@marcatore", Marcatore));
    }

    private static void Testata(SqlConnection conn, long id, string ente, string contratto, string tipologia,
        decimal totale = 100m, int mese = Mese, bool inviata = false)
        => Esegui(conn, """
            SET IDENTITY_INSERT pfd.FattureTestata ON;
            INSERT INTO pfd.FattureTestata
             (IdFattura, FkIdEnte, FkTipologiaFattura, AnnoRiferimento, MeseRiferimento, FatturaInviata,
              FkProdotto, FkIdTipoDocumento, DataFattura, IdentificativoFattura, TotaleFattura, Divisa, MetodoPagamento, Progressivo, CodiceContratto)
            VALUES (@id, @ente, @tip, @anno, @mese, @inviata,
              'prod-pn', 'TD01', DATEFROMPARTS(@anno, @mese, 1), CONCAT('PFPOS-', @id), @totale, 'EUR', 'MP5', @id, @contratto);
            SET IDENTITY_INSERT pfd.FattureTestata OFF;
            """, ("@id", id), ("@ente", ente), ("@tip", tipologia), ("@anno", Anno), ("@mese", mese), ("@contratto", contratto),
               ("@totale", totale), ("@inviata", inviata));

    public static void Pulisci(string connectionString)
    {
        using var conn = new SqlConnection(connectionString);
        conn.Open();
        Esegui(conn, """
            DELETE FROM cfg.GestioneFatture WHERE IdUtenteInserimento = @marcatore;
            DELETE r FROM pfd.FattureRighe r JOIN pfd.FattureTestata t ON t.IdFattura = r.FkIdFattura WHERE t.IdentificativoFattura LIKE 'PFPOS-%';
            DELETE FROM pfd.FattureTestata WHERE IdentificativoFattura LIKE 'PFPOS-%';
            DELETE FROM pfw.CodiciMateriali WHERE Descrizione = @marcatore;
            """, ("@marcatore", Marcatore));
    }

    private static void Esegui(SqlConnection conn, string sql, params (string Nome, object? Valore)[] parametri)
    {
        using var cmd = new SqlCommand(sql, conn);
        foreach (var (nome, valore) in parametri)
            cmd.Parameters.AddWithValue(nome, valore ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }
}
