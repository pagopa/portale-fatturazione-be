using System.Net;
using System.Text;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;

namespace PortaleFatture.BE.IntegrationTest.Http;

/// <summary>
/// Accesso alle rotte api/rtp/contracts* (PF-1040, D9): solo il profilo RTP. Token e nonce di un altro
/// prodotto, anche coerenti fra loro, prendono 403 da PagoPARtpPolicy; un nonce di prodotto diverso dal
/// token prende 419 dal NonceMultiTabsMiddleware; anonimo 401; utente SelfCare 403. Più gli input ostili
/// che non arrivano dal portale.
/// </summary>
[Category("RTP")]
public class RtpContrattiAdversarialHttpTests
{
    private const int SessionExpired = 419;
    private const string Base = "/api/rtp/contracts";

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

    private static readonly string[] Rotte = ["years", "months", "tipologie", "", "download"];

    private async Task<HttpResponseMessage> Chiama(string rotta, HttpClient client, string prodottoNonce, string body = """{ "year": 2026, "month": 10 }""")
    {
        var url = rotta == "" ? Base : $"{Base}/{rotta}";
        var conNonce = _factory.WithNonce(url, prodotto: prodottoNonce) + (rotta == "" ? "&page=1&pageSize=10" : "");
        var resp = rotta is "years" or "tipologie"
            ? await client.GetAsync(conNonce)
            : await client.PostAsync(conNonce, new StringContent(body, Encoding.UTF8, "application/json"));
        TestContext.Out.WriteLine($"{url} nonce={prodottoNonce} -> {(int)resp.StatusCode} {resp.StatusCode}");
        return resp;
    }

    [TestCaseSource(nameof(Rotte))]
    public async Task ProfiloRTP_ShouldReturn200(string rotta)
    {
        var resp = await Chiama(rotta, _factory.CreateClientAs(Ruolo.ADMIN, prodotto: ProductRoles.PagoPARtp), ProductRoles.PagoPARtp);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK), "controllo positivo: il 403 sotto viene dal prodotto");
    }

    private static IEnumerable<TestCaseData> AltriProdottiPerRotta() =>
        from p in new[] { ProductRoles.pagoPA, ProductRoles.SEND, ProductRoles.AppIO, "prod-pn" }
        from r in Rotte
        select new TestCaseData(p, r);

    /// <summary>
    /// Token e nonce dello stesso prodotto non RTP superano il nonce ma non la policy: 403 (D9). È la
    /// differenza rispetto ad APP IO, le cui rotte restano aperte a qualunque profilo admin.
    /// </summary>
    [TestCaseSource(nameof(AltriProdottiPerRotta))]
    public async Task ProfiloDiAltroProdotto_ShouldReturn403(string prodotto, string rotta)
    {
        var resp = await Chiama(rotta, _factory.CreateClientAs(Ruolo.ADMIN, prodotto: prodotto), prodotto);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [TestCase(ProductRoles.pagoPA)]
    [TestCase(ProductRoles.AppIO)]
    public async Task TokenRTP_ConNonceDiAltroProdotto_ShouldReturn419(string prodottoNonce)
    {
        var resp = await Chiama("", _factory.CreateClientAs(Ruolo.ADMIN, prodotto: ProductRoles.PagoPARtp), prodottoNonce);

        Assert.That((int)resp.StatusCode, Is.EqualTo(SessionExpired));
    }

    [TestCaseSource(nameof(Rotte))]
    public async Task Anonimo_ShouldReturn401(string rotta)
    {
        var resp = await Chiama(rotta, _factory.CreateClientAs(null), ProductRoles.PagoPARtp);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task UtenteSelfCare_ConProdottoRTP_ShouldReturn403()
    {
        var client = _factory.CreateClientAs(Ruolo.ADMIN, auth: AuthType.SELFCARE, profilo: "PSP", prodotto: ProductRoles.PagoPARtp);

        var resp = await Chiama("", client, ProductRoles.PagoPARtp);

        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "la policy pretende auth = PAGOPA");
    }

    // --- input ostili ---

    private Task<HttpResponseMessage> PostRtp(string rotta, string body, string query = "")
        => _factory.CreateClientAs(Ruolo.ADMIN, prodotto: ProductRoles.PagoPARtp).PostAsync(
            _factory.WithNonce(rotta, prodotto: ProductRoles.PagoPARtp) + query,
            new StringContent(body, Encoding.UTF8, "application/json"));

    /// <summary>
    /// Un contractId con SQL dentro resta un valore del parametro: nessun contratto, quindi 404, e la vista
    /// risponde ancora dopo.
    /// </summary>
    [Test]
    public async Task ContractIds_ConSqlInjection_ShouldRestareUnValore()
    {
        var resp = await PostRtp(Base, """{ "year": 2026, "month": 10, "contractIds": ["x'); DROP VIEW be.vwRtpContracts; --"] }""", "&page=1&pageSize=10");
        var dopo = await PostRtp(Base, """{ "year": 2026, "month": 10 }""", "&page=1&pageSize=10");

        Assert.Multiple(() =>
        {
            Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(dopo.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        });
    }

    [TestCase("""{ "year": 2026, "month": 13 }""")]
    [TestCase("""{ "year": 2026, "month": 0 }""")]
    [TestCase("""{ "year": -1 }""")]
    [TestCase("""{ "tipologie": ["SCONOSCIUTA"] }""")]
    public async Task FiltriFuoriDominio_ShouldReturn404(string body)
        => Assert.That((await PostRtp(Base, body, "&page=1&pageSize=10")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

    /// <summary>
    /// CARATTERIZZAZIONE, come in APP IO (AppIoContrattiAdversarialHttpTests): un body JSON malformato o con
    /// un tipo sbagliato risponde 500, non 400, perché l'eccezione del binding non è tradotta. Difetto
    /// trasversale dei body facoltativi (EmptyBodyBehavior.Allow), non specifico di RTP: se si corregge,
    /// questo test diventa rosso e va aggiornato a 400.
    /// </summary>
    [TestCase("""{ "year": "duemilaventisei" }""")]
    [TestCase("""{ "year": 2026, "month": 10 """)]
    public async Task BodyMalformato_ShouldReturn500_Caratterizzazione(string body)
        => Assert.That((await PostRtp(Base, body, "&page=1&pageSize=10")).StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
}
