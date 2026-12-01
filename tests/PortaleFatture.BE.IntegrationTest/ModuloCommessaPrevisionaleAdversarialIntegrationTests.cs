using System.Net;
using System.Text.Json;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Entities.SEND.DatiModuloCommesse.Dto;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiModuloCommesse.Queries.Persistence;
using PortaleFatture.BE.IntegrationTest.Http;
using static PortaleFatture.BE.IntegrationTest.ModuloCommessaPrevisionaleTestData;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Casi ostili sul Modulo Commessa previsionale lato aderente: dati di configurazione anomali, cambio
/// d'anno, anagrafiche incomplete. Companion di <see cref="ModuloCommessaObbligatoriHttpTests"/>.
///
/// Il gruppo più importante è quello sul <b>frame legale</b>. La data di chiusura legale di un mese è "il
/// giorno G del mese precedente", dove G viene da <c>cfg.FrameModuloCommessa.framelegale</c> del mese
/// <b>corrente</b>. Fino al 01/12/2026 la query la costruiva con <c>DATEFROMPARTS(anno, mese - 1, G)</c>
/// per <b>tutti</b> i mesi restituiti: con G = 29, 30 o 31 (o con <c>framelegale</c> senza trattino, che
/// vale 31) bastava un mese preceduto da un mese corto perché l'intera chiamata fallisse con "Cannot
/// construct data type date". Oggi il giorno viene riportato all'ultimo del mese, come fa la vista.
/// La tabella è di DATA e cambia ogni mese: un valore anomalo arriva senza alcun rilascio del backend.
///
/// I test che modificano <c>cfg.FrameModuloCommessa</c> la ripristinano nel TearDown: è condivisa.
/// </summary>
[Category("ModuloCommessa")]
[NonParallelizable]
public class ModuloCommessaPrevisionaleAdversarialIntegrationTests
{
    private const string RottaVerifica = "/api/v2/modulocommessa/obbligatori/verifica";
    private const string RottaListaObbligatori = "/api/v2/modulocommessa/obbligatori/lista";
    private const string RottaLista = "/api/v2/modulocommessa/lista";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private ApiTestFactory _factory;
    private Periodo _corrente;
    private Periodo Obbligatorio => _corrente.Piu(OffsetObbligatorio);

    /// <summary>Un anno senza dati né configurazione: i dodici mesi sono tutti generati dalla query.</summary>
    private int AnnoVuoto => _corrente.Anno + 3;

