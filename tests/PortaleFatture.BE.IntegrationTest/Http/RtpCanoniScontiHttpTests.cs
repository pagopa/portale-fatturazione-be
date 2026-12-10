using System.Net;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;

namespace PortaleFatture.BE.IntegrationTest.Http;

/// <summary>
/// Rotte api/rtp/canoni* e api/rtp/sconti* (PF-1040): griglia = listino, download = report "Canoni RTP" e
/// "Sconti RTP" con tre sheet ciascuno. Chiamate col profilo RTP (token e nonce prod-pagopa-rtp).
///
/// Seed (viste mock B1-B4): listino canoni 11 voci, listino sconti 9; ottobre 2026 = 7 canoni applicati
/// (4 PSP pagoPA, 2 Altri, 1 CR) e un solo sconto, quello del TSP; marzo 2027 = 9 canoni (4, 3, 2) e
/// 8 sconti (4, 3, 1).
/// </summary>
[Category("RTP")]
public class RtpCanoniScontiHttpTests
{
    private const string Canoni = "/api/rtp/canoni";
    private const string Sconti = "/api/rtp/sconti";

    private ApiTestFactory _factory = null!;

    [OneTimeSetUp]
    public void Setup() => _factory = new ApiTestFactory();

    [OneTimeTearDown]
    public void TearDown() => _factory?.Dispose();

