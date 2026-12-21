using ClosedXML.Excel;
using PortaleFatture.BE.Api.Modules.SEND.Fatture.Extensions;
using PortaleFatture.BE.Infrastructure.Common.SEND.Fatture.Dto;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// Storni di anticipo e acconto nello sheet "Non Fatturate": in negativo come negli altri fogli,
/// presenti nei report dei saldi e dell'acconto, assenti nel report dell'anticipo.
/// </summary>
[Category("GestioneFatture")]
public class NonFatturateStorniTests
{
    private const string Mese = "FEBBRAIO";

    private static readonly string[] Intestazioni =
        ["Storno Anticipo Analogico", "Storno Anticipo Digitale", "Storno Acconto Analogico", "Storno Acconto Digitale"];

    private static GestioneFattureReportDto Riga() => new()
    {
        TipologiaFattura = "PRIMO SALDO",
        Stato = "POSTICIPATA",
        StornoAnticipoAnalogico = 10m,
        StornoAnticipoDigitale = -20m,
        StornoAccontoAnalogico = 0m,
        StornoAccontoDigitale = null
    };

    private static List<string> Headers(IXLWorksheet ws) => ws.Row(1).CellsUsed().Select(c => c.GetString()).ToList();

    [Test]
    public void MapExport_StorniSempreNegativi_ZeroENullInvariati()
    {
        var x = new[] { Riga() }.MapExport().Single();

        Assert.Multiple(() =>
        {
            Assert.That(x.StornoAnticipoAnalogico, Is.EqualTo(-10m), "Positivo dalla vista: va in negativo.");
            Assert.That(x.StornoAnticipoDigitale, Is.EqualTo(-20m), "Gia' negativo: resta negativo.");
            Assert.That(x.StornoAccontoAnalogico, Is.EqualTo(0m));
            Assert.That(x.StornoAccontoDigitale, Is.Null);
        });
    }

    [Test]
    public void Saldi_NonFatturate_HaLeColonneDiStorno_PrimaDelTotaleFattura()
    {
        var bytes = new List<IEnumerable<FattureRelExcelDto>> { new List<FattureRelExcelDto>(), new List<FattureRelExcelDto>() }
            .ReportFattureRel(null, [], new[] { Riga() }.MapExport(), Mese, "PRIMO SALDO");
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var headers = Headers(wb.Worksheet("Non Fatturate"));

        Assert.Multiple(() =>
        {
            Assert.That(headers, Is.SupersetOf(Intestazioni));
            Assert.That(headers.IndexOf("Storno Acconto Digitale"), Is.LessThan(headers.IndexOf("Totale Fattura Imponibile")));
        });
    }

    [Test]
    public void Saldi_NonFatturate_TotaliSommanoGliStorni()
    {
        var bytes = new List<IEnumerable<FattureRelExcelDto>> { new List<FattureRelExcelDto>(), new List<FattureRelExcelDto>() }
            .ReportFattureRel(null, [], new[] { Riga(), Riga() }.MapExport(), Mese, "PRIMO SALDO");
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet("Non Fatturate");
        var col = Headers(ws).IndexOf("Storno Anticipo Analogico") + 1;
        var totali = ws.LastRowUsed()!;

        Assert.Multiple(() =>
        {
            Assert.That(totali.Cell(1).GetString(), Is.EqualTo("Totali:"));
            Assert.That(totali.Cell(col).FormulaA1, Does.StartWith("SUBTOTAL(9,"));
            Assert.That(totali.Cell(col).CachedValue.GetNumber(), Is.EqualTo(-20d));
        });
    }

    [Test]
    public void Acconto_NonFatturate_HaLeColonneDiStorno()
    {
        var bytes = new List<IEnumerable<FattureAccontoExcelDto>> { new List<FattureAccontoExcelDto> { new() { Mese = 2, TotaleFattura = 1m } } }
            .ReportFattureAcconto(Mese, new[] { Riga() }.MapExport());
        using var wb = new XLWorkbook(new MemoryStream(bytes));

        Assert.That(Headers(wb.Worksheet($"Non Fatturate {Mese}")), Is.SupersetOf(Intestazioni));
    }

    [Test]
    public void Anticipo_NonFatturate_SenzaColonneDiStorno()
    {
        var bytes = new List<IEnumerable<FattureCommessaExcelDto>> { new List<FattureCommessaExcelDto> { new() { MeseValidita = 2 } } }
            .ReportFattureModuloCommessa(Mese, new[] { Riga() }.MapExport());
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var headers = Headers(wb.Worksheet($"Non Fatturate {Mese}"));

        Assert.Multiple(() =>
        {
            Assert.That(headers, Has.None.StartsWith("Storno"));
            Assert.That(headers, Does.Contain("Totale Fattura Imponibile"), "Le altre colonne restano.");
        });
    }
}
