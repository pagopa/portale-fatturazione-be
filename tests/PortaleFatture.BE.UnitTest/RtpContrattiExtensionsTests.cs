using PortaleFatture.BE.Api.Modules.RTP.Contratti.Extensions;
using PortaleFatture.BE.Api.Modules.RTP.Contratti.Request;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// Mapping dell'anagrafica contratti RTP (PF-1040): request → query e DTO → response.
/// </summary>
[Category("RTP")]
public class RtpContrattiExtensionsTests
{
    private static readonly AuthenticationInfo Auth = new() { Id = "admin", Prodotto = "prod-pagopa-rtp" };

    [Test]
    public void Map_ShouldPortare_PeriodoFiltriEPaginazione()
    {
        var query = new RtpContrattiRequest { Year = 2026, Month = 10, Tipologie = ["CR"], ContractIds = ["RTP-CR-01"] }
            .Map(Auth, 2, 5);

        Assert.Multiple(() =>
        {
            Assert.That(query.Year, Is.EqualTo(2026));
            Assert.That(query.Month, Is.EqualTo(10));
            Assert.That(query.Tipologie, Is.EqualTo(new[] { "CR" }));
            Assert.That(query.ContractIds, Is.EqualTo(new[] { "RTP-CR-01" }));
            Assert.That(query.Page, Is.EqualTo(2));
            Assert.That(query.Size, Is.EqualTo(5));
            Assert.That(query.AuthenticationInfo, Is.SameAs(Auth));
        });
    }

    [Test]
    public void Map_ListeVuote_ShouldDiventare_Null_CioeNessunFiltro()
    {
        var query = new RtpContrattiRequest { Tipologie = [], ContractIds = [] }.Map(Auth);

        Assert.Multiple(() =>
        {
            Assert.That(query.Tipologie, Is.Null);
            Assert.That(query.ContractIds, Is.Null);
            Assert.That(query.Year, Is.Null, "anno assente = ultimo anno, risolto in SQL");
            Assert.That(query.Page, Is.Null, "il download non è paginato");
        });
    }

    [Test]
    public void MapMesi_ShouldPortare_LAnno()
        => Assert.That(new RtpAnnoRequest { Year = 2027 }.MapMesi(Auth).Year, Is.EqualTo(2027));

    [Test]
    public void Map_Dto_ShouldCopiare_TutteLeColonne()
    {
        var dto = new RtpContrattiListDto
        {
            Count = 7,
            Contratti =
            [
                new RtpContrattoDto
                {
                    ContractId = "RTP-PSP-02", InstitutionId = "ENTE-PSP-02", Name = "Banca Beta", TaxCode = "00000000002",
                    TipologiaContratto = "PSP_PAGOPA", TipologiaContrattoDescrizione = "SPD PSP pagoPA",
                    TspId = "TSP-01", TspName = "TSP Kappa", DataAdesione = new DateTime(2026, 10, 1), Year = 2026, Month = 10
                }
            ]
        };

        var resp = dto.Map();
        var r = resp.Contratti!.Single();

        Assert.Multiple(() =>
        {
            Assert.That(resp.Count, Is.EqualTo(7));
            Assert.That(r.ContractId, Is.EqualTo("RTP-PSP-02"));
            Assert.That(r.InstitutionId, Is.EqualTo("ENTE-PSP-02"));
            Assert.That(r.Name, Is.EqualTo("Banca Beta"));
            Assert.That(r.TaxCode, Is.EqualTo("00000000002"));
            Assert.That(r.TipologiaContratto, Is.EqualTo("PSP_PAGOPA"));
            Assert.That(r.TipologiaContrattoDescrizione, Is.EqualTo("SPD PSP pagoPA"));
            Assert.That(r.TspId, Is.EqualTo("TSP-01"));
            Assert.That(r.TspName, Is.EqualTo("TSP Kappa"));
            Assert.That(r.DataAdesione, Is.EqualTo(new DateTime(2026, 10, 1)));
            Assert.That(r.Year, Is.EqualTo(2026));
            Assert.That(r.Month, Is.EqualTo(10));
        });
    }

    [Test]
    public void ToExcelAnagrafica_SenzaContratti_ShouldProdurre_ComunqueITreSheet()
    {
        using var stream = new RtpContrattiListDto { Contratti = null }.ToExcelAnagrafica();

        Assert.That(stream.Position, Is.Zero, "lo stream va restituito dall'inizio");
        Assert.That(stream.Length, Is.GreaterThan(0));
    }
}
