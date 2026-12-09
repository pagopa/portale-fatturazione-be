using Dapper;
using Microsoft.Data.SqlClient;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Dati di test per il Modulo Commessa previsionale lato aderente: le rotte
/// <c>api/v2/modulocommessa/obbligatori/verifica</c>, <c>…/obbligatori/lista</c>, <c>…/lista/{anno?}</c> e
/// <c>…/dettaglio/{anno}/{mese}</c>, che passano tutte da <c>DatiModuloCommessaPrevisionaleQueryByAnnoHandler</c>.
///
/// Perché i dati si creano qui e non nel seed: la query previsionale parte dalla configurazione del
/// <b>mese corrente</b> (<c>annoRiferimento</c>/<c>meseRiferimento</c> = oggi, orario italiano calcolato dal
/// DB). Una configurazione a periodo fisso nel seed vale per un solo mese dell'anno. Ogni periodo è quindi
/// un <b>offset in mesi</b> rispetto al mese corrente <b>del DB</b>: lo stesso orologio della query.
///
/// Scenario di base, per un ente dedicato (<see cref="Ente"/>, PAC, presente nell'export aderenti con
/// <b>una</b> riga, quindi una regione obbligatoria: il Lazio). Una sola riga non è una semplificazione:
/// <c>DatiModuloCommessaAderentiQueryGet</c> legge l'aderente con <c>SingleAsync</c>, e con due righe per
/// lo stesso ente <c>obbligatori/lista</c> risponde 500 (v. <see cref="AggiungiSecondaRigaExport"/>).
/// Periodi configurati:
/// <list type="bullet">
/// <item>obbligatorio: mese corrente + 4;</item>
/// <item>facoltativi: mese corrente + 5 e + 6;</item>
/// <item>archiviato: mese corrente - 1.</item>
/// </list>
/// Il frame del mese corrente è <c>1-31</c> (tecnico) e <c>1-15</c> (legale): con <c>1-31</c> la vista non
/// declassa mai l'obbligatorio ad "archiviato" in base al giorno in cui gira il test.
///
/// Pulizia per ente, non per elenco di righe: anche un'esecuzione interrotta viene ripulita al giro dopo.
/// Il frame del mese corrente viene tolto solo se non c'era prima.
/// </summary>
public static class ModuloCommessaPrevisionaleTestData
{
    /// <summary>Ente dedicato: non esiste nel seed, quindi non ha dati né configurazioni pregresse.</summary>
    public const string Ente = "eeee0001-0000-4000-8000-000000000001";

    /// <summary>Ente del seed senza configurazione per il mese corrente: per lui le rotte danno 404.</summary>
    public const string EnteSenzaConfigurazione = "22222222-2222-2222-2222-222222222222";

    public const string Prodotto = "prod-pn";
    public const string Stato = "Aperta/Caricato";
    public const int TipoContrattoPac = 2;

    public const string RegioneLazio = "12";
    public const string RegioneLombardia = "03";
    public const string RegionePiemonte = "01";

    public const int OffsetObbligatorio = 4;
    public const int OffsetFacoltativo1 = 5;
    public const int OffsetFacoltativo2 = 6;
    public const int OffsetArchiviato = -1;

    public const string FrameBase = "1-31";
    public const string FrameLegaleBase = "1-15";

    public readonly record struct Periodo(int Anno, int Mese)
    {
        public int AnnoMese => Anno * 100 + Mese;
        public Periodo Piu(int mesi)
        {
            var d = new DateTime(Anno, Mese, 1).AddMonths(mesi);
            return new Periodo(d.Year, d.Month);
        }
        /// <summary>Primo mese del trimestre che contiene il periodo.</summary>
        public Periodo InizioTrimestre => new(Anno, (Mese - 1) / 3 * 3 + 1);
        public override string ToString() => $"{Anno}/{Mese}";
    }

    private static SqlConnection Apri() => new(LocalTestDb.ConnectionString);

    /// <summary>Oggi secondo il DB, in orario italiano: la stessa espressione usata dalla query.</summary>
    public static async Task<DateTime> OggiDb()
    {
        await using var cn = Apri();
        return await cn.ExecuteScalarAsync<DateTime>(
            "SELECT CAST(GETDATE() AT TIME ZONE 'UTC' AT TIME ZONE 'Central European Standard Time' AS date)");
    }

    public static async Task<Periodo> MeseCorrente()
    {
        var oggi = await OggiDb();
        return new Periodo(oggi.Year, oggi.Month);
    }

    private static bool _frameInseritoDaNoi;

