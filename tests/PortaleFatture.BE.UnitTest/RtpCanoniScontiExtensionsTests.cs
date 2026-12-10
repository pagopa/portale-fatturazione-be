using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PortaleFatture.BE.Api.Modules.RTP.Canoni.Extensions;
using PortaleFatture.BE.Api.Modules.RTP.Canoni.Request;
using PortaleFatture.BE.Api.Modules.RTP.Sconti.Extensions;
using PortaleFatture.BE.Api.Modules.RTP.Sconti.Request;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Infrastructure.Common.RTP.Canoni.Dto;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Sconti.Dto;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// Mapping e report Excel delle pagine "Canoni" e "Scontistiche" RTP (PF-1040).
/// </summary>
[Category("RTP")]
public class RtpCanoniScontiExtensionsTests
{
    private static readonly AuthenticationInfo Auth = new() { Id = "admin", Prodotto = "prod-pagopa-rtp" };

    [Test]
    public void Canoni_Map_ShouldPortare_PeriodoETipologie_SiaAlListinoCheAlReport()
    {
        var req = new RtpCanoniRequest { Year = 2026, Month = 10, Tipologie = ["CR"] };
        var listino = req.Map(Auth);
        var applicati = req.MapApplicati(Auth);

        Assert.Multiple(() =>
        {
            Assert.That((listino.Year, listino.Month, listino.Tipologie), Is.EqualTo((2026, 10, new[] { "CR" })));
            Assert.That((applicati.Year, applicati.Month, applicati.Tipologie), Is.EqualTo((2026, 10, new[] { "CR" })));
            Assert.That(listino.AuthenticationInfo, Is.SameAs(Auth));
        });
    }

    [Test]
    public void Sconti_Map_ShouldIgnorareIlMese_NelListino_EPortarlo_NelReport()
    {
        var req = new RtpScontiRequest { Year = 2027, Month = 3, Tipologie = ["TSP"] };

        Assert.Multiple(() =>
        {
            Assert.That(req.Map(Auth).Year, Is.EqualTo(2027));
            Assert.That(req.Map(Auth).Tipologie, Is.EqualTo(new[] { "TSP" }));
            Assert.That(req.MapApplicati(Auth).Month, Is.EqualTo(3));
        });
    }

