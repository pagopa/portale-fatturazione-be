using System.Net;
using System.Text;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;

namespace PortaleFatture.BE.IntegrationTest.Http;

/// <summary>
/// Accesso alle rotte api/rtp/canoni* e api/rtp/sconti* (PF-1040, D9): come per l'anagrafica, solo il
/// profilo RTP. Altro prodotto 403 (PagoPARtpPolicy), nonce di altro prodotto 419, anonimo 401, utente
/// SelfCare 403. Più gli input ostili che non arrivano dal portale.
/// </summary>
[Category("RTP")]
public class RtpCanoniScontiAdversarialHttpTests
{
    private const int SessionExpired = 419;
    private const string Body = """{ "year": 2026, "month": 10 }""";

    private static readonly string[] Rotte = ["/api/rtp/canoni", "/api/rtp/canoni/download", "/api/rtp/sconti", "/api/rtp/sconti/download"];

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

    private async Task<HttpResponseMessage> Chiama(string rotta, HttpClient client, string prodottoNonce, string body = Body)
    {
        var resp = await client.PostAsync(_factory.WithNonce(rotta, prodotto: prodottoNonce),
            new StringContent(body, Encoding.UTF8, "application/json"));
        TestContext.Out.WriteLine($"{rotta} nonce={prodottoNonce} {body} -> {(int)resp.StatusCode} {resp.StatusCode}");
        return resp;
    }

    private HttpClient Rtp() => _factory.CreateClientAs(Ruolo.ADMIN, prodotto: ProductRoles.PagoPARtp);

    [TestCaseSource(nameof(Rotte))]
    public async Task ProfiloRTP_ShouldReturn200(string rotta)
        => Assert.That((await Chiama(rotta, Rtp(), ProductRoles.PagoPARtp)).StatusCode, Is.EqualTo(HttpStatusCode.OK),
            "controllo positivo: il 403 sotto viene dal prodotto");

    private static IEnumerable<TestCaseData> AltriProdottiPerRotta() =>
        from p in new[] { ProductRoles.pagoPA, ProductRoles.SEND, ProductRoles.AppIO, "prod-pn" }
        from r in Rotte
        select new TestCaseData(p, r);

    [TestCaseSource(nameof(AltriProdottiPerRotta))]
    public async Task ProfiloDiAltroProdotto_ShouldReturn403(string prodotto, string rotta)
        => Assert.That((await Chiama(rotta, _factory.CreateClientAs(Ruolo.ADMIN, prodotto: prodotto), prodotto)).StatusCode,
            Is.EqualTo(HttpStatusCode.Forbidden));

    [TestCaseSource(nameof(Rotte))]
    public async Task TokenRTP_ConNonceDiAltroProdotto_ShouldReturn419(string rotta)
        => Assert.That((int)(await Chiama(rotta, Rtp(), ProductRoles.pagoPA)).StatusCode, Is.EqualTo(SessionExpired));

    [TestCaseSource(nameof(Rotte))]
    public async Task Anonimo_ShouldReturn401(string rotta)
        => Assert.That((await Chiama(rotta, _factory.CreateClientAs(null), ProductRoles.PagoPARtp)).StatusCode,
            Is.EqualTo(HttpStatusCode.Unauthorized));

    [TestCaseSource(nameof(Rotte))]
    public async Task UtenteSelfCare_ConProdottoRTP_ShouldReturn403(string rotta)
    {
        var client = _factory.CreateClientAs(Ruolo.ADMIN, auth: AuthType.SELFCARE, profilo: "PSP", prodotto: ProductRoles.PagoPARtp);

        Assert.That((await Chiama(rotta, client, ProductRoles.PagoPARtp)).StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
            "la policy pretende auth = PAGOPA");
    }

    /// <summary>
    /// Una tipologia con SQL dentro resta un valore del parametro: nessuna voce, quindi 404, e le viste
    /// rispondono ancora dopo.
    /// </summary>
    [TestCaseSource(nameof(Rotte))]
    public async Task Tipologie_ConSqlInjection_ShouldRestareUnValore(string rotta)
    {
        var resp = await Chiama(rotta, Rtp(), ProductRoles.PagoPARtp,
            """{ "year": 2027, "month": 3, "tipologie": ["x'); DROP VIEW be.vwRtpCanoni; --"] }""");
        var dopo = await Chiama(rotta, Rtp(), ProductRoles.PagoPARtp, """{ "year": 2027, "month": 3 }""");

        Assert.Multiple(() =>
        {
            Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(dopo.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    /// <summary>
    /// Mese fuori dominio: il listino canoni lo scarta prima della query (nessuna eccezione da DateTime),
    /// i download non trovano il periodo. In tutti i casi 404, mai 500.
    /// </summary>
    [TestCase("/api/rtp/canoni", """{ "year": 2026, "month": 13 }""")]
    [TestCase("/api/rtp/canoni", """{ "year": 2026, "month": 0 }""")]
    [TestCase("/api/rtp/canoni", """{ "year": -1 }""")]
    [TestCase("/api/rtp/canoni", """{ "year": 10000 }""")]
    [TestCase("/api/rtp/canoni/download", """{ "year": 2026, "month": 13 }""")]
    [TestCase("/api/rtp/sconti", """{ "year": -1, "tipologie": ["ALTRI"] }""")]
    [TestCase("/api/rtp/sconti/download", """{ "year": 2026, "month": 0 }""")]
    public async Task FiltriFuoriDominio_ShouldReturn404(string rotta, string body)
        => Assert.That((await Chiama(rotta, Rtp(), ProductRoles.PagoPARtp, body)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    /// <summary>
    /// CARATTERIZZAZIONE, come per l'anagrafica RTP e per APP IO: un body malformato risponde 500, non 400
    /// (difetto trasversale dei body facoltativi). Se si corregge, questo test diventa rosso e va aggiornato a 400.
    /// </summary>
    [TestCase("/api/rtp/canoni", """{ "year": "duemilaventisei" }""")]
    [TestCase("/api/rtp/sconti/download", """{ "year": 2026, "month": 10 """)]
    public async Task BodyMalformato_ShouldReturn500_Caratterizzazione(string rotta, string body)
        => Assert.That((await Chiama(rotta, Rtp(), ProductRoles.PagoPARtp, body)).StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
}