    [SetUp]
    public void CheckDb()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        foreach (var vista in new[] { "be.vwRtpCanoni", "be.vwRtpSconti", "be.vwRtpCanoniApplicati", "be.vwRtpScontiApplicati" })
            TestDb.SkipSeOggettoAssente(LocalTestDb.ConnectionString, vista);
    }

    private async Task<HttpResponseMessage> Post(string rotta, string? body, string ruolo = Ruolo.ADMIN)
    {
        var content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json");
        var resp = await _factory.CreateClientAs(ruolo, prodotto: ProductRoles.PagoPARtp)
            .PostAsync(_factory.WithNonce(rotta, prodotto: ProductRoles.PagoPARtp), content);
        TestContext.Out.WriteLine($"POST {rotta} {body} -> {(int)resp.StatusCode} {resp.StatusCode}");
        return resp;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage resp)
        => JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;

    private static async Task<List<(string Nome, int Righe)>> Sheets(HttpResponseMessage resp)
    {
        using var stream = new MemoryStream(await resp.Content.ReadAsByteArrayAsync());
        using var doc = SpreadsheetDocument.Open(stream, false);
        var wb = doc.WorkbookPart!;
        return wb.Workbook.Sheets!.Elements<Sheet>()
            .Select(s => (s.Name!.Value!, ((WorksheetPart)wb.GetPartById(s.Id!)).Worksheet.Descendants<Row>().Count() - 1))
            .ToList();
    }

    // --- canoni: listino ---

    [TestCase(null, Ruolo.ADMIN)]
    [TestCase("{}", Ruolo.OPERATOR)]
    public async Task Canoni_SenzaFiltri_ShouldRestituire_IlListinoCompleto(string? body, string ruolo)
    {
        var resp = await Post(Canoni, body, ruolo);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var json = await Json(resp);
        Assert.Multiple(() =>
        {
            Assert.That(json.GetArrayLength(), Is.EqualTo(11));
            Assert.That(json.EnumerateArray().Select(x => x.GetProperty("tipologiaContratto").GetString()).Distinct(),
                Is.EqualTo(new[] { "PSP_PAGOPA", "ALTRI", "CR" }));
        });
    }

    [Test]
    public async Task Canoni_ShouldEsporre_LeColonneConcordate()
    {
        var resp = await Post(Canoni, """{ "year": 2026, "month": 10, "tipologie": ["ALTRI"] }""");

        var fee = (await Json(resp)).EnumerateArray().Single(x => x.GetProperty("componente").GetString() == "FEE");
        Assert.Multiple(() =>
        {
            Assert.That(fee.GetProperty("descrizione").GetString(), Does.StartWith("Fee per RTP"));
            Assert.That(fee.GetProperty("trxDa").GetInt64(), Is.EqualTo(100001));
            Assert.That(fee.GetProperty("trxA").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(fee.GetProperty("importo").GetDecimal(), Is.EqualTo(0.005m));
            Assert.That(fee.GetProperty("unita").GetString(), Is.EqualTo("RTP"));
            Assert.That(fee.GetProperty("dataInizioValidita").GetString(), Does.StartWith("2026-01-01"));
            Assert.That(fee.GetProperty("dataFineValidita").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [TestCase("""{ "year": 2025 }""")]
    [TestCase("""{ "tipologie": ["SCONOSCIUTA"] }""")]
    [TestCase("""{ "year": 2026, "month": 13 }""")]
    public async Task Canoni_NessunaVoce_ShouldReturn404(string body)
        => Assert.That((await Post(Canoni, body)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    // --- canoni: download ---

    [Test]
    public async Task CanoniDownload_Ottobre2026_ShouldAvere_TreSheet_NellOrdine()
    {
        var resp = await Post($"{Canoni}/download", """{ "year": 2026, "month": 10 }""");

        Assert.Multiple(async () =>
        {
            Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(resp.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/vnd.ms-excel"));
            Assert.That(await Sheets(resp), Is.EqualTo(new[]
            {
                ("Canone RTP PSP PagoPA", 4),
                ("Canone RTP Altri", 2),
                ("Canone RTP accesso Repository", 1),
            }));
        });
    }

    [Test]
    public async Task CanoniDownload_SenzaBody_ShouldEsportare_LUltimoMese()
    {
        var resp = await Post($"{Canoni}/download", null, Ruolo.OPERATOR);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Sheets(resp)).Select(s => s.Righe), Is.EqualTo(new[] { 4, 3, 2 }), "marzo 2027");
    }

    [Test]
    public async Task CanoniDownload_FiltroTipologia_ShouldLasciare_GliAltriSheetVuoti()
    {
        var resp = await Post($"{Canoni}/download", """{ "year": 2027, "month": 1, "tipologie": ["CR"] }""");

        Assert.That((await Sheets(resp)).Select(s => s.Righe), Is.EqualTo(new[] { 0, 0, 2 }));
    }

    [Test]
    public async Task CanoniDownload_PeriodoSenzaDati_ShouldReturn404()
        => Assert.That((await Post($"{Canoni}/download", """{ "year": 2025, "month": 1 }""")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    // --- sconti: listino ---

    [TestCase(null, 9)]
    [TestCase("""{ "year": 2027 }""", 9)]
    [TestCase("""{ "year": 2026 }""", 7)]
    [TestCase("""{ "year": 2026, "month": 10 }""", 7)]
    [TestCase("""{ "tipologie": ["PSP_PAGOPA", "ALTRI"] }""", 2)]
    public async Task Sconti_ShouldFiltrare_AnnoDiAdesione_ETipologia(string? body, int attese)
    {
        var resp = await Post(Sconti, body);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Json(resp)).GetArrayLength(), Is.EqualTo(attese));
    }

    [Test]
    public async Task Sconti_ShouldEsporre_LeColonneConcordate()
    {
        var resp = await Post(Sconti, """{ "tipologie": ["TSP"] }""", Ruolo.OPERATOR);

        var json = await Json(resp);
        var ultima = json[json.GetArrayLength() - 1];
        Assert.Multiple(() =>
        {
            Assert.That(json[0].GetProperty("tipologiaSconto").GetString(), Is.EqualTo("TSP"));
            Assert.That(json[0].GetProperty("anno").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(json[0].GetProperty("spAggregatiDa").GetInt32(), Is.EqualTo(2));
            Assert.That(json[0].GetProperty("spAggregatiA").GetInt32(), Is.EqualTo(2));
            Assert.That(json[0].GetProperty("percentuale").GetDecimal(), Is.EqualTo(3m));
            Assert.That(ultima.GetProperty("spAggregatiA").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(ultima.GetProperty("note").GetString(), Does.Contain("TOP 15"));
            Assert.That(ultima.GetProperty("descrizione").GetString(), Does.Contain("16"));
        });
    }

    [TestCase("""{ "year": 2026, "tipologie": ["ALTRI"] }""")]
    [TestCase("""{ "tipologie": ["CR"] }""")]
    public async Task Sconti_NessunaVoce_ShouldReturn404(string body)
        => Assert.That((await Post(Sconti, body)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    // --- sconti: download ---

    [Test]
    public async Task ScontiDownload_SenzaBody_ShouldAvere_TreSheet_NellOrdine()
    {
        var resp = await Post($"{Sconti}/download", null);

        Assert.Multiple(async () =>
        {
            Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(resp.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/vnd.ms-excel"));
            Assert.That(await Sheets(resp), Is.EqualTo(new[]
            {
                ("Sconti PSP PagoPA", 4),
                ("Sconti Altri", 3),
                ("Sconti TSP", 1),
            }));
        });
    }

    [Test]
    public async Task ScontiDownload_Ottobre2026_ShouldAvere_SoloLoScontoTSP()
    {
        var resp = await Post($"{Sconti}/download", """{ "year": 2026, "month": 10 }""", Ruolo.OPERATOR);

        Assert.That((await Sheets(resp)).Select(s => s.Righe), Is.EqualTo(new[] { 0, 0, 1 }), "l'adesione vale dal 2027");
    }

    [TestCase("""{ "year": 2025, "month": 1 }""")]
    [TestCase("""{ "year": 2026, "month": 10, "tipologie": ["PSP_PAGOPA"] }""")]
    public async Task ScontiDownload_NessunoSconto_ShouldReturn404(string body)
        => Assert.That((await Post($"{Sconti}/download", body)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
}