    /// <summary>Riporta l'ente allo scenario di base: configurazione sì, previsioni e regioni no.</summary>
    public static async Task Prepara()
    {
        await Pulisci();
        var m = await MeseCorrente();
        await using var cn = Apri();

        await cn.ExecuteAsync(@"
INSERT INTO pfd.Enti (InternalIstitutionId, description) VALUES (@Ente, N'Ente Modulo Commessa Previsionale');
INSERT INTO pfd.Contratti (internalistitutionid, FkIdTipoContratto, onboardingtokenid) VALUES (@Ente, @TipoContratto, 'TOKEN-MCP');

DECLARE @export datetime = ISNULL((SELECT MAX(DataExport) FROM pfw.DatiModuloCommessaAderenti), '2026-04-01');
INSERT INTO pfw.DatiModuloCommessaAderenti
 (DataExport, Internalistitutionid, Segmento, MacrocategoriaVendita, SottocategoriaVendita, Provincia, Regione) VALUES
 (@export, @Ente, N'PAL', N'Enti Locali', N'Comuni', '058', @Lazio);",
            new { Ente, TipoContratto = TipoContrattoPac, Lazio = RegioneLazio });

        var esisteFrame = await cn.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM cfg.FrameModuloCommessa WHERE anno = @Anno AND mese = @Mese", m);
        if (esisteFrame == 0)
        {
            await cn.ExecuteAsync(
                "INSERT INTO cfg.FrameModuloCommessa (anno, mese, frame, framelegale) VALUES (@Anno, @Mese, @Frame, @Legale)",
                new { m.Anno, m.Mese, Frame = FrameBase, Legale = FrameLegaleBase });
            _frameInseritoDaNoi = true;
        }

        await ImpostaConfigurazione(
            obbligatorio: Lista(m.Piu(OffsetObbligatorio)),
            facoltativo: Lista(m.Piu(OffsetFacoltativo1), m.Piu(OffsetFacoltativo2)),
            archiviato: Lista(m.Piu(OffsetArchiviato)));
    }

    /// <summary>
    /// Seconda riga dell'ente nell'ultimo export (Lombardia): l'ente ha così due regioni obbligatorie. Caso
    /// ostile: la lettura dell'aderente si aspetta una riga sola.
    /// </summary>
    public static async Task AggiungiSecondaRigaExport()
    {
        await using var cn = Apri();
        await cn.ExecuteAsync(@"
INSERT INTO pfw.DatiModuloCommessaAderenti
 (DataExport, Internalistitutionid, Segmento, MacrocategoriaVendita, SottocategoriaVendita, Provincia, Regione)
SELECT (SELECT MAX(DataExport) FROM pfw.DatiModuloCommessaAderenti), @Ente, N'PAL', N'Enti Locali', N'Comuni', '015', @Lombardia;",
            new { Ente, Lombardia = RegioneLombardia });
    }

    public static string Lista(params Periodo[] periodi) => string.Join(";", periodi.Select(p => p.ToString()));

    /// <summary>Sostituisce la configurazione del mese corrente dell'ente.</summary>
    public static async Task ImpostaConfigurazione(string obbligatorio, string facoltativo, string? archiviato)
    {
        var m = await MeseCorrente();
        await using var cn = Apri();
        await cn.ExecuteAsync(@"
DELETE FROM cfg.ConfigurazioneDatiModuloCommessa WHERE FkIdEnte = @Ente;
INSERT INTO cfg.ConfigurazioneDatiModuloCommessa (anno, mese, FkIdEnte, DataContratto, obbligatorio, DaInviare, facoltativo, archiviato)
VALUES (@Anno, @Mese, @Ente, '2025-01-01', @obbligatorio, @obbligatorio, @facoltativo, @archiviato);",
            new { Ente, m.Anno, m.Mese, obbligatorio, facoltativo, archiviato });
    }

    public static async Task TogliConfigurazione()
    {
        await using var cn = Apri();
        await cn.ExecuteAsync("DELETE FROM cfg.ConfigurazioneDatiModuloCommessa WHERE FkIdEnte = @Ente", new { Ente });
    }

    /// <summary>
    /// Sostituisce il frame del mese corrente con le righe indicate (più di una = caso "riga duplicata").
    /// Va sempre seguito da <see cref="RipristinaFrame"/>: la tabella è condivisa con le altre suite.
    /// </summary>
    public static async Task ImpostaFrame(params (string Frame, string Legale)[] righe)
    {
        var m = await MeseCorrente();
        await using var cn = Apri();
        await cn.ExecuteAsync("DELETE FROM cfg.FrameModuloCommessa WHERE anno = @Anno AND mese = @Mese", m);
        foreach (var (frame, legale) in righe)
            await cn.ExecuteAsync(
                "INSERT INTO cfg.FrameModuloCommessa (anno, mese, frame, framelegale) VALUES (@Anno, @Mese, @frame, @legale)",
                new { m.Anno, m.Mese, frame, legale });
    }

