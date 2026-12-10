using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Queries.Persistence.Builder;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// SQL dell'anagrafica contratti RTP (PF-1040): legge solo da [be].[vwRtpContracts], risolve il periodo
/// facoltativo e compone i filtri. L'esecuzione reale è coperta su DB seedato
/// (RtpContrattiQueryIntegrationTests).
/// </summary>
[Category("RTP")]
public class RtpContrattiSQLBuilderTests
{
    [TestCase("SelectAll")]
    [TestCase("SelectAllCount")]
    [TestCase("SelectAnni")]
    [TestCase("SelectMesi")]
    [TestCase("SelectTipologie")]
    [TestCase("Periodo")]
    public void Select_ShouldLeggereSoloDallaVista(string metodo)
    {
        var sql = (string)typeof(RtpContrattiSQLBuilder).GetMethod(metodo)!.Invoke(null, null)!;

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("[be].[vwRtpContracts]"));
            Assert.That(sql.Replace("[be].[vwRtpContracts]", ""), Does.Not.Contain("FROM ["),
                "nessuna altra sorgente oltre alla vista");
        });
    }

    [Test]
    public void SelectAll_ShouldAliasareTutteLeColonneSulDto()
    {
        var sql = RtpContrattiSQLBuilder.SelectAll();

        foreach (var alias in new[] { "ContractId", "InstitutionId", "Name", "TaxCode", "TipologiaContratto",
                     "TipologiaContrattoDescrizione", "TspId", "TspName", "DataAdesione", "Year", "Month" })
            Assert.That(sql, Does.Contain($" AS {alias}"), alias);
    }

    /// <summary>
    /// Anno e mese assenti si risolvono in SQL sull'ultimo periodo della vista: la griglia mostra sempre un mese.
    /// </summary>
    [Test]
    public void Periodo_ShouldUsareLUltimoAnnoEMese_SeAssenti()
    {
        var sql = RtpContrattiSQLBuilder.Periodo();

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("DECLARE @anno int = COALESCE(@Year, (SELECT MAX([year])"));
            Assert.That(sql, Does.Contain("DECLARE @mese int = COALESCE(@Month, (SELECT MAX([month])"));
            Assert.That(sql, Does.Contain("WHERE [year] = @anno"), "l'ultimo mese è quello dell'anno scelto");
            Assert.That(RtpContrattiSQLBuilder.PeriodoAnno(), Does.Not.Contain("@Month"), "i mesi non hanno il parametro @Month");
        });
    }

    [TestCase(false, false, " WHERE [year] = @anno AND [month] = @mese")]
    [TestCase(true, false, " WHERE [year] = @anno AND [month] = @mese AND [tipologia_contratto] IN @Tipologie")]
    [TestCase(false, true, " WHERE [year] = @anno AND [month] = @mese AND [contract_id] IN @ContractIds")]
    [TestCase(true, true, " WHERE [year] = @anno AND [month] = @mese AND [tipologia_contratto] IN @Tipologie AND [contract_id] IN @ContractIds")]
    public void Where_ShouldComporre_PeriodoEFiltri(bool tipologie, bool contratti, string atteso)
        => Assert.That(RtpContrattiSQLBuilder.Where(tipologie, contratti), Is.EqualTo(atteso));

    [Test]
    public void OrderByEPaginazione_ShouldEssereStabili()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RtpContrattiSQLBuilder.OrderBy(), Is.EqualTo(" ORDER BY [name], [contract_id]"),
                "il contratto come secondo criterio rende l'ordine stabile fra le pagine");
            Assert.That(RtpContrattiSQLBuilder.OffSet(), Is.EqualTo(" OFFSET (@Page-1)*@Size ROWS FETCH NEXT @Size ROWS ONLY"));
            Assert.That(RtpContrattiSQLBuilder.SelectAnni(), Does.EndWith("ORDER BY [year] DESC"));
            Assert.That(RtpContrattiSQLBuilder.SelectMesi(), Does.EndWith("ORDER BY [month]"));
        });
    }
}
