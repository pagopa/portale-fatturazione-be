using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Queries.Persistence.Builder;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// SQL delle pagine "Canoni" e "Scontistiche" RTP (PF-1040): ogni query legge solo dalla sua vista
/// be.vwRtp*, compone i filtri facoltativi e risolve il periodo del report. L'esecuzione reale è coperta su
/// DB seedato (RtpCanoniScontiQueryIntegrationTests).
/// </summary>
[Category("RTP")]
public class RtpCanoniScontiSQLBuilderTests
{
    private static IEnumerable<TestCaseData> Query()
    {
        yield return new TestCaseData(RtpCanoniSQLBuilder.SelectListino(true, true), "[be].[vwRtpCanoni]").SetName("Canoni listino");
        yield return new TestCaseData(RtpCanoniSQLBuilder.SelectApplicati(true), "[be].[vwRtpCanoniApplicati]").SetName("Canoni applicati");
        yield return new TestCaseData(RtpScontiSQLBuilder.SelectListino(true, true), "[be].[vwRtpSconti]").SetName("Sconti listino");
        yield return new TestCaseData(RtpScontiSQLBuilder.SelectApplicati(true), "[be].[vwRtpScontiApplicati]").SetName("Sconti applicati");
    }

    [TestCaseSource(nameof(Query))]
    public void Select_ShouldLeggereSoloDallaSuaVista(string sql, string vista)
    {
        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain(vista));
            Assert.That(sql.Replace(vista, ""), Does.Not.Contain("FROM ["), "nessuna altra sorgente oltre alla vista");
        });
    }

    [Test]
    public void CanoniListino_SenzaFiltri_ShouldLeggereTuttoIlListino()
    {
        var sql = RtpCanoniSQLBuilder.SelectListino(false, false);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Not.Contain("WHERE"));
            Assert.That(sql, Does.EndWith(" ORDER BY [tipologia_contratto], [trx_da], [componente]"));
        });
    }

    /// <summary>
    /// La validità è un'intersezione con il periodo: la voce vale se inizia entro la fine del periodo e non
    /// è finita prima del suo inizio; fine validità null = ancora valida.
    /// </summary>
    [Test]
    public void CanoniListino_ConPeriodoETipologie_ShouldFiltrare_ValiditaETipologia()
    {
        var sql = RtpCanoniSQLBuilder.SelectListino(true, true);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain(" WHERE [data_inizio_validita] <= @Fine AND ([data_fine_validita] IS NULL OR [data_fine_validita] >= @Inizio)"));
            Assert.That(sql, Does.Contain(" AND [tipologia_contratto] IN @Tipologie"));
        });
    }

    [Test]
    public void CanoniListino_ShouldAliasare_TutteLeColonneSulDto()
    {
        var sql = RtpCanoniSQLBuilder.SelectListino(false, false);

        foreach (var alias in new[] { "TipologiaContratto", "Componente", "Descrizione", "TrxDa", "TrxA", "Importo", "Unita",
                     "DataInizioValidita", "DataFineValidita" })
            Assert.That(sql, Does.Contain($" AS {alias}"), alias);
    }

    [Test]
    public void CanoniApplicati_ShouldRisolvereIlPeriodo_EAliasareTutteLeColonne()
    {
        var sql = RtpCanoniSQLBuilder.SelectApplicati(false);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith(RtpPeriodo.Declare("[be].[vwRtpCanoniApplicati]")));
            Assert.That(sql, Does.Contain(" WHERE [year] = @anno AND [month] = @mese ORDER BY [name], [contract_id]"));
            Assert.That(sql, Does.Not.Contain("@Tipologie"));
        });
        foreach (var alias in new[] { "ContractId", "InstitutionId", "Name", "TaxCode", "TipologiaContratto",
                     "TipologiaContrattoDescrizione", "TspId", "TspName", "Year", "Month", "TrxAnnoPrecedente", "Fascia",
                     "Canone", "NumRtp", "NumRtpOltreSoglia", "Fee", "Totale" })
            Assert.That(sql, Does.Contain($" AS {alias}"), alias);
    }

    [Test]
    public void CanoniApplicati_ConTipologie_ShouldFiltrareLaTipologiaDiContratto()
        => Assert.That(RtpCanoniSQLBuilder.SelectApplicati(true), Does.Contain(" AND [tipologia_contratto] IN @Tipologie ORDER BY"));

    /// <summary>
    /// L'anno filtra solo gli sconti di adesione: le fasce TSP non hanno anno e restano sempre.
    /// </summary>
    [Test]
    public void ScontiListino_ConAnno_ShouldTenere_LeVociSenzaAnno()
    {
        var sql = RtpScontiSQLBuilder.SelectListino(true, true);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain(" WHERE ([anno] IS NULL OR [anno] = @Year) AND [tipologia_sconto] IN @Tipologie"));
            Assert.That(RtpScontiSQLBuilder.SelectListino(false, false), Does.Not.Contain("WHERE"));
        });
    }

    [Test]
    public void ScontiApplicati_ShouldRisolvereIlPeriodo_EAliasareTutteLeColonne()
    {
        var sql = RtpScontiSQLBuilder.SelectApplicati(true);

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.StartWith(RtpPeriodo.Declare("[be].[vwRtpScontiApplicati]")));
            Assert.That(sql, Does.Contain(" WHERE [year] = @anno AND [month] = @mese AND [tipologia_sconto] IN @Tipologie"));
            Assert.That(sql, Does.EndWith(" ORDER BY [name], [contract_id], [tsp_id]"));
        });
        foreach (var alias in new[] { "TipologiaSconto", "ContractId", "InstitutionId", "TspId", "Name", "Year", "Month",
                     "SpAggregati", "Imponibile", "Percentuale", "ImportoSconto" })
            Assert.That(sql, Does.Contain($" AS {alias}"), alias);
    }

    [Test]
    public void PeriodoDeclare_ShouldUsareLUltimoAnnoEMese_DellaVistaData()
    {
        var sql = RtpPeriodo.Declare("[be].[vwX]");

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("DECLARE @anno int = COALESCE(@Year, (SELECT MAX([year]) FROM [be].[vwX]))"));
            Assert.That(sql, Does.Contain("DECLARE @mese int = COALESCE(@Month, (SELECT MAX([month]) FROM [be].[vwX] WHERE [year] = @anno))"));
        });
    }

    [TestCase(2026, 10, "2026-10-01", "2026-10-31")]
    [TestCase(2027, 2, "2027-02-01", "2027-02-28")]
    [TestCase(2028, 2, "2028-02-01", "2028-02-29")]
    [TestCase(2026, null, "2026-01-01", "2026-12-31")]
    public void TryIntervallo_ShouldDare_PrimoEUltimoGiorno(int anno, int? mese, string inizio, string fine)
    {
        Assert.That(RtpPeriodo.TryIntervallo(anno, mese, out var intervallo), Is.True);
        Assert.That(intervallo, Is.EqualTo((DateTime.Parse(inizio), DateTime.Parse(fine))));
    }

    [TestCase(null)]
    [TestCase(10)]
    public void TryIntervallo_SenzaAnno_ShouldDare_NessunIntervallo(int? mese)
    {
        Assert.That(RtpPeriodo.TryIntervallo(null, mese, out var intervallo), Is.True);
        Assert.That(intervallo, Is.Null, "listino completo: il mese senza anno non conta");
    }

    [TestCase(2026, 0)]
    [TestCase(2026, 13)]
    [TestCase(0, 1)]
    [TestCase(-1, null)]
    [TestCase(10000, null)]
    public void TryIntervallo_FuoriDominio_ShouldFallire_SenzaEccezioni(int anno, int? mese)
        => Assert.That(RtpPeriodo.TryIntervallo(anno, mese, out _), Is.False);
}
