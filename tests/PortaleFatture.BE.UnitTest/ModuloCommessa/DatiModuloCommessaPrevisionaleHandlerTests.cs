using System.Data;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using PortaleFatture.BE.Core.Entities.SEND.DatiModuloCommesse.Dto;
using PortaleFatture.BE.Core.Entities.SEND.Tipologie;
using PortaleFatture.BE.Core.Exceptions;
using PortaleFatture.BE.Core.Resources;
using PortaleFatture.BE.Infrastructure.Common.Persistence;
using PortaleFatture.BE.Infrastructure.Common.Persistence.Schemas;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiModuloCommesse.Queries;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiModuloCommesse.Queries.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.DatiModuloCommesse.QueryHandlers;
using PortaleFatture.BE.Infrastructure.Common.SEND.Scadenziari;
using PortaleFatture.BE.Infrastructure.Common.SEND.Tipologie.Queries.Persistence;
using PortaleFatture.BE.UnitTest.Common;

namespace PortaleFatture.BE.UnitTest.ModuloCommessa;

/// <summary>
/// <c>DatiModuloCommessaPrevisionaleQueryByAnnoHandler</c> senza database: un contesto finto restituisce le
/// righe della query previsionale e <b>conta le query dei valori per regione</b>.
///
/// È il presidio del difetto del 01/12/2026: l'handler eseguiva la query delle regioni una volta per
/// <b>riga</b> (mese × tipo spedizione, quindi tre volte per mese) e per ogni chiamante, anche per
/// <c>obbligatori/verifica</c> che le regioni non le usa. Con il DB di produzione sotto carico quelle query
/// erano la prima voce di CPU. Regole che questi test fissano:
/// <list type="bullet">
/// <item>una query regioni <b>per mese</b>, mai per riga;</item>
/// <item><c>RecuperaRegioni = false</c> (verifica): nessuna query regioni;</item>
/// <item><c>RegioniSoloObbligatori = true</c> (lista obbligatori): solo per i mesi obbligatori;</item>
/// <item>default: regioni per tutti i mesi, come prima.</item>
/// </list>
/// Se un test sul numero di query diventa rosso, qualcuno ha rimesso la lettura dentro il ciclo delle righe.
/// </summary>
[Category("ModuloCommessa")]
public class DatiModuloCommessaPrevisionaleHandlerTests
{
    private const string Ente = "11111111-1111-1111-1111-111111111111";

    private sealed class ContestoFinto(Scenario scenario) : IDbContext
    {
        public string GetSchema() => "pfw";

        public Task<T> Query<T>(IQuery<T> query, CancellationToken ct = default)
        {
            object risultato = query switch
            {
                DatiModuloCommessaPrevisionaleQueryGetByAnnoPersistence
                    => Task.FromResult<IEnumerable<ModuloCommessaPrevisionaleByAnnoDto>?>(scenario.Righe),
                SpedizioneQueryGetAllPersistence
                    => Task.FromResult<IEnumerable<CategoriaSpedizione>?>(scenario.Categorie),
                DatiValoriRegioneModuloCommessaQueryGetPersistence q
                    => Task.FromResult<IEnumerable<ValoriRegioneDto>?>(scenario.Regioni(q)),
                _ => throw new NotSupportedException($"Query non prevista dal test: {query.GetType().Name}")
            };
            return (Task<T>)risultato;
        }

        public Task<int> Execute(ICommand command, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<T> Execute<T>(ICommand<T> command, CancellationToken ct = default) => throw new NotSupportedException();
        public void Commit() { }
        public void Rollback() { }
        public void Dispose() { }
    }

    private sealed class Scenario : IFattureDbContextFactory
    {
        public List<ModuloCommessaPrevisionaleByAnnoDto>? Righe { get; set; } = [];
        public List<CategoriaSpedizione>? Categorie { get; set; } = [new CategoriaSpedizione { Id = 1 }];
        public List<(string? Ente, int Anno, int Mese)> RegioniChieste { get; } = [];
        public int ContestiAperti { get; private set; }
        /// <summary>Mesi che hanno una distribuzione regionale: gli altri restituiscono un elenco vuoto.</summary>
        public HashSet<(int Anno, int Mese)> MesiConRegioni { get; } = [];

