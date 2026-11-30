using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Extensions;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries;
using static PortaleFatture.BE.IntegrationTest.FatturePosizioniTestData;

namespace PortaleFatture.BE.IntegrationTest;

/// <summary>
/// Casi avversi per le posizioni di <c>POST api/fatture</c> (ramo EMESSE) come terzo result set.
///
/// <para>La query delle posizioni è un <b>superset</b>: filtra solo per periodo, tipologia, totale ed ente
/// pagoPA, non per contratto, stato di invio, posticipo o ente richiesto. Le righe di troppo vengono
/// scartate in C# perché non trovano la loro fattura. Qui si prova che nessun filtro della testata fa
/// finire righe sulla fattura sbagliata, e che le fatture escluse non lasciano righe in giro.</para>
///
/// Dati: <see cref="FatturePosizioniTestData"/>.
/// </summary>
[Category("Fatture")]
[NonParallelizable]
public class FatturePosizioniAdversarialIntegrationTests
{
    private IMediator _handler = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        TestDb.SkipIfUnavailable(LocalTestDb.ConnectionString);
        SqlMapper.AddTypeHandler(typeof(FattureListaDto), new JsonTypeHandler());
        Inserisci(LocalTestDb.ConnectionString);
        _handler = ServiceProvider.GetRequiredService<IMediator>(LocalTestDb.ConnectionString);
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        try { Pulisci(LocalTestDb.ConnectionString); } catch (SqlException) { /* container spento */ }
    }

    private async Task<Dictionary<long, TitoloFatturaDto>> Emesse(int mese = Mese, string[]? tipologia = null,
        int? inviata = null, string[]? idEnti = null, int? tipoContratto = null)
    {
        var auth = new AuthenticationInfo { IdEnte = Guid.NewGuid().ToString(), Prodotto = "prod-pn", Ruolo = Ruolo.ADMIN, IdTipoContratto = 1 };
        var res = await _handler.Send(new FattureQueryRicerca(auth)
        {
            Cancellata = false,
            Anno = Anno,
            Mese = mese,
            TipologiaFattura = tipologia,
            FatturaInviata = inviata,
            IdEnti = idEnti,
            FkIdTipoContratto = tipoContratto
        });
        return (res ?? new FattureListaDto())
            .Select(x => x.fattura!)
            .Where(f => Tutte.Contains(f.IdFattura))
            .ToDictionary(f => f.IdFattura);
    }

    private static IEnumerable<string?> Testi(Dictionary<long, TitoloFatturaDto> fatture)
        => fatture.Values.SelectMany(f => f.Posizioni ?? []).Select(p => p.Testo);

    /// <summary>
    /// Ogni fattura filtrata deve avere esattamente le posizioni che ha senza filtri: un filtro sulla testata
    /// non deve togliere, aggiungere o spostare righe.
    /// </summary>
    private async Task AssertStessePosizioniDelleNonFiltrate(Dictionary<long, TitoloFatturaDto> filtrate)
    {
        var tutte = await Emesse();
        Assert.Multiple(() =>
        {
            foreach (var (id, f) in filtrate)
                Assert.That(f.Posizioni.Serialize(), Is.EqualTo(tutte[id].Posizioni.Serialize()), $"Fattura {id}.");
        });
    }

    [Test]
    public async Task FiltroTipologia_ConDueValori_ShouldDareTutteLeFattureConLeProprieRighe()
    {
        var filtrate = await Emesse(tipologia: ["SECONDO SALDO", "ACCONTO"]);

        Assert.That(filtrate.Keys, Is.EquivalentTo(AtteseSenzaFiltri),
            "Il parametro lista @TipologiaFattura compare in due statement: Dapper deve espanderlo in entrambi.");
        await AssertStessePosizioniDelleNonFiltrate(filtrate);
    }

    [Test]
    public async Task FiltroTipologia_SenzaFatture_ShouldDareListaVuotaSenzaErrori()
        => Assert.That(await Emesse(tipologia: ["VAR. SEMESTRALE"]), Is.Empty);

    [Test]
    public async Task FiltroInviata_ShouldTenereSoloLaFatturaInviata_ConLaSuaRiga()
    {
        var filtrate = await Emesse(inviata: 1);

        Assert.That(filtrate.Keys, Is.EquivalentTo(new[] { Inviata }));
        Assert.That(Testi(filtrate), Is.EqualTo(new[] { "inviata" }),
            "Le righe delle fatture non inviate arrivano dalla query, ma non devono attaccarsi a nessuno.");
    }

    [Test]
    public async Task FiltroNonInviata_ShouldEscludereLaFatturaInviata()
    {
        var filtrate = await Emesse(inviata: 0);

        Assert.That(filtrate.Keys, Is.EquivalentTo(AtteseSenzaFiltri.Except([Inviata])));
        Assert.That(Testi(filtrate), Has.None.EqualTo("inviata"));
        await AssertStessePosizioniDelleNonFiltrate(filtrate);
    }

    [Test]
    public async Task FiltroEnte_ShouldTenereSoloLeFattureDellEnte()
    {
        var filtrate = await Emesse(idEnti: [Ente3]);

        Assert.That(filtrate.Keys, Is.EquivalentTo(new[] { Acconto }));
        Assert.That(Testi(filtrate), Is.EqualTo(new[] { "acconto uno", "acconto due" }));
    }

    [Test]
    public async Task FiltroTipoContratto_ShouldTenereSoloLeFattureDelContratto()
    {
        var filtrate = await Emesse(tipoContratto: 1);

        Assert.That(filtrate.Keys, Is.EquivalentTo(new[] { Acconto }), "Solo l'ente 3 ha il tipo contratto 1.");
        await AssertStessePosizioniDelleNonFiltrate(filtrate);
    }

    [Test]
    public async Task FatturaATotaleZero_ShouldNonComparire_ELeSueRigheNonFinireAltrove()
    {
        var emesse = await Emesse();

        Assert.Multiple(() =>
        {
            Assert.That(emesse.Keys, Has.No.Member(TotaleZero));
            Assert.That(Testi(emesse), Has.None.EqualTo("totale zero"));
        });
    }

    [Test]
    public async Task RigheDiUnAltroPeriodo_ShouldNonComparire()
        => Assert.That(Testi(await Emesse()), Has.None.EqualTo("altro periodo"));

    [Test]
    public async Task PeriodoPrecedente_ShouldDareLaSuaFatturaConLaSolaSuaRiga()
    {
        var emesse = await Emesse(mese: Mese - 1);

        Assert.That(emesse.Keys, Is.EquivalentTo(new[] { AltroPeriodo }));
        Assert.That(Testi(emesse), Is.EqualTo(new[] { "altro periodo" }));
    }

    [Test]
    public async Task RichiesteRipetute_ShouldDareLaStessaRisposta()
    {
        var prima = (await Emesse()).OrderBy(x => x.Key).Select(x => x.Value).Serialize();
        var seconda = (await Emesse()).OrderBy(x => x.Key).Select(x => x.Value).Serialize();

        Assert.That(seconda, Is.EqualTo(prima), "Niente ordine che dipende dal piano: due chiamate uguali danno lo stesso JSON.");
    }
}
