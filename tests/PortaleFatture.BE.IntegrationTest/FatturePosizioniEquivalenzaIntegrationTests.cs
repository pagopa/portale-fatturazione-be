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
/// Le <c>posizioni</c> di <c>POST api/fatture</c> (ramo EMESSE) devono restare identiche a quelle prodotte
/// dalla subquery <c>FOR JSON</c> annidata usata fino al 26/11/2026.
///
/// <para><b>Perché</b>: su UAT, 2026/6, le posizioni erano l'81% del JSON (circa 25 MB su 31) e la lettura di
/// quell'unico <c>nvarchar(max)</c> superava il timeout del comando. Ora arrivano come righe in un terzo
/// result set e vengono attaccate alle fatture in C#. Il contratto verso il FE non deve cambiare.</para>
///
/// <para><b>Il riferimento</b> è <see cref="SubqueryJsonDiRiferimento"/>, la subquery di prima congelata qui:
/// copre solo la parte che cambia, quindi non si rompe se alla testata si aggiungono campi. Le posizioni
/// che dà vengono ordinate per <c>NumeroLinea</c> con un sort stabile, come faceva la persistence.</para>
///
/// Dati: <see cref="FatturePosizioniTestData"/>.
/// </summary>
[Category("Fatture")]
[NonParallelizable]
public class FatturePosizioniEquivalenzaIntegrationTests
{
    /// <summary>
    /// Copia esatta della subquery <c>'fattura.posizioni'</c> di <c>FattureQueryRicercaBuilder._sqlView</c>
    /// prima della modifica (main 199e480), con la join su <c>CodiciMateriali</c> e l'<c>ORDER BY</c>.
    /// Non va aggiornata quando cambia la query di produzione: è il comportamento da preservare.
    /// </summary>
    private const string SubqueryJsonDiRiferimento = """
        SELECT FT.IdFattura,
        (
         SELECT
             FR.NumeroLinea AS 'numerolinea',
             ISNULL(FR.Testo,'') AS 'testo',
             FR.CodiceMateriale AS 'codiceMateriale',
             FR.Quantita AS 'quantita',
             CAST(FR.PrezzoUnitario AS DECIMAL(10, 2))  AS 'prezzoUnitario',
             CASE
                 WHEN (FR.CodiceMateriale LIKE 'STORN%' AND FR.CodiceMateriale LIKE '%NA%')
                 OR (FR.CodiceMateriale LIKE 'STORN%' AND FR.CodiceMateriale LIKE '%ND%' )
                 THEN CAST(FR.Imponibile AS DECIMAL(10, 2))*-1
                 ELSE CAST(FR.Imponibile AS DECIMAL(10, 2)) END
             AS 'imponibile',
             FR.PeriodoRiferimento as 'periodoRiferimento',
             FR.PeriodoFatturazione as 'periodoFatturazione'
         FROM [pfd].[FattureRighe] FR
         LEFT JOIN [pfw].[CodiciMateriali] CM
         ON FR.CodiceMateriale = CM.CodiceMateriale
         WHERE FT.IdFattura = FR.FkIdFattura
         ORDER BY CM.Ordinamento
         FOR JSON PATH
        ) AS Posizioni
        FROM pfd.FattureTestata FT
        WHERE FT.IdFattura IN @ids
        """;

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

    private async Task<Dictionary<long, TitoloFatturaDto>> Emesse(string[]? tipologia = null)
    {
        var auth = new AuthenticationInfo { IdEnte = Guid.NewGuid().ToString(), Prodotto = "prod-pn", Ruolo = Ruolo.ADMIN, IdTipoContratto = 1 };
        var res = await _handler.Send(new FattureQueryRicerca(auth)
        {
            Cancellata = false,
            Anno = Anno,
            Mese = Mese,
            TipologiaFattura = tipologia
        });
        return (res ?? new FattureListaDto())
            .Select(x => x.fattura!)
            .Where(f => Tutte.Contains(f.IdFattura))
            .ToDictionary(f => f.IdFattura);
    }

    private static Dictionary<long, List<PosizioniDto>?> Riferimento()
    {
        using var conn = new SqlConnection(LocalTestDb.ConnectionString);
        return conn.Query<(long IdFattura, string? Posizioni)>(SubqueryJsonDiRiferimento, new { ids = Tutte })
            .ToDictionary(
                r => r.IdFattura,
                r => r.Posizioni?.Deserialize<List<PosizioniDto>>()?.OrderBy(p => p.NumeroLinea).ToList());
    }