        public IEnumerable<ValoriRegioneDto> Regioni(DatiValoriRegioneModuloCommessaQueryGetPersistence q)
        {
            RegioniChieste.Add((q.IdEnte, q.Anno, q.Mese));
            return MesiConRegioni.Contains((q.Anno, q.Mese))
                ? [new ValoriRegioneDto { Regione = "Lazio", IstatRegione = "12", Anno = q.Anno, Mese = q.Mese, AR = q.Mese }]
                : [];
        }

        public Task<IDbContext> Create(bool transactional = false, IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
            CancellationToken cancellationToken = default)
        {
            ContestiAperti++;
            return Task.FromResult<IDbContext>(new ContestoFinto(this));
        }
    }

    private static ModuloCommessaPrevisionaleByAnnoDto Riga(int anno, int mese, int tipoSpedizione, string source = "facoltativo",
        int? nazionali = null, int? internazionali = null, decimal? valoreNaz = null, decimal? valoreInt = null) => new()
        {
            AnnoValidita = anno,
            MeseValidita = mese,
            FkIdTipoSpedizione = tipoSpedizione,
            Source = source,
            FkIdEnte = Ente,
            NumeroNotificheNazionali = nazionali,
            NumeroNotificheInternazionali = internazionali,
            ValoreNazionali = valoreNaz,
            ValoreInternazionali = valoreInt,
        };

    /// <summary>Un mese come lo restituisce la query: tre righe, una per tipo spedizione.</summary>
    private static IEnumerable<ModuloCommessaPrevisionaleByAnnoDto> Mese(int anno, int mese, string source)
        => [Riga(anno, mese, 1, source), Riga(anno, mese, 2, source), Riga(anno, mese, 3, source)];

    private static async Task<List<ModuloCommessaPrevisionaleTotaleDto>?> Esegui(Scenario scenario,
        Action<DatiModuloCommessaPrevisionaleQueryGetByAnno>? configura = null)
    {
        var handler = new DatiModuloCommessaPrevisionaleQueryByAnnoHandler(
            scenario,
            Mock.Of<IStringLocalizer<Localization>>(),
            Mock.Of<IScadenziarioService>(),
            NullLogger<DatiModuloCommessaPrevisionaleQueryByAnnoHandler>.Instance);
        var query = new DatiModuloCommessaPrevisionaleQueryGetByAnno(TestExtensions.GetAuthInfo(Ente, "prod-pn"));
        configura?.Invoke(query);
        return (await handler.Handle(query, CancellationToken.None))?.ToList();
    }

    private static Scenario TreMesi()
    {
        var s = new Scenario();
        s.Righe!.AddRange(Mese(2027, 3, "archiviato"));
        s.Righe.AddRange(Mese(2027, 4, "obbligatorio"));
        s.Righe.AddRange(Mese(2027, 5, "facoltativo"));
        s.MesiConRegioni.UnionWith([(2027, 3), (2027, 4), (2027, 5)]);
        return s;
    }

    // --- numero di query regioni ------------------------------------------------------------------

    [Test]
    public async Task Default_ShouldLeggereLeRegioniUnaVoltaPerMeseNonPerRiga()
    {
        var s = TreMesi();

        await Esegui(s);

        Assert.That(s.RegioniChieste, Is.EqualTo(new[] { (Ente, 2027, 3), (Ente, 2027, 4), (Ente, 2027, 5) }),
            "Nove righe, tre mesi: tre query regioni, una per mese.");
    }

    [Test]
    public async Task RecuperaRegioniFalse_ShouldNonLeggereLeRegioni()
    {
        var s = TreMesi();

        var mesi = await Esegui(s, q => q.RecuperaRegioni = false);

        Assert.That(s.RegioniChieste, Is.Empty);
        Assert.That(mesi!.All(m => m.ValoriRegione is null), Is.True);
        Assert.That(mesi, Has.Count.EqualTo(3), "I mesi restano tutti: cambia solo il dettaglio regionale.");
    }