    [Test]
    public void Map_ListeVuote_ShouldDiventare_Null_CioeNessunFiltro()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new RtpCanoniRequest { Tipologie = [] }.Map(Auth).Tipologie, Is.Null);
            Assert.That(new RtpCanoniRequest { Tipologie = [] }.MapApplicati(Auth).Tipologie, Is.Null);
            Assert.That(new RtpScontiRequest { Tipologie = [] }.Map(Auth).Tipologie, Is.Null);
            Assert.That(new RtpScontiRequest { Tipologie = [] }.MapApplicati(Auth).Tipologie, Is.Null);
        });
    }

    [Test]
    public void Canoni_MapResponse_ShouldCopiare_TutteLeColonne_SenzaArrotondare()
    {
        var dto = new RtpCanoneDto
        {
            TipologiaContratto = "ALTRI", Componente = "FEE", Descrizione = "Fee", TrxDa = 100001, TrxA = null,
            Importo = 0.005m, Unita = "RTP", DataInizioValidita = new DateTime(2026, 1, 1), DataFineValidita = null
        };

        var r = new[] { dto }.Map().Single();

        Assert.Multiple(() =>
        {
            Assert.That((r.TipologiaContratto, r.Componente, r.Descrizione, r.Unita), Is.EqualTo(("ALTRI", "FEE", "Fee", "RTP")));
            Assert.That((r.TrxDa, r.TrxA), Is.EqualTo(((long?)100001, (long?)null)));
            Assert.That(r.Importo, Is.EqualTo(0.005m), "la fee per RTP ha tre decimali: niente arrotondamenti in C#");
            Assert.That((r.DataInizioValidita, r.DataFineValidita), Is.EqualTo(((DateTime?)new DateTime(2026, 1, 1), (DateTime?)null)));
        });
    }

    [Test]
    public void Sconti_MapResponse_ShouldCopiare_TutteLeColonne()
    {
        var dto = new RtpScontoDto
        {
            TipologiaSconto = "TSP", Descrizione = "Sconto TSP", Anno = null, SpAggregatiDa = 6, SpAggregatiA = 10,
            Percentuale = 15m, Note = "n"
        };

        var r = new[] { dto }.Map().Single();

        Assert.That((r.TipologiaSconto, r.Descrizione, r.Anno, r.SpAggregatiDa, r.SpAggregatiA, r.Percentuale, r.Note),
            Is.EqualTo(("TSP", "Sconto TSP", (int?)null, (int?)6, (int?)10, (decimal?)15m, "n")));
    }

    [Test]
    public void Sheet_ShouldAvere_NomiDeiRequisiti_EntroI31Caratteri()
    {
        Assert.Multiple(() =>
        {
            Assert.That(RtpTipologiaContratto.SheetCanoni.Select(s => s.Nome),
                Is.EqualTo(new[] { "Canone RTP PSP PagoPA", "Canone RTP Altri", "Canone RTP accesso Repository" }));
            Assert.That(RtpTipologiaContratto.SheetCanoni.Select(s => s.Codice), Is.EqualTo(RtpTipologiaContratto.Tutte));
            Assert.That(RtpTipologiaSconto.SheetSconti.Select(s => s.Nome),
                Is.EqualTo(new[] { "Sconti PSP PagoPA", "Sconti Altri", "Sconti TSP" }));
            Assert.That(RtpTipologiaSconto.SheetSconti.Select(s => s.Codice), Is.EqualTo(RtpTipologiaSconto.Tutte));
            Assert.That(RtpTipologiaContratto.SheetCanoni.Concat(RtpTipologiaSconto.SheetSconti).Select(s => s.Nome),
                Has.All.Length.LessThanOrEqualTo(31), "limite di Excel sul nome dello sheet");
        });
    }

    [TestCase("PSP_PAGOPA", 0)]
    [TestCase("ALTRI", 1)]
    [TestCase("TSP", 2)]
    [TestCase("CR", int.MaxValue)]
    [TestCase(null, int.MaxValue)]
    public void TipologiaSconto_Ordine_ShouldSeguireIRequisiti(string? codice, int atteso)
        => Assert.That(RtpTipologiaSconto.Ordine(codice), Is.EqualTo(atteso));

    private static List<(string Nome, int Righe, List<string> Intestazione)> Sheets(MemoryStream stream)
    {
        Assert.That(stream.Position, Is.Zero, "lo stream va restituito riavvolto");
        using var doc = SpreadsheetDocument.Open(stream, false);
        var wb = doc.WorkbookPart!;
        var sst = wb.SharedStringTablePart?.SharedStringTable;
        string Testo(Cell c) => c.DataType?.Value == CellValues.SharedString
            ? sst!.ElementAt(int.Parse(c.CellValue!.Text)).InnerText
            : c.CellValue?.Text ?? c.InnerText;
        return wb.Workbook.Sheets!.Elements<Sheet>().Select(s =>
        {
            var righe = ((WorksheetPart)wb.GetPartById(s.Id!)).Worksheet.Descendants<Row>().ToList();
            return (s.Name!.Value!, righe.Count - 1, righe[0].Elements<Cell>().Select(Testo).ToList());
        }).ToList();
    }

    [Test]
    public void ToExcelCanoni_ShouldAvere_TreSheet_ConLeColonneDelReport()
    {
        var righe = new[]
        {
            new RtpCanoneApplicatoDto { ContractId = "A1", TipologiaContratto = "ALTRI", Canone = 3000m, Fee = 250m, Totale = 3250m },
            new RtpCanoneApplicatoDto { ContractId = "P1", TipologiaContratto = "PSP_PAGOPA", Canone = 7500m, Totale = 7500m },
            new RtpCanoneApplicatoDto { ContractId = "A2", TipologiaContratto = "ALTRI", Canone = 3000m, Totale = 3000m },
        };

        var sheets = Sheets(righe.ToExcelCanoni());

        Assert.Multiple(() =>
        {
            Assert.That(sheets.Select(s => (s.Nome, s.Righe)), Is.EqualTo(new[]
            {
                ("Canone RTP PSP PagoPA", 1), ("Canone RTP Altri", 2), ("Canone RTP accesso Repository", 0),
            }));
            Assert.That(sheets[0].Intestazione, Is.EqualTo(new[]
            {
                "Contratto", "Id Ente", "Ragione Sociale", "Codice Fiscale", "Tipologia Contratto", "Id TSP", "TSP",
                "Anno", "Mese", "Trx pagoPA Anno Precedente", "Fascia", "Canone", "Numero RTP", "RTP Oltre Soglia",
                "Fee", "Totale",
            }));
        });
    }

    [Test]
    public void ToExcelSconti_ShouldAvere_TreSheet_ConLeColonneDelReport()
    {
        var righe = new[]
        {
            new RtpScontoApplicatoDto { TipologiaSconto = "TSP", TspId = "TSP-01", SpAggregati = 4, Percentuale = 7m },
            new RtpScontoApplicatoDto { TipologiaSconto = "PSP_PAGOPA", ContractId = "P1", Percentuale = 50m },
        };

        var sheets = Sheets(righe.ToExcelSconti());

        Assert.Multiple(() =>
        {
            Assert.That(sheets.Select(s => (s.Nome, s.Righe)), Is.EqualTo(new[]
            {
                ("Sconti PSP PagoPA", 1), ("Sconti Altri", 0), ("Sconti TSP", 1),
            }));
            Assert.That(sheets[2].Intestazione, Is.EqualTo(new[]
            {
                "Contratto", "Id Ente", "Id TSP", "Ragione Sociale", "Anno", "Mese", "SP Aggregati", "Imponibile",
                "Percentuale", "Importo Sconto",
            }));
        });
    }
}
