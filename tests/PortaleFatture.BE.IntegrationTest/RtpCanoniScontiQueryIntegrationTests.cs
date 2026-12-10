using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Pagine "Canoni" e "Scontistiche" RTP (PF-1040): query MediatR -> handler -> persistence -> viste mock
/// del DB seedato (tests/Data/views/B1-B4).
///
/// Seed: listino canoni 11 voci (8 fasce PSP pagoPA, fisso e fee Altri, fisso CR), valide dal 01/01/2026;
/// listino sconti 9 voci (adesione PSP pagoPA e Altri 2027 al 50%, 7 fasce TSP); canoni applicati 50 righe
/// (una per contratto e mese, come vwRtpContracts); sconti applicati 27 righe (12 PSP pagoPA e 9 Altri,
/// solo nel 2027; 6 TSP, una per mese: TSP-01 aggrega 3 SP a ottobre 2026, quindi 5%, e 4 da novembre, 7%).
/// </summary>
[Category("RTP")]
public class RtpCanoniScontiQueryIntegrationTests
{
    private IMediator _handler = null!;

    [SetUp]
    public void Setup()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        foreach (var vista in new[] { "be.vwRtpCanoni", "be.vwRtpSconti", "be.vwRtpCanoniApplicati", "be.vwRtpScontiApplicati" })
            TestDb.SkipSeOggettoAssente(LocalTestDb.ConnectionString, vista);
        _handler = ServiceProvider.GetRequiredService<IMediator>(LocalTestDb.ConnectionString);
    }

    private static AuthenticationInfo Auth() => new()
    {
        IdEnte = Guid.NewGuid().ToString(),
        Prodotto = ProductRoles.PagoPARtp,
        Ruolo = Ruolo.ADMIN
    };

    private async Task<List<RtpCanoneDto>> Canoni(int? year = null, int? month = null, string[]? tipologie = null)
        => [.. await _handler.Send(new RtpCanoniQuery(Auth()) { Year = year, Month = month, Tipologie = tipologie })];

    private async Task<List<RtpCanoneApplicatoDto>> CanoniApplicati(int? year = null, int? month = null, string[]? tipologie = null)
        => [.. await _handler.Send(new RtpCanoniApplicatiQuery(Auth()) { Year = year, Month = month, Tipologie = tipologie })];

    private async Task<List<RtpScontoDto>> Sconti(int? year = null, string[]? tipologie = null)
        => [.. await _handler.Send(new RtpScontiQuery(Auth()) { Year = year, Tipologie = tipologie })];

    private async Task<List<RtpScontoApplicatoDto>> ScontiApplicati(int? year = null, int? month = null, string[]? tipologie = null)
        => [.. await _handler.Send(new RtpScontiApplicatiQuery(Auth()) { Year = year, Month = month, Tipologie = tipologie })];

    // --- listino canoni ---

    [Test]
    public async Task Canoni_SenzaFiltri_ShouldRestituire_IlListinoCompleto_NellOrdineDeiRequisiti()
    {
        var canoni = await Canoni();

        Assert.Multiple(() =>
        {
            Assert.That(canoni, Has.Count.EqualTo(11));
            Assert.That(canoni.Select(c => c.TipologiaContratto).Distinct(), Is.EqualTo(new[] { "PSP_PAGOPA", "ALTRI", "CR" }));
            Assert.That(canoni.Take(8).Select(c => c.Importo), Is.EqualTo(new decimal?[] { 500, 1000, 2000, 3000, 4000, 5000, 6200, 7500 }),
                "fasce PSP pagoPA in ordine crescente");
            Assert.That(canoni.Skip(8).Select(c => (c.TipologiaContratto, c.Componente)), Is.EqualTo(new[]
                { ("ALTRI", "FISSO"), ("ALTRI", "FEE"), ("CR", "FISSO") }));
        });
    }

    [Test]
    public async Task Canoni_ShouldRestituire_TutteLeColonne_ComeNellaVista()
    {
        var fee = (await Canoni(tipologie: ["ALTRI"])).Single(c => c.Componente == "FEE");

        Assert.Multiple(() =>
        {
            Assert.That(fee.Descrizione, Is.EqualTo("Fee per RTP oltre le 100.000 RTP gestite"));
            Assert.That((fee.TrxDa, fee.TrxA), Is.EqualTo(((long?)100001, (long?)null)));
            Assert.That(fee.Importo, Is.EqualTo(0.005m), "nessun arrotondamento");
            Assert.That(fee.Unita, Is.EqualTo("RTP"));
            Assert.That(fee.DataInizioValidita, Is.EqualTo(new DateTime(2026, 1, 1)));
            Assert.That(fee.DataFineValidita, Is.Null);
        });
    }

    [TestCase(2026, 10, 11)]
    [TestCase(2026, null, 11)]
    [TestCase(2027, 3, 11)]
    [TestCase(2025, 12, 0)]
    [TestCase(2025, null, 0)]
    public async Task Canoni_Periodo_ShouldTenere_LeVociValide(int anno, int? mese, int attese)
        => Assert.That(await Canoni(anno, mese), Has.Count.EqualTo(attese), "il listino mock vale dal 01/01/2026");

    [TestCase(2026, 13)]
    [TestCase(2026, 0)]
    [TestCase(-1, null)]
    public async Task Canoni_PeriodoFuoriDominio_ShouldDare_ListinoVuoto(int anno, int? mese)
        => Assert.That(await Canoni(anno, mese), Is.Empty);

    [Test]
    public async Task Canoni_FiltroTipologie_ShouldTenere_SoloQuelle()
        => Assert.That((await Canoni(tipologie: ["CR", "ALTRI"])).Select(c => c.TipologiaContratto),
            Is.EqualTo(new[] { "ALTRI", "ALTRI", "CR" }));

    // --- canoni applicati ---

    [Test]
    public async Task CanoniApplicati_Ottobre2026_ShouldAvere_7Contratti_EGliImportiDellaVista()
    {
        var righe = await CanoniApplicati(2026, 10);
        var alt02 = righe.Single(r => r.ContractId == "RTP-ALT-02");
        var psp01 = righe.Single(r => r.ContractId == "RTP-PSP-01");

        Assert.Multiple(() =>
        {
            Assert.That(righe, Has.Count.EqualTo(7));
            Assert.That(righe.GroupBy(r => r.TipologiaContratto).ToDictionary(g => g.Key!, g => g.Sum(r => r.Totale)),
                Is.EqualTo(new Dictionary<string, decimal?> { ["PSP_PAGOPA"] = 13000m, ["ALTRI"] = 6250m, ["CR"] = 3000m }));
            Assert.That((alt02.Canone, alt02.NumRtp, alt02.NumRtpOltreSoglia, alt02.Fee, alt02.Totale),
                Is.EqualTo(((decimal?)3000m, (long?)150000, (long?)50000, (decimal?)250m, (decimal?)3250m)));
            Assert.That((psp01.TrxAnnoPrecedente, psp01.Fascia, psp01.Canone),
                Is.EqualTo(((long?)35000000, "Canone mensile fascia 8", (decimal?)7500m)));
            Assert.That(psp01.Name, Is.EqualTo("Banca Alfa S.p.A."));
            Assert.That(psp01.TipologiaContrattoDescrizione, Is.EqualTo("SPD PSP pagoPA"));
        });
    }

    [Test]
    public async Task CanoniApplicati_ShouldEssere_OrdinatiPerRagioneSociale_ComeLAnagrafica()
        => Assert.That((await CanoniApplicati(2026, 10)).Select(r => r.ContractId), Is.EqualTo(new[]
            { "RTP-PSP-01", "RTP-PSP-02", "RTP-PSP-04", "RTP-PSP-03", "RTP-ALT-01", "RTP-ALT-02", "RTP-CR-01" }));

    [Test]
    public async Task CanoniApplicati_SenzaPeriodo_ShouldUsare_LUltimoMese()
    {
        var righe = await CanoniApplicati();

        Assert.Multiple(() =>
        {
            Assert.That(righe, Has.Count.EqualTo(9));
            Assert.That(righe.Select(r => (r.Year, r.Month)).Distinct(), Is.EqualTo(new[] { (2027, 3) }));
        });
    }

    [Test]
    public async Task CanoniApplicati_SoloAnno_ShouldUsare_LUltimoMeseDellAnno()
        => Assert.That((await CanoniApplicati(2026)).Select(r => r.Month).Distinct(), Is.EqualTo(new[] { 12 }));

    [Test]
    public async Task CanoniApplicati_FiltroTipologia_EPeriodoVuoto()
    {
        Assert.Multiple(async () =>
        {
            Assert.That((await CanoniApplicati(2027, 1, ["CR"])).Select(r => r.ContractId),
                Is.EquivalentTo(new[] { "RTP-CR-01", "RTP-CR-02" }));
            Assert.That(await CanoniApplicati(2025, 1), Is.Empty);
        });
    }

    // --- listino sconti ---

    [Test]
    public async Task Sconti_SenzaFiltri_ShouldRestituire_IlListinoCompleto_NellOrdineDeiRequisiti()
    {
        var sconti = await Sconti();
        var tsp = sconti.Where(s => s.TipologiaSconto == "TSP").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(sconti, Has.Count.EqualTo(9));
            Assert.That(sconti.Select(s => s.TipologiaSconto).Distinct(), Is.EqualTo(new[] { "PSP_PAGOPA", "ALTRI", "TSP" }));
            Assert.That(tsp.Select(s => s.SpAggregatiDa), Is.EqualTo(new int?[] { 2, 3, 4, 5, 6, 11, 16 }));
            Assert.That(tsp.Select(s => s.Percentuale), Is.EqualTo(new decimal?[] { 3, 5, 7, 10, 15, 20, 20 }));
            Assert.That(tsp.Last().SpAggregatiA, Is.Null, "la fascia da 16 SP è aperta");
            Assert.That(sconti[0].Anno, Is.EqualTo(2027));
            Assert.That(sconti[0].Percentuale, Is.EqualTo(50m));
        });
    }

    /// <summary>
    /// L'anno filtra solo gli sconti di adesione (2027 nei requisiti): le fasce TSP restano sempre.
    /// </summary>
    [TestCase(2026, 7)]
    [TestCase(2027, 9)]
    public async Task Sconti_Anno_ShouldFiltrare_SoloLAdesione(int anno, int attese)
        => Assert.That(await Sconti(anno), Has.Count.EqualTo(attese));

    [Test]
    public async Task Sconti_FiltroTipologie()
    {
        Assert.Multiple(async () =>
        {
            Assert.That(await Sconti(tipologie: ["TSP"]), Has.Count.EqualTo(7));
            Assert.That(await Sconti(2026, ["ALTRI"]), Is.Empty, "nel 2026 non c'è sconto di adesione");
            Assert.That(await Sconti(tipologie: ["CR"]), Is.Empty, "il CR non ha sconti");
        });
    }

    // --- sconti applicati ---

    [Test]
    public async Task ScontiApplicati_Ottobre2026_ShouldAvere_SoloIlTSP_Al5Percento()
    {
        var righe = await ScontiApplicati(2026, 10);
        var tsp = righe.Single();

        Assert.Multiple(() =>
        {
            Assert.That(tsp.TipologiaSconto, Is.EqualTo("TSP"));
            Assert.That((tsp.TspId, tsp.Name, tsp.ContractId), Is.EqualTo(("TSP-01", "TSP Kappa S.r.l.", (string?)null)));
            Assert.That((tsp.SpAggregati, tsp.Imponibile, tsp.Percentuale, tsp.ImportoSconto),
                Is.EqualTo(((int?)3, (decimal?)5500m, (decimal?)5m, (decimal?)275m)));
        });
    }

    [Test]
    public async Task ScontiApplicati_Novembre2026_TSP_ShouldSalire_Al7Percento()
    {
        var tsp = (await ScontiApplicati(2026, 11, ["TSP"])).Single();

        Assert.That((tsp.SpAggregati, tsp.Percentuale, tsp.ImportoSconto), Is.EqualTo(((int?)4, (decimal?)7m, (decimal?)595m)));
    }

    [Test]
    public async Task ScontiApplicati_SenzaPeriodo_ShouldUsare_LUltimoMese_ConLAdesione2027()
    {
        var righe = await ScontiApplicati();

        Assert.Multiple(() =>
        {
            Assert.That(righe.Select(r => (r.Year, r.Month)).Distinct(), Is.EqualTo(new[] { (2027, 3) }));
            Assert.That(righe.GroupBy(r => r.TipologiaSconto).ToDictionary(g => g.Key!, g => g.Count()),
                Is.EqualTo(new Dictionary<string, int> { ["PSP_PAGOPA"] = 4, ["ALTRI"] = 3, ["TSP"] = 1 }));
            Assert.That(righe.Where(r => r.TipologiaSconto != "TSP"), Has.All.Matches<RtpScontoApplicatoDto>(
                r => r.Percentuale == 50m && r.ContractId != null && r.SpAggregati == null));
        });
    }

    /// <summary>
    /// BE-RTP-17 del testbook: a gennaio 2027 adesione al 50% (Altri 1.500 su 3.000), TSP al 7% su
    /// 4.250 (canoni già scontati dall'adesione), sconto 297,50.
    /// </summary>
    [Test]
    public async Task ScontiApplicati_Gennaio2027_ShouldAvere_GliImportiDellaVista()
    {
        var righe = await ScontiApplicati(2027, 1);
        var tsp = righe.Single(r => r.TipologiaSconto == "TSP");

        Assert.Multiple(() =>
        {
            Assert.That(righe.Where(r => r.TipologiaSconto == "ALTRI").Select(r => r.ImportoSconto),
                Is.EqualTo(new decimal?[] { 1500m, 1500m, 1500m }));
            Assert.That(righe.Count(r => r.TipologiaSconto == "PSP_PAGOPA"), Is.EqualTo(4));
            Assert.That((tsp.Imponibile, tsp.ImportoSconto), Is.EqualTo(((decimal?)4250m, (decimal?)297.50m)));
        });
    }

    [Test]
    public async Task ScontiApplicati_TotaleSeed_ShouldEssere_27Righe()
    {
        var totale = 0;
        foreach (var (anno, mese) in new[] { (2026, 10), (2026, 11), (2026, 12), (2027, 1), (2027, 2), (2027, 3) })
            totale += (await ScontiApplicati(anno, mese)).Count;

        Assert.That(totale, Is.EqualTo(27));
    }
}