    [Test]
    public async Task Posizioni_ShouldCoincidereConLaSubqueryJsonDiRiferimento()
    {
        var emesse = await Emesse();
        var attese = Riferimento();

        Assert.That(emesse.Keys, Is.EquivalentTo(AtteseSenzaFiltri),
            "Le fatture del periodo, senza la posticipata e quella a totale zero.");
        Assert.Multiple(() =>
        {
            foreach (var (id, f) in emesse)
                Assert.That(f.Posizioni.Serialize(), Is.EqualTo(attese[id].Serialize()),
                    $"Fattura {id}: le posizioni devono essere identiche a quelle della subquery JSON di riferimento.");
        });
    }

    [Test]
    public async Task Posizioni_ShouldEssereOrdinatePerNumeroLinea_NonPerAnagraficaMateriali()
    {
        var f = (await Emesse())[Ordine];

        Assert.That(f.Posizioni!.Select(p => p.NumeroLinea), Is.EqualTo(new[] { 1, 2, 3, 4 }),
            "CodiciMateriali.Ordinamento e' opposto a NumeroLinea: deve vincere NumeroLinea.");
    }

    [Test]
    public async Task Posizioni_PariMerito_ShouldSeguireOrdinamentoAnagrafica_ConINullPrima()
    {
        var f = (await Emesse())[PariMerito];

        Assert.That(f.Posizioni!.Select(p => p.Testo),
            Is.EqualTo(new[] { "pari senza codice", "pari A", "pari B", "dopo" }),
            "A parita' di NumeroLinea l'ordine e' quello di CodiciMateriali.Ordinamento, con il codice assente (NULL) per primo.");
    }

    [Test]
    public async Task Posizioni_Storni_ShouldAvereImponibileNegativoSoloPerNaENd()
    {
        var f = (await Emesse())[Storni];

        Assert.That(f.Posizioni!.Select(p => (p.CodiceMateriale, p.Imponibile)), Is.EqualTo(new[]
        {
            ("STORNO-NA", -10.5), ("STORNO-ND", -7.25), ("STORNO-XX", 3.0), ("PF-POS-1", 5.5)
        }));
    }

    [Test]
    public async Task Posizioni_CampiNulli_ShouldDareTestoVuotoEPeriodoNull()
    {
        var p1 = (await Emesse())[Ordine].Posizioni!.Single(p => p.NumeroLinea == 1);

        Assert.Multiple(() =>
        {
            Assert.That(p1.Testo, Is.EqualTo(""), "Testo NULL diventa stringa vuota (ISNULL).");
            Assert.That(p1.PeriodoRiferimento, Is.Null);
            Assert.That(p1.Quantita, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Posizioni_Dizionario_ShouldRestituireOgniTestoIdenticoSullaSuaRiga()
    {
        var testi = (await Emesse())[Dizionario].Posizioni!.Select(p => p.Testo).ToArray();

        Assert.That(testi, Is.EqualTo(TestiDizionario),
            "Maiuscole, spazio finale e accenti distinguono i testi; NULL e vuoto danno ''; il testo lungo arriva intero.");
    }

    [Test]
    public async Task Posizioni_FatturaSenzaRighe_ShouldEssereNull()
        => Assert.That((await Emesse())[SenzaRighe].Posizioni, Is.Null,
            "Come con FOR JSON su un insieme vuoto: null, non lista vuota.");

    [Test]
    public async Task Posizioni_ConFiltroTipologia_ShouldRestareLeProprieDellaFattura()
    {
        var emesse = await Emesse(["ACCONTO"]);

        Assert.That(emesse.Keys, Is.EquivalentTo(new[] { Acconto }));
        Assert.That(emesse[Acconto].Posizioni!.Select(p => p.Testo), Is.EqualTo(new[] { "acconto uno", "acconto due" }));
    }

    [Test]
    public async Task Posizioni_DellaPosticipata_ShouldNonFinireSuAltreFatture()
    {
        var emesse = await Emesse();

        Assert.That(emesse.Values.SelectMany(f => f.Posizioni ?? []).Select(p => p.Testo), Has.None.EqualTo("non deve uscire"));
    }
}