    public static Task RipristinaFrame() => ImpostaFrame((FrameBase, FrameLegaleBase));

    /// <summary>Previsione per un periodo: una riga per tipo spedizione (1 = A/R, 2 = 890, 3 = digitale).</summary>
    public static async Task InserisciPrevisione(Periodo p, params (int TipoSpedizione, int Nazionali, int Internazionali)[] righe)
    {
        await using var cn = Apri();
        foreach (var (tipo, naz, inter) in righe)
            await cn.ExecuteAsync(@"
INSERT INTO pfw.DatiModuloCommessa
 (FkIdEnte, FkProdotto, FkIdTipoSpedizione, NumeroNotificheNazionali, NumeroNotificheInternazionali,
  AnnoValidita, MeseValidita, FKIdTipoContratto, FkIdStato, DataCreazione)
VALUES (@Ente, @Prodotto, @tipo, @naz, @inter, @Anno, @Mese, @TipoContratto, @Stato, GETDATE());",
                new { Ente, Prodotto, tipo, naz, inter, p.Anno, p.Mese, TipoContratto = TipoContrattoPac, Stato });
    }

    public static Task InserisciPrevisioneCompleta(Periodo p)
        => InserisciPrevisione(p, (1, 600, 10), (2, 400, 0), (3, 300, 20));

    /// <summary>Distribuzione regionale di un periodo (Provincia sempre NULL, come nei dati reali).</summary>
    public static async Task InserisciRegioni(Periodo p, params (string Regione, int? Ar, int? A890)[] righe)
    {
        await using var cn = Apri();
        foreach (var (regione, ar, a890) in righe)
            await cn.ExecuteAsync(@"
INSERT INTO pfw.DatiModuloCommessaRegioni (Internalistitutionid, anno, mese, Regione, AR, [890], Calcolato)
VALUES (@Ente, @Anno, @Mese, @regione, @ar, @a890, 0);",
                new { Ente, p.Anno, p.Mese, regione, ar, a890 });
    }

    /// <summary>Toglie previsioni e regioni dell'ente, lasciando anagrafica e configurazione.</summary>
    public static async Task PulisciDati()
    {
        await using var cn = Apri();
        await cn.ExecuteAsync(@"
DELETE FROM pfw.DatiModuloCommessaRegioni WHERE Internalistitutionid = @Ente;
DELETE FROM pfw.DatiModuloCommessaTotali  WHERE FkIdEnte = @Ente;
DELETE FROM pfw.DatiModuloCommessa        WHERE FkIdEnte = @Ente;", new { Ente });
    }

    public static async Task Pulisci()
    {
        await PulisciDati();
        await using var cn = Apri();
        await cn.ExecuteAsync(@"
DELETE FROM cfg.ConfigurazioneDatiModuloCommessa WHERE FkIdEnte = @Ente;
DELETE FROM pfw.DatiModuloCommessaAderenti       WHERE Internalistitutionid = @Ente;
DELETE FROM pfd.Contratti                        WHERE internalistitutionid = @Ente;
DELETE FROM pfd.Enti                             WHERE InternalIstitutionId = @Ente;", new { Ente });

        if (_frameInseritoDaNoi)
        {
            var m = await MeseCorrente();
            await cn.ExecuteAsync("DELETE FROM cfg.FrameModuloCommessa WHERE anno = @Anno AND mese = @Mese", m);
            _frameInseritoDaNoi = false;
        }
    }

    /// <summary>
    /// I mesi che la query previsionale restituisce <b>senza filtro anno</b> nello scenario di base, con il
    /// loro <c>Source</c>. Regola (dalla query): si parte dal primo mese del trimestre del mese configurato
    /// più vecchio; ai mesi configurati si aggiungono, come "archiviato", i mesi dell'<b>anno corrente</b> da
    /// quel punto in poi che non hanno né dati né configurazione.
    /// </summary>
    public static Dictionary<Periodo, string> MesiAttesiSenzaFiltro(Periodo corrente)
    {
        var attesi = new Dictionary<Periodo, string>
        {
            [corrente.Piu(OffsetArchiviato)] = "archiviato",
            [corrente.Piu(OffsetObbligatorio)] = "obbligatorio",
            [corrente.Piu(OffsetFacoltativo1)] = "facoltativo",
            [corrente.Piu(OffsetFacoltativo2)] = "facoltativo",
        };
        var inizio = corrente.Piu(OffsetArchiviato).InizioTrimestre;
        for (var mese = 1; mese <= 12; mese++)
        {
            var p = new Periodo(corrente.Anno, mese);
            if (p.AnnoMese >= inizio.AnnoMese && !attesi.ContainsKey(p))
                attesi[p] = "archiviato";
        }
        return attesi;
    }
}