    [OneTimeSetUp]
    public void Setup() => _factory = new ApiTestFactory();

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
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
        await RipristinaFrame();
        _corrente = await MeseCorrente();
    }

    [TearDown]
    public async Task RipristinaTabelleCondivise()
    {
        try { await RipristinaFrame(); }
        catch (Microsoft.Data.SqlClient.SqlException) { /* DB non raggiungibile */ }
    }

    private async Task<HttpResponseMessage> Get(string rotta, string idEnte = Ente)
    {
        var client = _factory.CreateClientAs(Ruolo.ADMIN, idEnte, AuthType.SELFCARE, Profilo.PubblicaAmministrazione);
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

    private Task<List<ModuloCommessaPrevisionaleTotaleDto>> ListaAnno(int anno)
        => Get($"{RottaLista}/{anno}").ContinueWith(t => Leggi<List<ModuloCommessaPrevisionaleTotaleDto>>(t.Result)).Unwrap();

    private static DateTime GiornoDelMesePrecedente(int anno, int mese, int giorno)
    {
        var primo = new DateTime(anno, mese, 1).AddMonths(-1);
        return new DateTime(primo.Year, primo.Month, Math.Min(giorno, DateTime.DaysInMonth(primo.Year, primo.Month)));
    }

    // --- frame legale: giorni che non esistono in tutti i mesi -----------------------------------

    /// <summary>
    /// Il caso che rompeva tutto: con il giorno 31 (o 30, o 29) la chiusura legale di marzo era "31 febbraio".
    /// Un anno intero contiene sempre un mese preceduto da un mese corto.
    /// </summary>
    [TestCase("1-31", 31)]
    [TestCase("1-30", 30)]
    [TestCase("1-29", 29)]
    [TestCase("31", 31, Description = "senza trattino il giorno vale 31")]
    public async Task FrameLegaleConGiornoAlto_ListaPerAnno_ShouldRiportareAllUltimoGiornoDelMese(string frameLegale, int giorno)
    {
        await ImpostaFrame((FrameBase, frameLegale));

        var mesi = await ListaAnno(AnnoVuoto);

        Assert.That(mesi, Has.Count.EqualTo(12));
        foreach (var m in mesi)
            Assert.That(m.DataChiusuraLegale, Is.EqualTo(GiornoDelMesePrecedente(AnnoVuoto, m.MeseValidita, giorno)),
                $"Chiusura legale di {AnnoVuoto}/{m.MeseValidita} con framelegale '{frameLegale}'.");
    }

    [TestCase("1-31")]
    [TestCase("31")]
    public async Task FrameLegaleConGiornoAlto_VerificaEListaObbligatori_ShouldRispondere(string frameLegale)
    {
        await ImpostaFrame((FrameBase, frameLegale));

        Assert.That(await Leggi<bool>(await Get(RottaVerifica)), Is.True);
        Assert.That((await Get(RottaListaObbligatori)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Get(RottaLista)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    /// <summary>
    /// Non regressione della correzione: con un giorno che esiste in ogni mese il risultato è quello di
    /// sempre, cioè quel giorno del mese precedente. Gennaio guarda a dicembre dell'anno prima.
    /// </summary>
    [TestCase("1-15", 15)]
    [TestCase("1-28", 28)]
    [TestCase("1-1", 1)]
    public async Task FrameLegaleConGiornoValido_ShouldRestareIlGiornoDelMesePrecedente(string frameLegale, int giorno)
    {
        await ImpostaFrame((FrameBase, frameLegale));

        var mesi = await ListaAnno(AnnoVuoto);

        foreach (var m in mesi)
        {
            var precedente = new DateTime(AnnoVuoto, m.MeseValidita, 1).AddMonths(-1);
            Assert.That(m.DataChiusuraLegale, Is.EqualTo(new DateTime(precedente.Year, precedente.Month, giorno)));
            Assert.That(m.DataChiusura, Is.EqualTo(new DateTime(precedente.Year, precedente.Month, 19)),
                "La chiusura tecnica dei mesi generati resta il 19 del mese precedente.");
        }
        Assert.That(mesi.Single(m => m.MeseValidita == 1).DataChiusuraLegale!.Value.Year, Is.EqualTo(AnnoVuoto - 1));
    }

    /// <summary>Anno bisestile: il 31 di febbraio diventa il 29, non il 28.</summary>
    [Test]
    public async Task FrameLegale31_AnnoBisestile_ShouldDareIl29Febbraio()
    {
        await ImpostaFrame((FrameBase, "1-31"));

        var mesi = await ListaAnno(2032);

        Assert.That(mesi.Single(m => m.MeseValidita == 3).DataChiusuraLegale, Is.EqualTo(new DateTime(2032, 2, 29)));
    }

    /// <summary>
    /// Mese con previsioni ma senza configurazione: la chiusura legale si calcola dal frame anche qui (ramo
    /// dei dati esistenti, diverso da quello dei mesi generati).
    /// </summary>
    [Test]
    public async Task FrameLegale31_MeseConDatiSenzaConfigurazione_ShouldRispondere()
    {
        await ImpostaFrame((FrameBase, "1-31"));
        var marzo = new Periodo(AnnoVuoto, 3);
        await InserisciPrevisioneCompleta(marzo);

        var mesi = await ListaAnno(AnnoVuoto);

        var mese = mesi.Single(m => m.MeseValidita == 3);
        Assert.That(mese.TotaleNotifiche, Is.EqualTo(1330));
        Assert.That(mese.DataChiusuraLegale, Is.EqualTo(GiornoDelMesePrecedente(AnnoVuoto, 3, 31)));
    }

    /// <summary>Stessa correzione nella query gemella lato pagoPA (ricerca per ente/anno/mese).</summary>
    [Test]
    public async Task FrameLegale31_QueryPagoPA_ShouldRispondere()
    {
        await ImpostaFrame((FrameBase, "1-31"));
        await InserisciPrevisioneCompleta(new Periodo(AnnoVuoto, 3));

        var factory = new DbContextFactory(LocalTestDb.ConnectionString, "pfw");
        using var uow = await factory.Create();
        var righe = (await uow.Query(new DatiModuloCommessaQueryGetByDescrizionePersistence([Ente], AnnoVuoto, 3, Prodotto, null)))!.ToList();

        Assert.That(righe, Is.Not.Empty);
        Assert.That(righe.All(r => r.DataChiusuraLegale == GiornoDelMesePrecedente(AnnoVuoto, 3, 31)), Is.True);
    }

    // --- frame duplicato o assente ----------------------------------------------------------------

    /// <summary>
    /// La tabella dei frame non ha chiave: una riga caricata due volte faceva fallire la query con
    /// "Subquery returned more than 1 value".
    /// </summary>
    [Test]
    public async Task FrameDuplicato_ShouldRispondere()
    {
        await ImpostaFrame((FrameBase, FrameLegaleBase), (FrameBase, FrameLegaleBase));

        Assert.That(await Leggi<bool>(await Get(RottaVerifica)), Is.True);
        var mesi = await ListaAnno(AnnoVuoto);
        Assert.That(mesi, Has.Count.EqualTo(12));
    }

    /// <summary>
    /// Senza il frame del mese corrente la vista di configurazione non restituisce righe per quel mese
    /// (INNER JOIN): per l'aderente è come non avere configurazione. È il sintomo da riconoscere se DATA
    /// non ha ancora caricato il frame a inizio mese.
    /// </summary>
    [Test]
    public async Task FrameAssente_VerificaEListaObbligatori_ShouldReturn404()
    {
        await ImpostaFrame();

        Assert.That((await Get(RottaVerifica)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await Get(RottaListaObbligatori)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>Senza frame la lista per anno funziona comunque: la chiusura legale ripiega sul giorno 19.</summary>
    [Test]
    public async Task FrameAssente_ListaPerAnno_ShouldUsareIlGiorno19()
    {
        await ImpostaFrame();

        var mesi = await ListaAnno(AnnoVuoto);

        Assert.That(mesi, Has.Count.EqualTo(12));
        Assert.That(mesi.All(m => m.DataChiusuraLegale == GiornoDelMesePrecedente(AnnoVuoto, m.MeseValidita, 19)), Is.True);
    }

    // --- configurazione assente o anomala ---------------------------------------------------------

    [Test]
    public async Task ConfigurazioneDelMeseAssente_ShouldReturn404()
    {
        await TogliConfigurazione();

        Assert.That((await Get(RottaVerifica)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await Get(RottaListaObbligatori)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await Get(RottaLista)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    /// <summary>Spazi attorno ai periodi dell'elenco: la vista li toglie.</summary>
    [Test]
    public async Task ConfigurazioneConSpazi_ShouldRiconoscereIMesi()
    {
        await ImpostaConfigurazione(
            obbligatorio: $" {Obbligatorio} ",
            facoltativo: $"{_corrente.Piu(OffsetFacoltativo1)} ; {_corrente.Piu(OffsetFacoltativo2)}",
            archiviato: null);

        var risposta = await Leggi<JsonElement>(await Get(RottaListaObbligatori));

        var lista = risposta.GetProperty("lista");
        Assert.That(lista.GetArrayLength(), Is.EqualTo(1));
        Assert.That(lista[0].GetProperty("meseValidita").GetInt32(), Is.EqualTo(Obbligatorio.Mese));
    }

    /// <summary>
    /// Difetto noto della vista <c>pfd.vConfigurazioneDatiModuloCommessa</c> (di DATA), <b>non corretto</b>:
    /// un elenco vuoto o una voce senza "/" fa fallire la lettura con "Invalid length parameter passed to
    /// the LEFT or SUBSTRING function". La vista filtra le voci senza "/" ma SQL Server può valutare il
    /// <c>LEFT(…, CHARINDEX('/') - 1)</c> prima del filtro. <c>obbligatorio</c> e <c>facoltativo</c> sono
    /// NOT NULL, quindi "nessun mese" si può scrivere solo come stringa vuota: se DATA lo fa, per quell'ente
    /// le rotte rispondono 500. Da segnalare a DATA; il test diventa verde quando la vista viene corretta.
    /// </summary>
    [TestCase("", Description = "nessun mese obbligatorio")]
    [TestCase("2027-4", Description = "voce senza barra")]
    [Ignore("Difetto noto della vista pfd.vConfigurazioneDatiModuloCommessa (DATA): elenco vuoto o voce senza '/' -> errore SQL. Da segnalare a DATA.")]
    public async Task ConfigurazioneConElencoVuotoOMalformato_ShouldRispondere(string obbligatorio)
    {
        await ImpostaConfigurazione(obbligatorio, facoltativo: Lista(_corrente.Piu(OffsetFacoltativo1)), archiviato: null);

        Assert.That(await Leggi<bool>(await Get(RottaVerifica)), Is.False);
    }

    // --- cambio d'anno ----------------------------------------------------------------------------

    /// <summary>
    /// Mese obbligatorio e facoltativi a cavallo dell'anno: i periodi si ordinano e si confrontano per
    /// anno+mese, non per mese.
    /// </summary>
    [Test]
    public async Task ObbligatorioNellAnnoSuccessivo_ShouldEssereRestituitoConIlSuoAnno()
    {
        var gennaio = new Periodo(_corrente.Anno + 1, 1);
        var dicembre = new Periodo(_corrente.Anno + 1, 12);
        await ImpostaConfigurazione(obbligatorio: Lista(gennaio), facoltativo: Lista(dicembre), archiviato: null);
        await InserisciRegioni(gennaio, (RegioneLazio, 11, 22));

        var risposta = await Leggi<JsonElement>(await Get(RottaListaObbligatori));

        var mese = risposta.GetProperty("lista")[0];
        Assert.Multiple(() =>
        {
            Assert.That(mese.GetProperty("annoValidita").GetInt32(), Is.EqualTo(gennaio.Anno));
            Assert.That(mese.GetProperty("meseValidita").GetInt32(), Is.EqualTo(1));
            Assert.That(mese.GetProperty("quarter").GetString(), Is.EqualTo($"{gennaio.Anno}-Q1"));
            Assert.That(mese.GetProperty("valoriRegione")[0].GetProperty("ar").GetInt32(), Is.EqualTo(11));
        });
    }

    // --- anagrafica aderente ----------------------------------------------------------------------

    /// <summary>
    /// Ente fuori dall'export aderenti e senza codice ISTAT: la vista lo espone senza regione. Le rotte
    /// rispondono, con tipo distribuzione 3 e una voce regionale "obbligatoria" senza regione.
    /// </summary>
    [Test]
    public async Task EnteFuoriDallExport_ShouldRispondere()
    {
        await LocalDb("DELETE FROM pfw.DatiModuloCommessaAderenti WHERE Internalistitutionid = @Ente");

        Assert.That(await Leggi<bool>(await Get(RottaVerifica)), Is.True);
        var risposta = await Leggi<JsonElement>(await Get(RottaListaObbligatori));

        Assert.That(risposta.GetProperty("macrocategoriaVendita").GetInt32(), Is.EqualTo(3));
        Assert.That(risposta.GetProperty("lista").GetArrayLength(), Is.EqualTo(1));
    }

    /// <summary>
    /// Difetto noto, <b>non corretto</b>: se l'ultimo export contiene due righe per lo stesso ente,
    /// <c>DatiModuloCommessaAderentiQueryGet</c> (che usa <c>SingleAsync</c>) fallisce e
    /// <c>obbligatori/lista</c> risponde 500 ("Sequence contains more than one element").
    /// <c>obbligatori/verifica</c> non legge l'aderente e non ne risente. Da chiarire con DATA se l'export
    /// garantisce una riga per ente prima di decidere come correggere (quale riga vale?).
    /// </summary>
    [Test]
    [Ignore("Difetto noto: due righe dello stesso ente nell'export aderenti -> obbligatori/lista 500 (SingleAsync). Da chiarire con DATA.")]
    public async Task EnteConDueRigheNellExport_ListaObbligatori_ShouldRispondere()
    {
        await AggiungiSecondaRigaExport();

        Assert.That((await Get(RottaListaObbligatori)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task EnteConDueRigheNellExport_Verifica_ShouldRispondere()
    {
        await AggiungiSecondaRigaExport();

        Assert.That(await Leggi<bool>(await Get(RottaVerifica)), Is.True);
    }

    /// <summary>L'identificativo dell'ente nel token in maiuscolo: il confronto sul DB non distingue le maiuscole.</summary>
    [Test]
    public async Task IdEnteInMaiuscolo_ShouldTrovareGliStessiDati()
    {
        var esito = await Leggi<bool>(await Get(RottaVerifica, Ente.ToUpperInvariant()));

        Assert.That(esito, Is.True);
    }

    // --- distribuzione regionale anomala ----------------------------------------------------------

    /// <summary>
    /// Regione compilata con un codice che non esiste in anagrafica: la riga torna comunque (senza nome),
    /// non sparisce e non rompe la risposta.
    /// </summary>
    [Test]
    public async Task RegioneConCodiceSconosciuto_ShouldTornareSenzaNome()
    {
        await InserisciRegioni(Obbligatorio, ("99", 5, 6));

        var risposta = await Leggi<JsonElement>(await Get(RottaListaObbligatori));

        var regioni = risposta.GetProperty("lista")[0].GetProperty("valoriRegione").EnumerateArray().ToList();
        var sconosciuta = regioni.Single(r => r.GetProperty("istatRegione").GetString() == "99");
        Assert.Multiple(() =>
        {
            Assert.That(sconosciuta.GetProperty("regione").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(sconosciuta.GetProperty("ar").GetInt32(), Is.EqualTo(5));
            Assert.That(sconosciuta.GetProperty("obbligatorio").GetInt32(), Is.EqualTo(0));
            Assert.That(regioni.Any(r => r.GetProperty("istatRegione").GetString() == RegioneLazio), Is.True);
        });
    }

    /// <summary>
    /// La stessa regione compilata due volte nello stesso mese con gli stessi valori: la query ha un
    /// DISTINCT, quindi torna una volta sola.
    /// </summary>
    [Test]
    public async Task RegioneDuplicataIdentica_ShouldTornareUnaVoltaSola()
    {
        await InserisciRegioni(Obbligatorio, (RegioneLazio, 5, 6), (RegioneLazio, 5, 6));

        var risposta = await Leggi<JsonElement>(await Get(RottaListaObbligatori));

        var regioni = risposta.GetProperty("lista")[0].GetProperty("valoriRegione");
        Assert.That(regioni.GetArrayLength(), Is.EqualTo(1));
    }

    /// <summary>
    /// Regioni compilate per un mese <b>non</b> obbligatorio: non devono comparire nel mese obbligatorio.
    /// Presidia la lettura "solo per i mesi obbligatori" di <c>obbligatori/lista</c>.
    /// </summary>
    [Test]
    public async Task RegioniDiUnMeseFacoltativo_NonDevonoFinireNelMeseObbligatorio()
    {
        await InserisciRegioni(_corrente.Piu(OffsetFacoltativo1), (RegionePiemonte, 77, 88));

        var risposta = await Leggi<JsonElement>(await Get(RottaListaObbligatori));

        var regioni = risposta.GetProperty("lista")[0].GetProperty("valoriRegione").EnumerateArray().ToList();
        Assert.That(regioni.Select(r => r.GetProperty("istatRegione").GetString()), Is.EquivalentTo(new[] { RegioneLazio }));
    }

    private static async Task LocalDb(string sql)
    {
        await using var cn = new Microsoft.Data.SqlClient.SqlConnection(LocalTestDb.ConnectionString);
        await Dapper.SqlMapper.ExecuteAsync(cn, sql, new { Ente });
    }
}
