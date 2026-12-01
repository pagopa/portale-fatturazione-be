using System.Net;
using System.Text.Json;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Entities.SEND.DatiModuloCommesse.Dto;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiModuloCommesse.Queries.Persistence;
using static PortaleFatture.BE.IntegrationTest.ModuloCommessaPrevisionaleTestData;

namespace PortaleFatture.BE.IntegrationTest.Http;

/// <summary>
/// Test HTTP sul Modulo Commessa previsionale lato aderente:
/// <list type="bullet">
/// <item><c>GET api/v2/modulocommessa/obbligatori/verifica</c> — c'è un mese obbligatorio non compilato?</item>
/// <item><c>GET api/v2/modulocommessa/obbligatori/lista</c> — i mesi obbligatori da compilare;</item>
/// <item><c>GET api/v2/modulocommessa/regioni</c> — anagrafica regioni/province;</item>
/// <item><c>GET api/v2/modulocommessa/lista/{anno?}</c> e <c>…/dettaglio/{anno}/{mese}</c>, che condividono
/// lo stesso handler (<c>DatiModuloCommessaPrevisionaleQueryByAnnoHandler</c>).</item>
/// </list>
///
/// Nascono come <b>test di caratterizzazione</b> (01/12/2026): fotografano le risposte prima
/// dell'ottimizzazione dell'handler, che eseguiva la query dei valori per regione una volta per riga
/// (mese × tipo spedizione). Devono restare verdi a ogni modifica di handler e query.
///
/// L'oracolo dei valori per regione è la query stessa, eseguita direttamente per ogni mese: così il test
/// verifica che l'handler assegni a ogni mese le <b>sue</b> regioni, comunque decida di leggerle.
///
/// Dati e periodi: v. <see cref="ModuloCommessaPrevisionaleTestData"/> (offset dal mese corrente del DB).
/// Richiede il container di test attivo (da tests/: docker compose up -d --build).
/// </summary>
[Category("ModuloCommessa")]
[NonParallelizable]
public class ModuloCommessaObbligatoriHttpTests
{
    private const string RottaVerifica = "/api/v2/modulocommessa/obbligatori/verifica";
    private const string RottaListaObbligatori = "/api/v2/modulocommessa/obbligatori/lista";
    private const string RottaRegioni = "/api/v2/modulocommessa/regioni";
    private const string RottaLista = "/api/v2/modulocommessa/lista";
    private const string RottaDettaglio = "/api/v2/modulocommessa/dettaglio";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private ApiTestFactory _factory;
    private Periodo _corrente;
    private Periodo Obbligatorio => _corrente.Piu(OffsetObbligatorio);

    private sealed class ObbligatoriResponse
    {
        public int MacrocategoriaVendita { get; set; }
        public string? DescrizioneMacrocategoriaVendita { get; set; }
        public List<ModuloCommessaPrevisionaleTotaleDto>? Lista { get; set; }
    }

    [OneTimeSetUp]
    public void Setup() => _factory = new ApiTestFactory();

    [OneTimeTearDown]
    public async Task TearDown()
    {
        _factory?.Dispose();
        try { await Pulisci(); }
        catch (Microsoft.Data.SqlClient.SqlException) { /* DB non raggiungibile: la suite è stata saltata */ }
    }