    [Test]
    public async Task RegioniSoloObbligatori_ShouldLeggereLeRegioniSoloDeiMesiObbligatori()
    {
        var s = TreMesi();

        var mesi = await Esegui(s, q => q.RegioniSoloObbligatori = true);

        Assert.That(s.RegioniChieste, Is.EqualTo(new[] { (Ente, 2027, 4) }));
        Assert.That(mesi!.Single(m => m.MeseValidita == 4).ValoriRegione, Has.Count.EqualTo(1));
        Assert.That(mesi.Where(m => m.MeseValidita != 4).All(m => m.ValoriRegione is null), Is.True);
        Assert.That(mesi, Has.Count.EqualTo(3), "Il filtro riguarda le regioni, non i mesi restituiti.");
    }

    /// <summary>"Obbligatorio" si riconosce come fanno le rotte: contiene "obbliga", senza badare alle maiuscole.</summary>
    [TestCase("obbligatorio")]
    [TestCase("OBBLIGATORIO")]
    [TestCase("Obbligatorio ")]
    public async Task RegioniSoloObbligatori_ShouldRiconoscereIlSourceSenzaBadareAlleMaiuscole(string source)
    {
        var s = new Scenario();
        s.Righe!.AddRange(Mese(2027, 4, source));

        await Esegui(s, q => q.RegioniSoloObbligatori = true);

        Assert.That(s.RegioniChieste, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task RecuperaRegioniFalse_ShouldPrevalereSuRegioniSoloObbligatori()
    {
        var s = TreMesi();

        await Esegui(s, q => { q.RecuperaRegioni = false; q.RegioniSoloObbligatori = true; });

        Assert.That(s.RegioniChieste, Is.Empty);
    }

    /// <summary>Le query regioni condividono una connessione: non se ne apre una per mese.</summary>
    [Test]
    public async Task Default_ShouldNonAprireUnContestoPerMese()
    {
        var s = TreMesi();
        for (var mese = 6; mese <= 12; mese++)
        {
            s.Righe!.AddRange(Mese(2027, mese, "facoltativo"));
        }

        await Esegui(s);

        Assert.That(s.RegioniChieste, Has.Count.EqualTo(10));
        Assert.That(s.ContestiAperti, Is.LessThanOrEqualTo(2), "Uno per la previsionale, uno per tutte le regioni.");
    }

    [Test]
    public async Task NessunaRiga_ShouldRestituireNullSenzaLeggereLeRegioni()
    {
        var s = new Scenario { Righe = [] };

        var mesi = await Esegui(s);

        Assert.That(mesi, Is.Null);
        Assert.That(s.RegioniChieste, Is.Empty);
    }

    // --- regioni assegnate al mese giusto ---------------------------------------------------------

    [Test]
    public async Task Default_ShouldAssegnareAOgniMeseLeProprieRegioni()
    {
        var s = TreMesi();

        var mesi = await Esegui(s);

        foreach (var mese in mesi!)
        {
            Assert.That(mese.ValoriRegione, Has.Count.EqualTo(1));
            Assert.That((mese.ValoriRegione![0].Anno, mese.ValoriRegione[0].Mese), Is.EqualTo((mese.AnnoValidita, mese.MeseValidita)));
        }
    }

    /// <summary>Un mese senza distribuzione resta con <c>ValoriRegione</c> a null, non con una lista vuota.</summary>
    [Test]
    public async Task MeseSenzaRegioni_ShouldLasciareValoriRegioneNull()
    {
        var s = TreMesi();
        s.MesiConRegioni.Remove((2027, 5));

        var mesi = await Esegui(s);

        Assert.That(mesi!.Single(m => m.MeseValidita == 5).ValoriRegione, Is.Null);
        Assert.That(mesi.Single(m => m.MeseValidita == 4).ValoriRegione, Is.Not.Null);
    }

    /// <summary>Stesso mese in due anni diversi: sono due mesi distinti, ciascuno con la sua query.</summary>
    [Test]
    public async Task StessoMeseInDueAnni_ShouldEssereDueMesiDistinti()
    {
        var s = new Scenario();
        s.Righe!.AddRange(Mese(2026, 12, "archiviato"));
        s.Righe.AddRange(Mese(2027, 12, "facoltativo"));
        s.MesiConRegioni.UnionWith([(2026, 12), (2027, 12)]);

        var mesi = await Esegui(s);

        Assert.That(s.RegioniChieste, Is.EqualTo(new[] { (Ente, 2026, 12), (Ente, 2027, 12) }));
        Assert.That(mesi!.Select(m => m.ValoriRegione![0].Anno), Is.EqualTo(new[] { 2026, 2027 }));
    }

    // --- aggregazione delle tre spedizioni --------------------------------------------------------

    [Test]
    public async Task TreSpedizioni_ShouldAggregareITotaliNelMese()
    {
        var s = new Scenario();
        s.Righe!.Add(Riga(2027, 4, 1, "obbligatorio", nazionali: 600, internazionali: 10, valoreNaz: 6m, valoreInt: 1m));
        s.Righe.Add(Riga(2027, 4, 2, "obbligatorio", nazionali: 400, internazionali: 0, valoreNaz: 4m, valoreInt: 0m));
        s.Righe.Add(Riga(2027, 4, 3, "obbligatorio", nazionali: 300, internazionali: 20, valoreNaz: 3m, valoreInt: 2m));

        var mese = (await Esegui(s))!.Single();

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
            Assert.That(mese.Totale, Is.EqualTo(16m));
            Assert.That(mese.TotaleAnalogicoARNaz, Is.EqualTo(6m));
            Assert.That(mese.TotaleAnalogico890Naz, Is.EqualTo(4m));
            Assert.That(mese.TotaleDigitaleInternaz, Is.EqualTo(2m));
            Assert.That(mese.Source, Is.EqualTo("obbligatorio"));
            Assert.That(mese.IdEnte, Is.EqualTo(Ente));
        });
    }

