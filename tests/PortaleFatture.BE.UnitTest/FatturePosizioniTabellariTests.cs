using System.Text.Json;
using System.Text.RegularExpressions;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Queries.Persistence.Builder;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// Posizioni di api/fatture (ramo EMESSE) come terzo result set tabellare (26/11/2026), al posto della
/// subquery FOR JSON annidata. Qui si fissa la forma delle query e la ricomposizione in C#; l'equivalenza
/// con la subquery di prima è verificata sul DB seedato da FatturePosizioniEquivalenzaIntegrationTests.
/// </summary>
[Category("Fatture")]
public class FatturePosizioniTabellariTests
{
    private static string Compatta(string sql) => Regex.Replace(sql, @"\s+", " ");

    [TestCase(true)]
    [TestCase(false)]
    public void RamoEmesse_ShouldNonContenerePiuLePosizioniInJson(bool hasTipologia)
    {
        var sql = FattureQueryRicercaBuilder.SelectFattureRicerca(cancellata: false, hasTipologia);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Not.Contain("fattura.posizioni"), "le posizioni arrivano dal terzo result set.");
            Assert.That(sql, Does.Not.Contain("CodiciMateriali"), "la join serviva solo alla subquery delle posizioni.");
            Assert.That(sql, Does.Contain("fattura.datiGeneraliDocumento"), "il resto della testata resta com'era.");
        });
    }

    [Test]
    public void RamoNonFatturate_ShouldTenereLePosizioniInJson()
        => Assert.That(FattureQueryRicercaBuilder.SelectFattureRicerca(cancellata: true, hasTipologia: false),
            Does.Contain("JSON_QUERY([fattura.posizioni])"), "il ramo NON FATTURATE non cambia.");

    [Test]
    public void SelectPosizioniEmesse_ConTipologia_ShouldFiltrareSullaColonnaDellaTestata()
    {
        var sql = FattureQueryRicercaBuilder.SelectPosizioniEmesse(hasTipologia: true);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("and FT.FkTipologiaFattura IN @TipologiaFattura"));
            Assert.That(sql, Does.Not.Contain("[condition_tipologiafattura]"));
        });
    }

    [Test]
    public void SelectPosizioniEmesse_SenzaTipologia_ShouldNonAvereCondizione()
    {
        var sql = FattureQueryRicercaBuilder.SelectPosizioniEmesse(hasTipologia: false);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Not.Contain("[condition_tipologiafattura]"));
            Assert.That(sql, Does.Not.Contain("IN @TipologiaFattura"));
        });
    }

    [Test]
    public void SelectPosizioniEmesse_ShouldUsareLeStesseEspressioniDellaSubqueryDiPrima()
    {
        var sql = Compatta(FattureQueryRicercaBuilder.SelectPosizioniEmesse(hasTipologia: false));

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("ISNULL(FR.Testo,''),"), "testo NULL -> stringa vuota, come prima.");
            Assert.That(sql, Does.Contain("CAST(FR.PrezzoUnitario AS DECIMAL(10, 2)),"));
            Assert.That(sql, Does.Contain("WHEN (FR.CodiceMateriale LIKE 'STORN%' AND FR.CodiceMateriale LIKE '%NA%') OR (FR.CodiceMateriale LIKE 'STORN%' AND FR.CodiceMateriale LIKE '%ND%' ) THEN CAST(FR.Imponibile AS DECIMAL(10, 2))*-1"));
            Assert.That(sql, Does.Contain("FT.AnnoRiferimento = @AnnoRiferimento"));
            Assert.That(sql, Does.Contain("FT.MeseRiferimento = @MeseRiferimento"));
            Assert.That(sql, Does.Contain("FT.TotaleFattura > 0"));
            Assert.That(sql, Does.Contain("FT.FkIdEnte <> '4a4149af-172e-4950-9cc8-63ccc9a6d865'"), "esclusione pagoPA come nella testata.");
            Assert.That(Regex.Matches(sql, "ORDER BY"), Has.Count.EqualTo(1),
                "solo quello di DENSE_RANK: l'ordine delle righe lo applica la persistence.");
        });
    }

    [TestCase("12.35")]
    [TestCase("0.13")]
    [TestCase("-5.10")]
    [TestCase("1234567.89")]
    [TestCase("0.01")]
    [TestCase("-0.30")]
    public void ToPosizioniDto_ShouldDareLoStessoDoubleDellaLetturaDaJson(string valore)
    {
        var dto = new PosizioneRigaDto
        {
            PrezzoUnitario = decimal.Parse(valore, System.Globalization.CultureInfo.InvariantCulture),
            Imponibile = decimal.Parse(valore, System.Globalization.CultureInfo.InvariantCulture)
        }.ToPosizioniDto(UnTesto);

        var daJson = JsonSerializer.Deserialize<double>(valore);
        Assert.Multiple(() =>
        {
            Assert.That(dto.PrezzoUnitario, Is.EqualTo(daJson));
            Assert.That(dto.Imponibile, Is.EqualTo(daJson));
            Assert.That(JsonSerializer.Serialize(dto.Imponibile), Is.EqualTo(JsonSerializer.Serialize(daJson)));
        });
    }

    /// <summary>
    /// Su un campione ampio di valori DECIMAL(10,2) (estremi compresi) la conversione dà lo stesso double
    /// della lettura dal JSON che SQL produceva prima. Guardia per chi cambiasse la conversione.
    /// </summary>
    [Test]
    public void ToPosizioniDto_SuUnCampioneAmpio_ShouldDareLoStessoDoubleDellaLetturaDaJson()
    {
        var rnd = new Random(20261126);
        var valori = new List<decimal> { 0m, 0.01m, -0.01m, 99999999.99m, -99999999.99m, 0.1m, 0.3m, 2.67m, 1234567.89m };
        for (var i = 0; i < 200_000; i++)
            valori.Add(rnd.NextInt64(-9_999_999_999, 10_000_000_000) / 100m);

        var diversi = valori
            .Where(v => new PosizioneRigaDto { Imponibile = v }.ToPosizioniDto(UnTesto).Imponibile
                        != JsonSerializer.Deserialize<double>(v.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Take(5)
            .ToList();

        Assert.That(diversi, Is.Empty);
    }

    [Test]
    public void Posizioni_ShouldOrdinarePerNumeroLinea_PoiOrdinamentoConINullPrima()
    {
        var testi = new Dictionary<int, string> { [1] = "linea 2", [2] = "1 ord 3", [3] = "1 senza ord", [4] = "1 ord 2" };
        PosizioneRigaDto R(int linea, int? ord, int idTesto) => new() { NumeroLinea = linea, Ordinamento = ord, IdTesto = idTesto };

        var risultato = FattureQueryRicercaPersistence.Posizioni(
        [
            R(2, 1, 1), R(1, 3, 2), R(1, null, 3), R(1, 2, 4)
        ], testi);

        Assert.That(risultato!.Select(p => p.Testo), Is.EqualTo(new[] { "1 senza ord", "1 ord 2", "1 ord 3", "linea 2" }));
    }

    [Test]
    public void Posizioni_SenzaRighe_ShouldEssereNull()
        => Assert.That(FattureQueryRicercaPersistence.Posizioni([], UnTesto), Is.Null, "come FOR JSON su un insieme vuoto.");

    // ============================== dizionario dei testi ==============================

    private static readonly IReadOnlyDictionary<int, string> UnTesto = new Dictionary<int, string> { [0] = "" };

    [Test]
    public void SelectPosizioniEmesse_ShouldCalcolareLIdDelTestoInModoSensibileAMaiuscoleESpazi()
    {
        var sql = Compatta(FattureQueryRicercaBuilder.SelectPosizioniEmesse(hasTipologia: false));

        Assert.That(sql, Does.Contain(
            "DENSE_RANK() OVER (ORDER BY ISNULL(FR.Testo,'') COLLATE Latin1_General_100_BIN2, DATALENGTH(ISNULL(FR.Testo,'')))"),
            "Con la collation del DB 'Abc'/'abc' e 'x'/'x ' avrebbero lo stesso id e una riga prenderebbe il testo dell'altra.");
    }

    [Test]
    public void SelectPosizioniEmesse_ShouldLeggereUnaVoltaSola_ERestituireDizionarioERighe()
    {
        var sql = Compatta(FattureQueryRicercaBuilder.SelectPosizioniEmesse(hasTipologia: false));

        Assert.Multiple(() =>
        {
            Assert.That(Regex.Matches(sql, Regex.Escape("FROM [pfd].[FattureRighe]")), Has.Count.EqualTo(1), "una sola lettura delle righe.");
            Assert.That(sql, Does.Contain("INSERT INTO @posizioni"));
            Assert.That(sql, Does.Contain("SELECT IdTesto, MIN(Testo) AS Testo FROM @posizioni GROUP BY IdTesto;"), "terzo result set: il dizionario.");
            Assert.That(sql.TrimEnd(), Does.EndWith("FROM @posizioni"), "quarto e ultimo result set: le righe.");
            Assert.That(sql, Does.Contain("Testo nvarchar(max)"), "nessun limite che faccia fallire la query su un testo lungo.");
            Assert.That(sql, Does.Not.Contain("NOCOUNT"), "un SET NOCOUNT resterebbe sulla connessione del pool.");
        });
    }

    [Test]
    public void Posizioni_ShouldPrendereIlTestoDalDizionario_ECondividereLaStessaStringa()
    {
        var testi = new Dictionary<int, string> { [7] = "testo ripetuto", [8] = "Abc", [9] = "abc" };
        var risultato = FattureQueryRicercaPersistence.Posizioni(
        [
            new() { NumeroLinea = 1, IdTesto = 7 }, new() { NumeroLinea = 2, IdTesto = 8 },
            new() { NumeroLinea = 3, IdTesto = 9 }, new() { NumeroLinea = 4, IdTesto = 7 }
        ], testi)!;

        Assert.Multiple(() =>
        {
            Assert.That(risultato.Select(p => p.Testo), Is.EqualTo(new[] { "testo ripetuto", "Abc", "abc", "testo ripetuto" }));
            Assert.That(ReferenceEquals(risultato[0].Testo, risultato[3].Testo), Is.True, "stessa istanza: meno memoria nell'API.");
        });
    }

    [Test]
    public void Posizioni_IdTestoAssente_ShouldFallireInModoEsplicito()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => FattureQueryRicercaPersistence.Posizioni(
            [new() { IdFattura = 42, NumeroLinea = 3, IdTesto = 99 }], UnTesto));

        Assert.That(ex!.Message, Does.Contain("99").And.Contain("42"), "Un testo mancante non deve diventare una stringa vuota in silenzio.");
    }
}
