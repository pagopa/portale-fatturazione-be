using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries;
using static PortaleFatture.BE.IntegrationTest.FattureAzioneTestData;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// PF-1003: integration test (DB seedato) sul campo <c>fattura.azione</c> di <c>POST api/fatture</c>, cioè
/// l'azione che il frontend mostra su ogni fattura della pagina Documenti Emessi. Catena reale:
/// FattureQueryRicerca → handler → FattureQueryRicercaPersistence → <c>FattureQueryRicercaBuilder._sqlView</c>.
///
/// Regola (dal 25/11/2026): <c>NULL</c> se posticipata/eliminata (Stato 0 o 3) in <c>cfg.GestioneFatture</c>;
/// <c>ELIMINA</c> per il PRIMO SALDO dell'ente INPS; altrimenti l'azione di <c>be.vwGestioneFattureFormAnniMesi</c>
/// per tipologia/anno/mese (ELIMINA su ANTICIPO/ACCONTO, POSTICIPA sulle altre), <c>NULL</c> fuori finestra.
/// Lo stato di invio a SAP non conta. Il campo <c>fattura.stato</c> riporta <c>gf.Stato</c>. Dati e motivazione
/// delle finestre (ancorate alle REL) in <see cref="FattureAzioneTestData"/>.
/// </summary>
[Category("Fatture")]
[NonParallelizable] // scrive (e poi cancella) righe di configurazione condivise con le altre suite
public class FattureRicercaAzioneIntegrationTests
{
    private IMediator _handler = null!;
    private Finestre _f = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        SqlMapper.AddTypeHandler(typeof(FattureListaDto), new JsonTypeHandler());
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        _f = Inserisci(LocalTestDb.ConnectionString);
        _handler = ServiceProvider.GetRequiredService<IMediator>(LocalTestDb.ConnectionString);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        try { Pulisci(LocalTestDb.ConnectionString); } catch (SqlException) { /* container spento: niente da pulire */ }
    }

    private static AuthenticationInfo AdminAuth() => new()
    { IdEnte = Guid.NewGuid().ToString(), Prodotto = "prod-pn", Ruolo = Ruolo.ADMIN, IdTipoContratto = 1 };

    private async Task<List<TitoloFatturaDto>> Query((int Anno, int Mese) periodo, bool cancellata = false,
        string[]? tipologia = null, int? fatturaInviata = null)
    {
        var res = await _handler.Send(new FattureQueryRicerca(AdminAuth())
        {
            Cancellata = cancellata,
            Anno = periodo.Anno,
            Mese = periodo.Mese,
            TipologiaFattura = tipologia,
            FatturaInviata = fatturaInviata
        });
        return (res ?? new FattureListaDto()).Select(x => x.fattura!).ToList();
    }

    private static IEnumerable<TestCaseData> CasiNellaGriglia() =>
        Casi().Where(c => c.StatoGestione != 0)
            .Select(c => new TestCaseData(c.Id).SetName($"Azione_{c.Id}_{c.Tipologia}_{c.Descrizione}"));

    private Caso CasoDi(long id) => Casi().Single(c => c.Id == id);

    // ============================== La matrice ==============================

    [TestCaseSource(nameof(CasiNellaGriglia))]
    public async Task Azione_PerOgniCaso_ShouldEssereQuellaAttesa(long id)
    {
        var caso = CasoDi(id);
        var periodo = Periodo(_f, caso);
        var fattura = (await Query(periodo)).SingleOrDefault(x => x.IdFattura == id);

        Assert.That(fattura, Is.Not.Null, $"{caso}: la fattura deve comparire tra le emesse di {periodo.Mese}/{periodo.Anno}.");
        Assert.Multiple(() =>
        {
            Assert.That(fattura!.Azione, Is.EqualTo(caso.AzioneAttesa),
                $"{caso} ({periodo.Mese}/{periodo.Anno}, finestre da {_f.Inizio:MM/yyyy}): azione sbagliata.");
            Assert.That(fattura.Stato, Is.EqualTo(caso.StatoGestione),
                $"{caso}: fattura.stato deve essere lo Stato di cfg.GestioneFatture, NULL se la fattura non c'e'.");
        });
    }

    [TestCase(7824)]
    [TestCase(7855)] // INPS PRIMO SALDO: l'eccezione non riporta in griglia una posticipata
    public async Task Posticipata_ShouldNonComparireNellaGriglia_NeConNeSenzaAzione(long id)
    {
        var caso = CasoDi(id);
        var righe = await Query(Periodo(_f, caso));
        Assert.That(righe.Select(x => x.IdFattura), Does.Not.Contain(id),
            "Le posticipate (Stato 0) restano escluse dalla griglia emesse, come prima della modifica.");
    }

    // ============================== Regola per tipologia ==============================

    [TestCase("ANTICIPO", Elimina)]
    [TestCase("ACCONTO", Elimina)]
    [TestCase("PRIMO SALDO", Posticipa)]
    [TestCase("SECONDO SALDO", Posticipa)]
    [TestCase("VAR. SEMESTRALE", Posticipa)]
    [TestCase("SEM. SOSPESI", Posticipa)]
    public async Task Azione_MeseDiRiferimento_ShouldDipendereSoloDallaTipologia(string tipologia, string attesa)
    {
        // L'ente INPS e' escluso: il suo PRIMO SALDO ha l'eccezione, coperta piu' sotto.
        var inps = Casi().Where(c => c.Ente == Inps).Select(c => c.Id).ToHashSet();
        var righe = (await Query(_f.MeseRiferimento, tipologia: [tipologia]))
            .Where(x => x.IdFattura is >= 7801 and <= 7899 && !inps.Contains(x.IdFattura)).ToList();

        Assert.That(righe, Is.Not.Empty, $"Nessuna fattura di test {tipologia} nel mese di riferimento.");
        Assert.That(righe.Select(x => x.Azione), Is.All.EqualTo(attesa),
            "ELIMINA solo su ANTICIPO e ACCONTO, POSTICIPA su tutte le altre tipologie.");
    }

    // ============================== Eccezione INPS ==============================

    [Test]
    public async Task PrimoSaldo_StessoMese_ShouldEssereEliminaPerInps_EPosticipaPerGliAltri()
    {
        // Il contrasto rende il test significativo: stessa tipologia, stesso periodo, enti diversi.
        var righe = await Query(_f.MeseRiferimento, tipologia: ["PRIMO SALDO"]);

        Assert.Multiple(() =>
        {
            Assert.That(righe.Single(x => x.IdFattura == 7851).Azione, Is.EqualTo(Elimina), "INPS: eccezione.");
            Assert.That(righe.Single(x => x.IdFattura == 7803).Azione, Is.EqualTo(Posticipa), "Altro ente: la vista.");
        });
    }

    [Test]
    public async Task EccezioneInps_ShouldValereSoloPerIlPrimoSaldo()
    {
        var righe = (await Query(_f.MeseRiferimento)).ToDictionary(x => x.IdFattura, x => x.Azione);

        Assert.Multiple(() =>
        {
            Assert.That(righe[7858], Is.EqualTo(Posticipa), "SECONDO SALDO INPS: niente eccezione.");
            Assert.That(righe[7859], Is.EqualTo(Elimina), "ANTICIPO INPS: ELIMINA dalla vista, come per tutti.");
        });
    }

    [Test]
    public async Task EccezioneInps_FuoriFinestra_ShouldDareComunqueElimina()
    {
        // Comportamento del codice al 25/11/2026: la condizione INPS viene prima di vam.Azione e non guarda la
        // finestra. Il commento nella query parla di "ELIMINA se non esiste la REL", ma la REL non e' verificata:
        // se la regola va ristretta, questo test va aggiornato insieme alla query.
        var periodo = Periodo(_f, CasoDi(7852));
        var f = (await Query(periodo)).Single(x => x.IdFattura == 7852);
        Assert.That(f.Azione, Is.EqualTo(Elimina));
    }

    // ============================== Stato di invio ==============================

    [TestCase(7811, Posticipa)]
    [TestCase(7813, Elimina)]
    [TestCase(7853, Elimina)] // INPS PRIMO SALDO
    public async Task FiltroInviate_ShouldRestituireLaFatturaInviataConLAzione(long id, string attesa)
    {
        // Fino al 25/11/2026 una fattura gia' inviata a SAP non aveva azione; la regola e' stata tolta.
        var periodo = Periodo(_f, CasoDi(id));
        var f = (await Query(periodo, fatturaInviata: 1)).SingleOrDefault(x => x.IdFattura == id);

        Assert.That(f, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(f!.Inviata, Is.EqualTo(1));
            Assert.That(f.Azione, Is.EqualTo(attesa), "Lo stato di invio non toglie piu' l'azione.");
        });
    }

    [Test]
    public async Task Inviata_FuoriFinestra_ShouldRestareSenzaAzione()
    {
        var f = (await Query(Periodo(_f, CasoDi(7814)), fatturaInviata: 1)).Single(x => x.IdFattura == 7814);
        Assert.That(f.Azione, Is.Null, "Togliere il controllo sull'invio non apre la finestra: decide ancora la vista.");
    }

    [Test]
    public async Task FiltroInElaborazione_ShouldRestituireLaFatturaConAzione()
    {
        var periodo = Periodo(_f, CasoDi(7812));
        var f = (await Query(periodo, fatturaInviata: 2)).SingleOrDefault(x => x.IdFattura == 7812);

        Assert.That(f, Is.Not.Null, "FatturaInviata NULL = in elaborazione (filtro 2).");
        Assert.Multiple(() =>
        {
            Assert.That(f!.Inviata, Is.EqualTo(2));
            Assert.That(f.Azione, Is.EqualTo(Posticipa), "In elaborazione l'azione resta disponibile (scelta del 24/11/2026).");
        });
    }

    // ============================== Ramo Non Fatturate ==============================

    [Test]
    public async Task NonFatturate_ShouldNonValorizzareMaiAzione()
    {
        // Il ramo Cancellata=true legge be.vwDocumentiEmessiNonFatturati, che non ha la colonna: la posticipata
        // di test 7824 compare li', ma senza azione (Ripristina/Cancella si fanno dalla pagina Gestione Fatture).
        var righe = await Query(Periodo(_f, CasoDi(7824)), cancellata: true);

        Assert.That(righe.Select(x => x.IdFattura), Does.Contain(7824L));
        Assert.That(righe.Select(x => x.Azione), Is.All.Null);
    }

    // ============================== Fatture fisse del seed ==============================

    [Test]
    public async Task FatturaDelSeed2024_ShouldNonAvereAzione_PercheFuoriFinestra()
    {
        // 6001 (SECONDO SALDO 2024/3, gia' inviata): dal 25/11/2026 l'invio non conta, resta NULL perche' fuori
        // finestra. Controllo di regressione sul seed storico, che non deve "acquistare" un'azione.
        var f = (await Query((2024, 3))).Single(x => x.IdFattura == 6001);
        Assert.That(f.Azione, Is.Null);
    }

    [Test]
    public async Task Ripristinata2024_FuoriFinestra_ShouldNonAvereAzione()
    {
        // 6002: seed storico RIPRISTINATA (Stato 1), periodo 2024/5. Una ripristinata ha l'azione della vista, ma
        // questo periodo e' fuori finestra: NULL. Il caso dentro finestra e' 7821 nella matrice.
        var f = (await Query((2024, 5))).Single(x => x.IdFattura == 6002);
        Assert.That(f.Azione, Is.Null);
    }

    // ============================== La vista del seed: logica v1.3 di DATA ==============================
    //
    // La vista del seed e' la DDL reale (v1.3, estratta da UAT il 26/11/2026): questi test fissano il suo
    // comportamento, cosi' se DATA la cambia e il seed viene aggiornato, qui si vede subito cosa e' cambiato.

    private static List<(int Anno, int Mese)> Mesi(DateTime primo, DateTime ultimo) =>
        Enumerable.Range(0, (ultimo.Year - primo.Year) * 12 + ultimo.Month - primo.Month + 1)
            .Select(i => primo.AddMonths(i)).Select(d => (d.Year, d.Month)).ToList();

    private static async Task<List<(int Anno, int Mese, string Azione)>> Vista(SqlConnection conn, string tipologia,
        SqlTransaction? tx = null) =>
        (await conn.QueryAsync<(int Anno, int Mese, string Azione)>(
            "SELECT anno, mese, Azione FROM be.vwGestioneFattureFormAnniMesi WHERE tipologia_fattura = @tipologia",
            new { tipologia }, tx)).ToList();

    /// <summary>
    /// Con le àncore di <see cref="FattureAzioneTestData"/> l'ultima REL di ogni tipologia di riferimento è lo
    /// stesso mese: tutte le finestre partono dal mese dopo. Le quattro legate a PRIMO e SECONDO SALDO arrivano
    /// a dicembre dell'anno prossimo, VAR. SEMESTRALE e SEM. SOSPESI durano 12 mesi.
    /// </summary>
    [TestCase("Anticipo", Elimina, false)]
    [TestCase("Acconto", Elimina, false)]
    [TestCase("Primo Saldo", Posticipa, false)]
    [TestCase("Secondo Saldo", Posticipa, false)]
    [TestCase("Var. Semestrale", Posticipa, true)]
    [TestCase("Sem. Sospesi", Posticipa, true)]
    public async Task Vista_ShouldAprireLaFinestraDalMeseDopoLUltimaRel(string tipologia, string azione, bool dodiciMesi)
    {
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        var righe = await Vista(conn, tipologia);
        var attesi = Mesi(_f.Inizio, dodiciMesi ? _f.FineDodiciMesi : _f.FineAnnoProssimo);

        Assert.Multiple(() =>
        {
            Assert.That(righe.Select(r => (r.Anno, r.Mese)), Is.EqualTo(attesi),
                $"{tipologia}: da {_f.Inizio:MM/yyyy} (ultima REL + 1) "
                + (dodiciMesi ? "per 12 mesi" : "a dicembre dell'anno prossimo") + ", un mese per riga, in ordine.");
            Assert.That(righe.Select(r => r.Azione), Is.All.EqualTo(azione));
        });
    }

    [Test]
    public async Task Vista_RelPrimoSaldoPiuRecente_ShouldSpostareAnticipoAccontoEPrimoSaldo_MaNonGliAltri()
    {
        // Anticipo e Acconto non hanno REL proprie: seguono il PRIMO SALDO. Il SECONDO SALDO ha la sua.
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync("""
            INSERT INTO pfd.RelTestata (internal_organization_id, contract_id, TipologiaFattura, [year], [month])
            VALUES (@ente, @contratto, 'PRIMO SALDO', @anno, @mese)
            """, new { ente = EnteAncora, contratto = ContrattoAncora, anno = _f.Inizio.Year, mese = _f.Inizio.Month }, tx);

        var nuovoInizio = _f.Inizio.AddMonths(1);
        var primi = new Dictionary<string, (int, int)>();
        foreach (var t in new[] { "Anticipo", "Acconto", "Primo Saldo", "Secondo Saldo", "Var. Semestrale", "Sem. Sospesi" })
        {
            var righe = await Vista(conn, t, tx);
            primi[t] = (righe[0].Anno, righe[0].Mese);
        }
        tx.Rollback();

        Assert.Multiple(() =>
        {
            foreach (var t in new[] { "Anticipo", "Acconto", "Primo Saldo" })
                Assert.That(primi[t], Is.EqualTo((nuovoInizio.Year, nuovoInizio.Month)), $"{t}: segue la REL PRIMO SALDO.");
            foreach (var t in new[] { "Secondo Saldo", "Var. Semestrale", "Sem. Sospesi" })
                Assert.That(primi[t], Is.EqualTo((_f.Inizio.Year, _f.Inizio.Month)), $"{t}: la REL PRIMO SALDO non la sposta.");
        });
    }

    [Test]
    public async Task Vista_RelSecondoSaldoPiuRecente_ShouldSpostareSoloIlSecondoSaldo()
    {
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync("""
            INSERT INTO pfd.RelTestata (internal_organization_id, contract_id, TipologiaFattura, [year], [month])
            VALUES (@ente, @contratto, 'SECONDO SALDO', @anno, @mese)
            """, new { ente = EnteAncora, contratto = ContrattoAncora, anno = _f.Inizio.Year, mese = _f.Inizio.Month }, tx);

        var secondo = (await Vista(conn, "Secondo Saldo", tx))[0];
        var anticipo = (await Vista(conn, "Anticipo", tx))[0];
        tx.Rollback();

        var nuovoInizio = _f.Inizio.AddMonths(1);
        Assert.Multiple(() =>
        {
            Assert.That((secondo.Anno, secondo.Mese), Is.EqualTo((nuovoInizio.Year, nuovoInizio.Month)));
            Assert.That((anticipo.Anno, anticipo.Mese), Is.EqualTo((_f.Inizio.Year, _f.Inizio.Month)),
                "L'Anticipo segue il PRIMO SALDO, non il SECONDO.");
        });
    }

    [Test]
    public async Task Vista_RelDiUnAltroEnte_ShouldSpostareLaFinestraDiTutti()
    {
        // Il MAX e' sull'intera tabella, non per ente: la finestra e' unica per tipologia. Lo si verifica con
        // una REL di un ente qualunque, diverso dall'ente delle àncore.
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync("""
            INSERT INTO pfd.RelTestata (internal_organization_id, contract_id, TipologiaFattura, [year], [month])
            VALUES (@ente, @contratto, 'SEM. SOSPESI', @anno, @mese)
            """, new { ente = Ente3, contratto = ContrattoAncora, anno = _f.Inizio.Year, mese = _f.Inizio.Month }, tx);

        var righe = await Vista(conn, "Sem. Sospesi", tx);
        tx.Rollback();

        var nuovoInizio = _f.Inizio.AddMonths(1);
        Assert.That(righe.Select(r => (r.Anno, r.Mese)), Is.EqualTo(Mesi(nuovoInizio, nuovoInizio.AddMonths(11))),
            "Dodici mesi dalla nuova ultima REL, qualunque sia l'ente.");
    }

    [Test]
    public async Task Vista_TipologiaSenzaRel_ShouldNonAvereFinestra()
    {
        // Senza nessuna REL SEM. SOSPESI la CTE di partenza e' vuota: nessun mese, quindi nessuna azione.
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync("DELETE FROM pfd.RelTestata WHERE TipologiaFattura = 'SEM. SOSPESI'", transaction: tx);

        var semSospesi = await Vista(conn, "Sem. Sospesi", tx);
        var varSemestrale = await Vista(conn, "Var. Semestrale", tx);
        tx.Rollback();

        Assert.Multiple(() =>
        {
            Assert.That(semSospesi, Is.Empty);
            Assert.That(varSemestrale, Is.Not.Empty, "Le altre tipologie non cambiano.");
        });
    }

    [Test]
    public async Task TipologiaSenzaRel_ShouldDareAzioneNullAncheDentroLaVecchiaFinestra()
    {
        // Effetto sulla griglia: senza REL SEM. SOSPESI anche 7806, che oggi ha POSTICIPA, resta senza azione.
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        await conn.OpenAsync();
        await using var tx = conn.BeginTransaction();
        await conn.ExecuteAsync("DELETE FROM pfd.RelTestata WHERE TipologiaFattura = 'SEM. SOSPESI'", transaction: tx);
        var (anno, mese) = _f.MeseRiferimento;
        var azione = await conn.ExecuteScalarAsync<string?>("""
            SELECT v.Azione FROM pfd.FattureTestata FT
            LEFT JOIN (SELECT tipologia_fattura, Azione FROM be.vwGestioneFattureFormAnniMesi WHERE anno = @anno AND mese = @mese) v
                   ON v.tipologia_fattura = FT.FkTipologiaFattura
             WHERE FT.IdFattura = 7806
            """, new { anno, mese }, tx);
        tx.Rollback();

        Assert.That(azione, Is.Null);
    }

    [Test]
    public async Task VistaSeed_ShouldAvereUnaSolaRigaPerTipologiaAnnoMese()
    {
        // La join della query non raggruppa: e' corretta solo se la vista non ha doppioni (vero in PROD).
        await using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        var doppioni = await conn.ExecuteScalarAsync<int>("""
            SELECT COUNT(*) FROM (SELECT tipologia_fattura, anno, mese FROM be.vwGestioneFattureFormAnniMesi
                                  GROUP BY tipologia_fattura, anno, mese HAVING COUNT(*) > 1) d
            """);
        Assert.That(doppioni, Is.Zero);
    }
}