    /// <summary>
    /// Mese non compilato: i totali restano null (non zero). È la condizione su cui <c>obbligatori/verifica</c>
    /// decide che c'è qualcosa da compilare.
    /// </summary>
    [Test]
    public async Task MeseNonCompilato_ShouldLasciareITotaliNull()
    {
        var s = new Scenario();
        s.Righe!.AddRange(Mese(2027, 4, "obbligatorio"));

        var mese = (await Esegui(s))!.Single();

        Assert.That(mese.TotaleNotifiche, Is.Null);
        Assert.That(mese.Totale, Is.Null);
    }

    [Test]
    public async Task MeseCompilatoInParte_ShouldSommareSoloLeRighePresenti()
    {
        var s = new Scenario();
        s.Righe!.Add(Riga(2027, 4, 1, "obbligatorio"));
        s.Righe.Add(Riga(2027, 4, 3, "obbligatorio", nazionali: 300, internazionali: 20));

        var mese = (await Esegui(s))!.Single();

        Assert.That(mese.TotaleNotifiche, Is.EqualTo(320));
        Assert.That(mese.TotaleNotificheAnalogico, Is.Null);
    }

    // --- errori di configurazione -----------------------------------------------------------------

    [Test]
    public void TipoSpedizioneSconosciuto_ShouldLanciareConfigurationException()
    {
        var s = new Scenario();
        s.Righe!.Add(Riga(2027, 4, 99));

        Assert.ThrowsAsync<ConfigurationException>(() => Esegui(s));
    }

    [Test]
    public void CategorieAssenti_ShouldLanciareConfigurationException()
    {
        var s = TreMesi();
        s.Categorie = [];

        Assert.ThrowsAsync<ConfigurationException>(() => Esegui(s));
        Assert.That(s.RegioniChieste, Is.Empty);
    }
}