    [SetUp]
    public async Task PreparaScenario()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        await Prepara();
        _corrente = await MeseCorrente();
    }

    private async Task<HttpResponseMessage> Get(string rotta, string? idEnte = Ente, string? ruolo = Ruolo.ADMIN,
        string? auth = AuthType.SELFCARE)
    {
        var client = _factory.CreateClientAs(ruolo, idEnte, auth, Profilo.PubblicaAmministrazione);
        var resp = await client.GetAsync(_factory.WithNonce(rotta, idEnte));
        TestContext.Out.WriteLine($"{rotta} -> {(int)resp.StatusCode} {resp.StatusCode}");
        return resp;
    }

    private static async Task<T> Leggi<T>(HttpResponseMessage resp)
    {
        var body = await resp.Content.ReadAsStringAsync();
        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }

    /// <summary>Oracolo: i valori per regione di un mese, letti direttamente con la query di produzione.</summary>
    private static async Task<List<ValoriRegioneDto>> RegioniDalDb(int anno, int mese, string idEnte = Ente)
    {
        var factory = new DbContextFactory(LocalTestDb.ConnectionString, "pfw");
        using var uow = await factory.Create();
        var righe = await uow.Query(new DatiValoriRegioneModuloCommessaQueryGetPersistence(idEnte, anno, mese));
        return righe?.ToList() ?? [];
    }

    private static string Chiave(ValoriRegioneDto v) =>
        $"{v.IstatRegione}|{v.IstatProvincia}|{v.Regione}|{v.Provincia}|{v.AR}|{v.A890}|{v.IsRegione}|{v.calcolato}|{v.Obbligatorio}";

    private static async Task AssertRegioniComeDalDb(IEnumerable<ModuloCommessaPrevisionaleTotaleDto> mesi)
    {
        foreach (var mese in mesi)
        {
            var attese = (await RegioniDalDb(mese.AnnoValidita, mese.MeseValidita)).Select(Chiave).OrderBy(x => x).ToList();
            var ottenute = (mese.ValoriRegione ?? []).Select(Chiave).OrderBy(x => x).ToList();
            Assert.That(ottenute, Is.EqualTo(attese),
                $"Le regioni di {mese.AnnoValidita}/{mese.MeseValidita} devono essere quelle di quel mese.");
        }
    }

    // --- obbligatori/verifica ---------------------------------------------------------------------

    [Test]
    public async Task Verifica_ObbligatorioNonCompilato_ShouldReturnTrue()
    {
        var esito = await Leggi<bool>(await Get(RottaVerifica));

        Assert.That(esito, Is.True, "Il mese obbligatorio non ha previsioni: c'è qualcosa da compilare.");
    }

    [Test]
    public async Task Verifica_ObbligatorioCompilato_ShouldReturnFalse()
    {
        await InserisciPrevisioneCompleta(Obbligatorio);

        var esito = await Leggi<bool>(await Get(RottaVerifica));

        Assert.That(esito, Is.False);
    }

    /// <summary>
    /// Basta una riga con le notifiche valorizzate perché il mese risulti compilato: il totale notifiche
    /// del mese è la somma delle righe presenti, e quelle mancanti non lo riportano a "vuoto".
    /// </summary>
    [Test]
    public async Task Verifica_ObbligatorioCompilatoSoloInParte_ShouldReturnFalse()
    {
        await InserisciPrevisione(Obbligatorio, (3, 300, 20));

        var esito = await Leggi<bool>(await Get(RottaVerifica));

        Assert.That(esito, Is.False);
    }

    /// <summary>La distribuzione regionale non conta per la verifica: guarda solo le previsioni.</summary>
    [Test]
    public async Task Verifica_SoloRegioniCompilate_ShouldReturnTrue()
    {
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 100, 50));

        var esito = await Leggi<bool>(await Get(RottaVerifica));

        Assert.That(esito, Is.True);
    }

    [Test]
    public async Task Verifica_EnteSenzaConfigurazioneDelMese_ShouldReturn404()
    {
        var resp = await Get(RottaVerifica, EnteSenzaConfigurazione);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    // --- obbligatori/lista ------------------------------------------------------------------------

    [Test]
    public async Task ListaObbligatori_ObbligatorioNonCompilato_ShouldRestituireSoloIlMeseObbligatorio()
    {
        var risposta = await Leggi<ObbligatoriResponse>(await Get(RottaListaObbligatori));

        Assert.That(risposta.Lista, Has.Count.EqualTo(1));
        var mese = risposta.Lista![0];
        Assert.Multiple(() =>
        {
            Assert.That((mese.AnnoValidita, mese.MeseValidita), Is.EqualTo((Obbligatorio.Anno, Obbligatorio.Mese)));
            Assert.That(mese.Source, Is.EqualTo("obbligatorio"));
            Assert.That(mese.Modifica, Is.True, "Entro la finestra un obbligatorio è modificabile.");
            Assert.That(mese.IdEnte, Is.EqualTo(Ente));
            Assert.That(mese.IdTipoContratto, Is.EqualTo(TipoContrattoPac));
            Assert.That(mese.Totale, Is.Null);
            Assert.That(mese.TotaleNotifiche, Is.Null);
            Assert.That(risposta.DescrizioneMacrocategoriaVendita, Is.EqualTo("Comuni"));
            Assert.That(risposta.MacrocategoriaVendita, Is.EqualTo(1), "Comuni = tipo distribuzione 1.");
        });
    }

    /// <summary>
    /// Senza distribuzione compilata, il mese obbligatorio espone le regioni obbligatorie dell'ente (quelle
    /// dell'export aderenti) con i valori vuoti.
    /// </summary>
    [Test]
    public async Task ListaObbligatori_SenzaRegioniCompilate_ShouldEsporreLeRegioniObbligatorieVuote()
    {
        var risposta = await Leggi<ObbligatoriResponse>(await Get(RottaListaObbligatori));

        var regioni = risposta.Lista![0].ValoriRegione!;
        Assert.Multiple(() =>
        {
            Assert.That(regioni.Select(r => r.IstatRegione), Is.EquivalentTo(new[] { RegioneLazio }));
            Assert.That(regioni.Select(r => r.Regione), Is.EquivalentTo(new[] { "Lazio" }));
            Assert.That(regioni.All(r => r.AR is null && r.A890 is null), Is.True);
            Assert.That(regioni.All(r => r.Obbligatorio == 1), Is.True);
        });
        await AssertRegioniComeDalDb(risposta.Lista!);
    }

    /// <summary>
    /// La regione obbligatoria (Lazio) compilata, più una regione facoltativa compilata a metà (Piemonte,
    /// che non è nell'export dell'ente).
    /// </summary>
    [Test]
    public async Task ListaObbligatori_ConRegioniCompilate_ShouldEsporreIValoriDelMese()
    {
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 400, 250), (RegionePiemonte, 7, null));

        var risposta = await Leggi<ObbligatoriResponse>(await Get(RottaListaObbligatori));

        var regioni = risposta.Lista![0].ValoriRegione!.ToDictionary(r => r.IstatRegione!);
        Assert.Multiple(() =>
        {
            Assert.That(regioni.Keys, Is.EquivalentTo(new[] { RegioneLazio, RegionePiemonte }));
            Assert.That((regioni[RegioneLazio].AR, regioni[RegioneLazio].A890), Is.EqualTo(((int?)400, (int?)250)));
            Assert.That(regioni[RegioneLazio].Obbligatorio, Is.EqualTo(1));
            Assert.That((regioni[RegionePiemonte].AR, regioni[RegionePiemonte].A890), Is.EqualTo(((int?)7, (int?)null)));
            Assert.That(regioni[RegionePiemonte].Obbligatorio, Is.EqualTo(0), "Compilata ma non obbligatoria.");
        });
        await AssertRegioniComeDalDb(risposta.Lista!);
    }

    /// <summary>Compilata solo una regione facoltativa: quella obbligatoria compare comunque, vuota.</summary>
    [Test]
    public async Task ListaObbligatori_SoloRegioneFacoltativaCompilata_ShouldEsporreAncheLObbligatoriaVuota()
    {
        await InserisciRegioni(Obbligatorio, (RegionePiemonte, 7, 3));

        var risposta = await Leggi<ObbligatoriResponse>(await Get(RottaListaObbligatori));

        var regioni = risposta.Lista![0].ValoriRegione!.ToDictionary(r => r.IstatRegione!);
        Assert.Multiple(() =>
        {
            Assert.That(regioni.Keys, Is.EquivalentTo(new[] { RegioneLazio, RegionePiemonte }));
            Assert.That(regioni[RegioneLazio].AR, Is.Null, "Obbligatoria ma non compilata.");
            Assert.That(regioni[RegioneLazio].Obbligatorio, Is.EqualTo(1));
        });
        await AssertRegioniComeDalDb(risposta.Lista!);
    }

    [Test]
    public async Task ListaObbligatori_ObbligatorioCompilato_ShouldReturn404()
    {
        await InserisciPrevisioneCompleta(Obbligatorio);

        var resp = await Get(RottaListaObbligatori);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task ListaObbligatori_EnteSenzaConfigurazioneDelMese_ShouldReturn404()
    {
        var resp = await Get(RottaListaObbligatori, EnteSenzaConfigurazione);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>
    /// Due mesi obbligatori, uno solo compilato: la lista li restituisce entrambi (regola attuale: basta un
    /// obbligatorio vuoto perché tornino tutti), ciascuno con le proprie regioni.
    /// </summary>
    [Test]
    public async Task ListaObbligatori_DueObbligatoriUnoCompilato_ShouldRestituirliEntrambiConLeProprieRegioni()
    {
        var secondo = _corrente.Piu(OffsetFacoltativo1);
        await ImpostaConfigurazione(obbligatorio: Lista(Obbligatorio, secondo),
            facoltativo: Lista(_corrente.Piu(OffsetFacoltativo2)), archiviato: null);
        await InserisciPrevisioneCompleta(Obbligatorio);
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 600, 400));
        await InserisciRegioni(secondo, (RegioneLombardia, 5, 6));

        var risposta = await Leggi<ObbligatoriResponse>(await Get(RottaListaObbligatori));

        var mesi = risposta.Lista!.ToDictionary(m => new Periodo(m.AnnoValidita, m.MeseValidita));
        Assert.Multiple(() =>
        {
            Assert.That(mesi.Keys, Is.EquivalentTo(new[] { Obbligatorio, secondo }));
            Assert.That(mesi[Obbligatorio].TotaleNotifiche, Is.EqualTo(1330));
            Assert.That(mesi[secondo].TotaleNotifiche, Is.Null);
            Assert.That(mesi[Obbligatorio].ValoriRegione!.Single(r => r.IstatRegione == RegioneLazio).AR, Is.EqualTo(600));
            Assert.That(mesi[secondo].ValoriRegione!.Single(r => r.IstatRegione == RegioneLombardia).AR, Is.EqualTo(5));
            Assert.That(mesi[secondo].ValoriRegione!.Single(r => r.IstatRegione == RegioneLazio).AR, Is.Null,
                "Il Lazio è compilato solo nell'altro mese: i valori non devono passare da un mese all'altro.");
        });
        await AssertRegioniComeDalDb(risposta.Lista!);
    }

    // --- lista/{anno?} ----------------------------------------------------------------------------

    [Test]
    public async Task Lista_SenzaAnno_ShouldRestituireIMesiDalTrimestreDelPiuVecchioConfigurato()
    {
        var mesi = await Leggi<List<ModuloCommessaPrevisionaleTotaleDto>>(await Get(RottaLista));

        var ottenuti = mesi.ToDictionary(m => new Periodo(m.AnnoValidita, m.MeseValidita), m => m.Source!);
        Assert.That(ottenuti, Is.EquivalentTo(MesiAttesiSenzaFiltro(_corrente)));
        Assert.That(mesi.Where(m => m.Source == "archiviato").All(m => !m.Modifica), Is.True,
            "Un mese archiviato non è mai modificabile.");
        await AssertRegioniComeDalDb(mesi);
    }

    [Test]
    public async Task Lista_ConPrevisioneCompleta_ShouldAggregareLeTreSpedizioniNelMese()
    {
        await InserisciPrevisioneCompleta(Obbligatorio);
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 600, 400));

        var mesi = await Leggi<List<ModuloCommessaPrevisionaleTotaleDto>>(await Get(RottaLista));

        var mese = mesi.Single(m => m.AnnoValidita == Obbligatorio.Anno && m.MeseValidita == Obbligatorio.Mese);
        Assert.Multiple(() =>
        {
            Assert.That(mese.TotaleNotificheAnalogicoARNaz, Is.EqualTo(600));
            Assert.That(mese.TotaleNotificheAnalogicoARInternaz, Is.EqualTo(10));
            Assert.That(mese.TotaleNotificheAnalogico890Naz, Is.EqualTo(400));
            Assert.That(mese.TotaleNotificheDigitaleNaz, Is.EqualTo(300));
            Assert.That(mese.TotaleNotificheDigitaleInternaz, Is.EqualTo(20));
            Assert.That(mese.TotaleNotificheAnalogico, Is.EqualTo(1010));
            Assert.That(mese.TotaleNotificheDigitale, Is.EqualTo(320));
            Assert.That(mese.TotaleNotifiche, Is.EqualTo(1330));
            Assert.That(mese.Stato, Is.EqualTo(Stato));
            Assert.That(mese.Source, Is.EqualTo("obbligatorio"));
        });
        await AssertRegioniComeDalDb(mesi);
    }

    [Test]
    public async Task Lista_PerAnno_ShouldRestituireDodiciMesiConLeProprieRegioni()
    {
        await InserisciPrevisioneCompleta(Obbligatorio);
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 600, 400));

        var mesi = await Leggi<List<ModuloCommessaPrevisionaleTotaleDto>>(await Get($"{RottaLista}/{Obbligatorio.Anno}"));

        Assert.That(mesi.Select(m => m.MeseValidita), Is.EquivalentTo(Enumerable.Range(1, 12)));
        Assert.That(mesi.All(m => m.AnnoValidita == Obbligatorio.Anno), Is.True);
        Assert.That(mesi.Single(m => m.MeseValidita == Obbligatorio.Mese).TotaleNotifiche, Is.EqualTo(1330));
        await AssertRegioniComeDalDb(mesi);
    }

    // --- dettaglio/{anno}/{mese} ------------------------------------------------------------------

    [Test]
    public async Task Dettaglio_MeseObbligatorio_ShouldRestituireIlMeseConLeSueRegioni()
    {
        await InserisciPrevisioneCompleta(Obbligatorio);
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 600, 400));

        var risposta = await Leggi<ObbligatoriResponse>(await Get($"{RottaDettaglio}/{Obbligatorio.Anno}/{Obbligatorio.Mese}"));

        Assert.That(risposta.Lista, Has.Count.EqualTo(1));
        Assert.That(risposta.Lista![0].TotaleNotifiche, Is.EqualTo(1330));
        Assert.That(risposta.Lista![0].ValoriRegione!.Single(r => r.IstatRegione == RegioneLazio).AR, Is.EqualTo(600));
        await AssertRegioniComeDalDb(risposta.Lista!);
    }

    // --- regioni ----------------------------------------------------------------------------------

    /// <summary>Anagrafica statica: una riga per provincia con la sua regione, regioni in ordine decrescente.</summary>
    [Test]
    public async Task Regioni_ShouldRestituireLeProvinceConLaLoroRegione()
    {
        var righe = await Leggi<List<JsonElement>>(await Get(RottaRegioni));

        var coppie = righe.Select(r => (Regione: r.GetProperty("regione").GetString(), Provincia: r.GetProperty("provincia").GetString())).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(coppie, Does.Contain(("Lazio", "Roma")));
            Assert.That(coppie, Does.Contain(("Lombardia", "Milano")));
            Assert.That(coppie.Select(c => c.Regione), Is.Ordered.Descending);
            Assert.That(righe[0].GetProperty("istatRegione").GetString(), Is.Not.Empty);
            Assert.That(righe[0].GetProperty("istatProvincia").GetString(), Is.Not.Empty);
        });
    }

    /// <summary>L'anagrafica non dipende dall'ente: stessa risposta per due enti diversi.</summary>
    [Test]
    public async Task Regioni_ShouldEssereUgualePerTuttiGliEnti()
    {
        var a = await (await Get(RottaRegioni)).Content.ReadAsStringAsync();
        var b = await (await Get(RottaRegioni, EnteSenzaConfigurazione)).Content.ReadAsStringAsync();

        Assert.That(b, Is.EqualTo(a));
    }

    // --- autorizzazione e isolamento --------------------------------------------------------------

    [TestCase(RottaVerifica)]
    [TestCase(RottaListaObbligatori)]
    [TestCase(RottaRegioni)]
    public async Task SenzaAutenticazione_ShouldReturn401(string rotta)
    {
        var resp = await Get(rotta, ruolo: null);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    /// <summary>Sono rotte dell'aderente: un'identità admin pagoPA non le può chiamare.</summary>
    [TestCase(RottaVerifica)]
    [TestCase(RottaListaObbligatori)]
    [TestCase(RottaRegioni)]
    public async Task IdentitaPagoPA_ShouldReturn403(string rotta)
    {
        var resp = await Get(rotta, auth: AuthType.PAGOPA);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [TestCase(RottaVerifica)]
    [TestCase(RottaListaObbligatori)]
    [TestCase(RottaRegioni)]
    public async Task Operator_ShouldPoterLeggere(string rotta)
    {
        var resp = await Get(rotta, ruolo: Ruolo.OPERATOR);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// L'ente viene dal token, non dalla richiesta: un altro ente non vede né i mesi né le previsioni
    /// dell'ente di test.
    /// </summary>
    [Test]
    public async Task AltroEnte_NonDeveVedereIDatiDellEnteDiTest()
    {
        await InserisciPrevisioneCompleta(Obbligatorio);

        var verifica = await Get(RottaVerifica, EnteSenzaConfigurazione);
        var lista = await Get(RottaLista, EnteSenzaConfigurazione);

        Assert.That(verifica.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(lista.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
