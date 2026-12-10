using System.Net;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;

namespace PortaleFatture.BE.IntegrationTest.Http;

/// <summary>
/// Rotte api/rtp/contracts* (PF-1040): filtri Anno, Mese e Tipologia, griglia e report "Anagrafica".
/// Chiamate col profilo RTP (token e nonce prod-pagopa-rtp), l'unico ammesso da PagoPARtpPolicy (D9).
///
/// Seed (vista mock B0_vwRtpContracts): 9 contratti da ottobre 2026 a marzo 2027; ottobre 2026 = 7.
/// </summary>
[Category("RTP")]
public class RtpContrattiHttpTests
{
    private const string Base = "/api/rtp/contracts";
    private const string Paginazione = "&page=1&pageSize=10";

    private ApiTestFactory _factory = null!;

    [OneTimeSetUp]
    public void Setup() => _factory = new ApiTestFactory();

    [OneTimeTearDown]
    public void TearDown() => _factory?.Dispose();

    [SetUp]
    public void CheckDb()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        TestDb.SkipSeOggettoAssente(LocalTestDb.ConnectionString, "be.vwRtpContracts");
    }

    private HttpClient Client(string ruolo = Ruolo.ADMIN) => _factory.CreateClientAs(ruolo, prodotto: ProductRoles.PagoPARtp);

    private string Rotta(string rotta) => _factory.WithNonce(rotta, prodotto: ProductRoles.PagoPARtp);

    private async Task<HttpResponseMessage> Post(string rotta, string? body, string query = "", string ruolo = Ruolo.ADMIN)
    {
        var content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json");
        var resp = await Client(ruolo).PostAsync(Rotta(rotta) + query, content);
        TestContext.Out.WriteLine($"POST {rotta}{query} {body} -> {(int)resp.StatusCode} {resp.StatusCode}");
        return resp;
    }

    private async Task<HttpResponseMessage> Get(string rotta, string ruolo = Ruolo.ADMIN)
    {
        var resp = await Client(ruolo).GetAsync(Rotta(rotta));
        TestContext.Out.WriteLine($"GET {rotta} -> {(int)resp.StatusCode} {resp.StatusCode}");
        return resp;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage resp)
        => JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;

    private static List<string?> Contratti(JsonElement json)
        => json.GetProperty("contratti").EnumerateArray().Select(x => x.GetProperty("contractId").GetString()).ToList();

    // --- filtri ---

    [TestCase(Ruolo.ADMIN)]
    [TestCase(Ruolo.OPERATOR)]
    public async Task Years_ShouldRestituire_GliAnni_DalPiuRecente(string ruolo)
    {
        var resp = await Get($"{Base}/years", ruolo);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Json(resp)).EnumerateArray().Select(x => x.GetInt32()), Is.EqualTo(new[] { 2027, 2026 }));
    }

    [TestCase("""{ "year": 2026 }""", new[] { 10, 11, 12 })]
    [TestCase("""{ "year": 2027 }""", new[] { 1, 2, 3 })]
    [TestCase("{}", new[] { 1, 2, 3 })]
    [TestCase(null, new[] { 1, 2, 3 })]
    public async Task Months_ShouldRestituire_IMesiDellAnno_OUltimoAnno(string? body, int[] attesi)
    {
        var resp = await Post($"{Base}/months", body);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Json(resp)).EnumerateArray().Select(x => x.GetInt32()), Is.EqualTo(attesi));
    }

    [Test]
    public async Task Months_AnnoSenzaDati_ShouldReturn404()
        => Assert.That((await Post($"{Base}/months", """{ "year": 2025 }""")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    [Test]
    public async Task Tipologie_ShouldRestituire_CodiceEDescrizione_NellOrdineDeiRequisiti()
    {
        var resp = await Get($"{Base}/tipologie");

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await Json(resp);
        Assert.Multiple(() =>
        {
            Assert.That(json.EnumerateArray().Select(x => x.GetProperty("codice").GetString()), Is.EqualTo(new[] { "PSP_PAGOPA", "ALTRI", "CR" }));
            Assert.That(json[0].GetProperty("descrizione").GetString(), Is.EqualTo("SPD PSP pagoPA"));
        });
    }

    // --- griglia ---

    [Test]
    public async Task Grid_Ottobre2026_ShouldRestituire_7Contratti_ConTutteLeColonne()
    {
        var resp = await Post(Base, """{ "year": 2026, "month": 10 }""", Paginazione);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await Json(resp);
        var psp02 = json.GetProperty("contratti").EnumerateArray().Single(x => x.GetProperty("contractId").GetString() == "RTP-PSP-02");
        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("count").GetInt32(), Is.EqualTo(7));
            Assert.That(Contratti(json), Is.EqualTo(new[]
                { "RTP-PSP-01", "RTP-PSP-02", "RTP-PSP-04", "RTP-PSP-03", "RTP-ALT-01", "RTP-ALT-02", "RTP-CR-01" }));
            Assert.That(psp02.GetProperty("institutionId").GetString(), Is.EqualTo("ENTE-PSP-02"));
            Assert.That(psp02.GetProperty("name").GetString(), Is.EqualTo("Banca Beta S.p.A."));
            Assert.That(psp02.GetProperty("taxCode").GetString(), Is.EqualTo("00000000002"));
            Assert.That(psp02.GetProperty("tipologiaContratto").GetString(), Is.EqualTo("PSP_PAGOPA"));
            Assert.That(psp02.GetProperty("tipologiaContrattoDescrizione").GetString(), Is.EqualTo("SPD PSP pagoPA"));
            Assert.That(psp02.GetProperty("tspId").GetString(), Is.EqualTo("TSP-01"));
            Assert.That(psp02.GetProperty("tspName").GetString(), Is.EqualTo("TSP Kappa S.r.l."));
            Assert.That(psp02.GetProperty("dataAdesione").GetString(), Does.StartWith("2026-10-01"));
            Assert.That(psp02.GetProperty("year").GetInt32(), Is.EqualTo(2026));
            Assert.That(psp02.GetProperty("month").GetInt32(), Is.EqualTo(10));
        });
    }

    [TestCase("{}")]
    [TestCase(null)]
    public async Task Grid_SenzaFiltri_ShouldMostrare_LUltimoMese(string? body)
    {
        var resp = await Post(Base, body, Paginazione);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await Json(resp);
        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("count").GetInt32(), Is.EqualTo(9));
            Assert.That(json.GetProperty("contratti").EnumerateArray().Select(x => x.GetProperty("month").GetInt32()).Distinct(),
                Is.EqualTo(new[] { 3 }), "marzo 2027, ultimo mese del seed");
        });
    }

    [Test]
    public async Task Grid_FiltriTipologiaEContratto_ShouldCombinarsi()
    {
        var resp = await Post(Base, """{ "year": 2027, "month": 1, "tipologie": ["CR"], "contractIds": ["RTP-CR-02", "RTP-PSP-01"] }""", Paginazione);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(Contratti(await Json(resp)), Is.EqualTo(new[] { "RTP-CR-02" }));
    }

    [Test]
    public async Task Grid_ListeVuote_ShouldValere_NessunFiltro()
    {
        var resp = await Post(Base, """{ "year": 2026, "month": 10, "tipologie": [], "contractIds": [] }""", Paginazione);

        Assert.That((await Json(resp)).GetProperty("count").GetInt32(), Is.EqualTo(7));
    }

    [Test]
    public async Task Grid_Paginazione_ShouldRestituire_LaPagina_ConIlTotale()
    {
        var resp = await Post(Base, """{ "year": 2026, "month": 10 }""", "&page=3&pageSize=3");

        var json = await Json(resp);
        Assert.Multiple(() =>
        {
            Assert.That(json.GetProperty("count").GetInt32(), Is.EqualTo(7));
            Assert.That(Contratti(json), Is.EqualTo(new[] { "RTP-CR-01" }));
        });
    }

    [Test]
    public async Task Grid_RTPCR02_ShouldEssereAssente_Prima_DellAdesione()
    {
        var resp = await Post(Base, """{ "year": 2026, "month": 12, "contractIds": ["RTP-CR-02"] }""", Paginazione);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "lista vuota = 404");
    }

    [Test]
    public async Task Grid_PeriodoSenzaDati_ShouldReturn404()
        => Assert.That((await Post(Base, """{ "year": 2025, "month": 1 }""", Paginazione)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    // --- download ---

    private static async Task<List<(string Nome, int Righe)>> Sheets(HttpResponseMessage resp)
    {
        using var stream = new MemoryStream(await resp.Content.ReadAsByteArrayAsync());
        using var doc = SpreadsheetDocument.Open(stream, false);
        var wb = doc.WorkbookPart!;
        return wb.Workbook.Sheets!.Elements<Sheet>()
            .Select(s => (s.Name!.Value!, ((WorksheetPart)wb.GetPartById(s.Id!)).Worksheet.Descendants<Row>().Count() - 1))
            .ToList();
    }

    /// <summary>
    /// Il report ha sempre i tre sheet nell'ordine dei requisiti, con le stesse righe della griglia
    /// (ottobre 2026: 4 PSP pagoPA, 2 Altri, 1 CR).
    /// </summary>
    [Test]
    public async Task Download_ShouldAvere_TreSheet_NellOrdine_ConLeRigheDellaGriglia()
    {
        var resp = await Post($"{Base}/download", """{ "year": 2026, "month": 10 }""");

        Assert.Multiple(async () =>
        {
            Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(resp.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/vnd.ms-excel"));
            Assert.That(await Sheets(resp), Is.EqualTo(new[]
            {
                ("Anagrafica RTP PSP PagoPA", 4),
                ("Anagrafica RTP Altri", 2),
                ("Anagrafica RTP CR", 1),
            }));
        });
    }

    [Test]
    public async Task Download_FiltroTipologia_ShouldLasciare_GliAltriSheetVuoti()
    {
        var resp = await Post($"{Base}/download", """{ "year": 2026, "month": 10, "tipologie": ["CR"] }""", ruolo: Ruolo.OPERATOR);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await Sheets(resp), Is.EqualTo(new[]
        {
            ("Anagrafica RTP PSP PagoPA", 0),
            ("Anagrafica RTP Altri", 0),
            ("Anagrafica RTP CR", 1),
        }));
    }

    [Test]
    public async Task Download_SenzaBody_ShouldEsportare_LUltimoMese()
    {
        var resp = await Post($"{Base}/download", null);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Sheets(resp)).Sum(s => s.Righe), Is.EqualTo(9));
    }

    [Test]
    public async Task Download_PeriodoSenzaDati_ShouldReturn404()
        => Assert.That((await Post($"{Base}/download", """{ "year": 2025, "month": 1 }""")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
}
