using MediatR;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Anagrafica contratti RTP (PF-1040): query MediatR -> handler -> persistence -> vista
/// [be].[vwRtpContracts] sul DB seedato (vista mock tests/Data/views/B0_vwRtpContracts.sql).
///
/// Seed: 9 contratti da ottobre 2026 a marzo 2027, una riga per contratto e mese dall'adesione in poi.
/// Ottobre 2026 = 7 contratti (RTP-ALT-03 aderisce a novembre, RTP-CR-02 a gennaio 2027); novembre e
/// dicembre = 8; da gennaio 2027 = 9. Totale 50 righe.
/// </summary>
[Category("RTP")]
public class RtpContrattiQueryIntegrationTests
{
    private IMediator _handler = null!;

    [SetUp]
    public void Setup()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        TestDb.SkipSeOggettoAssente(LocalTestDb.ConnectionString, "be.vwRtpContracts");
        _handler = ServiceProvider.GetRequiredService<IMediator>(LocalTestDb.ConnectionString);
    }

    private static AuthenticationInfo Auth() => new()
    {
        IdEnte = Guid.NewGuid().ToString(),
        Prodotto = ProductRoles.PagoPARtp,
        Ruolo = Ruolo.ADMIN
    };

    private Task<Infrastructure.Common.RTP.Contratti.Dto.RtpContrattiListDto> Ricerca(
        int? year = null, int? month = null, string[]? tipologie = null, string[]? contratti = null, int? page = null, int? size = null)
        => _handler.Send(new RtpContrattiQueryGetByRicerca(Auth())
        {
            Year = year, Month = month, Tipologie = tipologie, ContractIds = contratti, Page = page, Size = size
        });

    [Test]
    public async Task Anni_ShouldEssere_DalPiuRecente()
        => Assert.That(await _handler.Send(new RtpContrattiAnniQuery(Auth())), Is.EqualTo(new[] { 2027, 2026 }));

    [TestCase(2026, new[] { 10, 11, 12 })]
    [TestCase(2027, new[] { 1, 2, 3 })]
    [TestCase(2025, new int[0])]
    public async Task Mesi_ShouldEssere_QuelliDellAnno(int anno, int[] attesi)
        => Assert.That(await _handler.Send(new RtpContrattiMesiQuery(Auth()) { Year = anno }), Is.EqualTo(attesi));

    [Test]
    public async Task Mesi_SenzaAnno_ShouldUsare_LUltimoAnno()
        => Assert.That(await _handler.Send(new RtpContrattiMesiQuery(Auth())), Is.EqualTo(new[] { 1, 2, 3 }));

    [Test]
    public async Task Tipologie_ShouldEssere_NellOrdineDeiRequisiti_ConLaDescrizioneDellaVista()
    {
        var tipologie = (await _handler.Send(new RtpContrattiTipologieQuery(Auth()))).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(tipologie.Select(t => t.Codice), Is.EqualTo(new[] { "PSP_PAGOPA", "ALTRI", "CR" }));
            Assert.That(tipologie.Select(t => t.Descrizione),
                Is.EqualTo(new[] { "SPD PSP pagoPA", "SPD Altri", "SPC Consultazione Repository" }));
        });
    }

    [Test]
    public async Task Ricerca_Ottobre2026_ShouldRestituire_7Contratti_OrdinatiPerRagioneSociale()
    {
        var lista = await Ricerca(2026, 10);

        Assert.Multiple(() =>
        {
            Assert.That(lista.Count, Is.EqualTo(7));
            Assert.That(lista.Contratti!.Select(x => x.ContractId), Is.EqualTo(new[]
                { "RTP-PSP-01", "RTP-PSP-02", "RTP-PSP-04", "RTP-PSP-03", "RTP-ALT-01", "RTP-ALT-02", "RTP-CR-01" }));
            Assert.That(lista.Contratti!, Has.All.Matches<Infrastructure.Common.RTP.Contratti.Dto.RtpContrattoDto>(
                x => x.Year == 2026 && x.Month == 10), "la griglia mostra un solo mese");
        });
    }

    /// <summary>
    /// RTP-CR-02 aderisce a gennaio 2027: assente prima, presente da gennaio. RTP-ALT-03 da novembre 2026.
    /// </summary>
    [TestCase(2026, 10, 7)]
    [TestCase(2026, 11, 8)]
    [TestCase(2026, 12, 8)]
    [TestCase(2027, 1, 9)]
    [TestCase(2027, 3, 9)]
    public async Task Ricerca_ShouldSeguire_LaDataDiAdesione(int anno, int mese, int attesi)
    {
        var lista = await Ricerca(anno, mese);
        var contratti = lista.Contratti!.Select(x => x.ContractId).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lista.Count, Is.EqualTo(attesi));
            Assert.That(contratti.Contains("RTP-CR-02"), Is.EqualTo(anno == 2027));
            Assert.That(contratti.Contains("RTP-ALT-03"), Is.EqualTo(anno == 2027 || mese >= 11));
        });
    }

    [Test]
    public async Task Ricerca_SenzaPeriodo_ShouldUsare_LUltimoMeseDisponibile()
    {
        var lista = await Ricerca();

        Assert.Multiple(() =>
        {
            Assert.That(lista.Count, Is.EqualTo(9));
            Assert.That(lista.Contratti!.Select(x => (x.Year, x.Month)).Distinct(), Is.EqualTo(new[] { (2027, 3) }));
        });
    }

    [Test]
    public async Task Ricerca_SoloAnno_ShouldUsare_LUltimoMeseDellAnno()
    {
        var lista = await Ricerca(2026);

        Assert.That(lista.Contratti!.Select(x => x.Month).Distinct(), Is.EqualTo(new[] { 12 }));
    }

    [Test]
    public async Task Ricerca_ShouldMappare_TutteLeColonne()
    {
        var psp02 = (await Ricerca(2026, 10)).Contratti!.Single(x => x.ContractId == "RTP-PSP-02");
        var alfa = (await Ricerca(2026, 10)).Contratti!.Single(x => x.ContractId == "RTP-PSP-01");

        Assert.Multiple(() =>
        {
            Assert.That(psp02.InstitutionId, Is.EqualTo("ENTE-PSP-02"));
            Assert.That(psp02.Name, Is.EqualTo("Banca Beta S.p.A."));
            Assert.That(psp02.TaxCode, Is.EqualTo("00000000002"));
            Assert.That(psp02.TipologiaContratto, Is.EqualTo("PSP_PAGOPA"));
            Assert.That(psp02.TipologiaContrattoDescrizione, Is.EqualTo("SPD PSP pagoPA"));
            Assert.That(psp02.TspId, Is.EqualTo("TSP-01"));
            Assert.That(psp02.TspName, Is.EqualTo("TSP Kappa S.r.l."));
            Assert.That(psp02.DataAdesione, Is.EqualTo(new DateTime(2026, 10, 1)));
            Assert.That(alfa.TspId, Is.Null, "adesione diretta: nessun TSP");
            Assert.That(alfa.DataAdesione, Is.EqualTo(new DateTime(2026, 9, 15)));
        });
    }

    [Test]
    public async Task Ricerca_PerTipologia_ShouldFiltrare()
    {
        var lista = await Ricerca(2027, 1, tipologie: ["CR", "ALTRI"]);

        Assert.Multiple(() =>
        {
            Assert.That(lista.Count, Is.EqualTo(5));
            Assert.That(lista.Contratti!.Select(x => x.TipologiaContratto).Distinct(), Is.EquivalentTo(new[] { "CR", "ALTRI" }));
        });
    }

    [Test]
    public async Task Ricerca_PerContratto_ShouldFiltrare()
    {
        var lista = await Ricerca(2027, 1, contratti: ["RTP-CR-02", "RTP-PSP-03"]);

        Assert.That(lista.Contratti!.Select(x => x.ContractId), Is.EqualTo(new[] { "RTP-PSP-03", "RTP-CR-02" }));
    }

    [Test]
    public async Task Ricerca_Paginata_ShouldRestituire_LaPagina_ConIlConteggioTotale()
    {
        var pagina2 = await Ricerca(2026, 10, page: 2, size: 3);

        Assert.Multiple(() =>
        {
            Assert.That(pagina2.Count, Is.EqualTo(7), "il conteggio non dipende dalla paginazione");
            Assert.That(pagina2.Contratti!.Select(x => x.ContractId), Is.EqualTo(new[] { "RTP-PSP-03", "RTP-ALT-01", "RTP-ALT-02" }));
        });
    }

    [Test]
    public async Task Ricerca_PeriodoSenzaDati_ShouldRestituire_ListaVuota()
    {
        var lista = await Ricerca(2025, 1);

        Assert.Multiple(() =>
        {
            Assert.That(lista.Count, Is.Zero);
            Assert.That(lista.Contratti, Is.Empty);
        });
    }
}
