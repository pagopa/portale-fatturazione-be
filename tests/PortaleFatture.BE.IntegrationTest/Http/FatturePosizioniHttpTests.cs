using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using PortaleFatture.BE.Core.Auth;
using static PortaleFatture.BE.IntegrationTest.FatturePosizioniTestData;

namespace PortaleFatture.BE.IntegrationTest.Http;

/// <summary>
/// <c>POST /api/fatture</c>, ramo EMESSE: le <c>posizioni</c> arrivano al frontend con gli stessi nomi, valori
/// e ordine di quando erano un JSON annidato prodotto da SQL. Dal 26/11/2026 sono un terzo result set
/// ricomposto in C#: l'integration test ne verifica l'equivalenza sul DTO, qui si verifica il JSON vero
/// che esce dall'API (routing, binding, serializzazione).
///
/// Dati: <see cref="FatturePosizioniTestData"/>.
/// </summary>
[Category("Fatture")]
[NonParallelizable]
public class FatturePosizioniHttpTests
{
    private ApiTestFactory _factory = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        Inserisci(LocalTestDb.ConnectionString);
        _factory = new ApiTestFactory();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _factory?.Dispose();
        try { Pulisci(LocalTestDb.ConnectionString); } catch (SqlException) { /* container spento */ }
    }

    private async Task<Dictionary<long, JsonElement>> Fatture()
    {
        var client = _factory.CreateClientAs(Ruolo.ADMIN);
        var body = JsonSerializer.Serialize(new { cancellata = false, anno = Anno, mese = Mese });
        var resp = await client.PostAsync(_factory.WithNonce("/api/fatture"), new StringContent(body, Encoding.UTF8, "application/json"));
        var corpo = await resp.Content.ReadAsStringAsync();
        Assert.That(resp.StatusCode, Is.EqualTo(HttpStatusCode.OK), corpo);

        var mappa = new Dictionary<long, JsonElement>();
        using var doc = JsonDocument.Parse(corpo);
        Visita(doc.RootElement);
        return mappa;

        void Visita(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("idfattura", out var id) && id.TryGetInt64(out var v) && Tutte.Contains(v))
                    mappa[v] = e.Clone();
                foreach (var p in e.EnumerateObject()) Visita(p.Value);
            }
            else if (e.ValueKind == JsonValueKind.Array)
                foreach (var x in e.EnumerateArray()) Visita(x);
        }
    }

    [Test]
    public async Task Posizioni_ShouldArrivareConGliStessiNomiDiCampo()
    {
        var prima = (await Fatture())[Ordine].GetProperty("posizioni")[0];

        Assert.That(prima.EnumerateObject().Select(p => p.Name), Is.EquivalentTo(new[]
        {
            "numerolinea", "testo", "codiceMateriale", "quantita", "prezzoUnitario", "imponibile",
            "periodoRiferimento", "periodoFatturazione"
        }));
    }

    [Test]
    public async Task Posizioni_ShouldArrivareOrdinatePerNumeroLinea()
    {
        var posizioni = (await Fatture())[Ordine].GetProperty("posizioni");

        Assert.That(posizioni.EnumerateArray().Select(p => p.GetProperty("numerolinea").GetInt32()), Is.EqualTo(new[] { 1, 2, 3, 4 }));
    }

    [Test]
    public async Task Posizioni_Storni_ShouldArrivareConIlSegnoEIDecimaliDiPrima()
    {
        var posizioni = (await Fatture())[Storni].GetProperty("posizioni");

        Assert.That(posizioni.EnumerateArray().Select(p => p.GetProperty("imponibile").GetRawText()),
            Is.EqualTo(new[] { "-10.5", "-7.25", "3", "5.5" }));
    }

    [Test]
    public async Task Posizioni_Dizionario_ShouldArrivareConITestiEsatti()
    {
        var posizioni = (await Fatture())[Dizionario].GetProperty("posizioni");

        Assert.That(posizioni.EnumerateArray().Select(p => p.GetProperty("testo").GetString()), Is.EqualTo(TestiDizionario),
            "Il JSON verso il FE distingue maiuscole, spazio finale e accenti, e porta il testo lungo intero.");
    }

    [Test]
    public async Task Posizioni_FatturaSenzaRighe_ShouldArrivareNull()
    {
        var f = (await Fatture())[SenzaRighe];

        Assert.That(!f.TryGetProperty("posizioni", out var p) || p.ValueKind == JsonValueKind.Null, Is.True,
            "Senza righe le posizioni sono null, come con FOR JSON su un insieme vuoto.");
    }
}
