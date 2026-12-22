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

    // La forma del foglio la decide il DTO: il base (report ANTICIPO) non ha storni, il derivato ne aggiunge
    // solo quattro. Se uno storno finisse nel base, comparirebbe anche nell'anticipo.
    [Test]
    public void Dto_IlBaseNonHaStorni_IlDerivatoAggiungeSoloQuelli()
    {
        var baseProps = typeof(GestioneFattureReportBaseExcelDto).GetProperties().Select(p => p.Name).ToList();
        var soloDerivato = typeof(GestioneFattureReportExcelDto).GetProperties().Select(p => p.Name).Except(baseProps).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(baseProps, Has.None.StartsWith("Storno"));
            Assert.That(soloDerivato, Is.EquivalentTo(new[]
                { "StornoAnticipoAnalogico", "StornoAnticipoDigitale", "StornoAccontoAnalogico", "StornoAccontoDigitale" }));
        });
    }

    // ---------------------------------------------------------------------------------------------
    // Adversarial
    // ---------------------------------------------------------------------------------------------

    [TestCase("0.01", "-0.01")]
    [TestCase("-0.01", "-0.01")]
    [TestCase("79228162514264337593543950335", "-79228162514264337593543950335")] // decimal.MaxValue: niente overflow
    [TestCase("-79228162514264337593543950335", "-79228162514264337593543950335")]
    public void MapExport_SegnoDegliStorni_Estremi(string valore, string atteso)
    {
        // StornoInNegativo e' internal: si prova da MapExport, su tutte e quattro le colonne.
        var v = decimal.Parse(valore, System.Globalization.CultureInfo.InvariantCulture);
        var x = new[] { new GestioneFattureReportDto { StornoAnticipoAnalogico = v, StornoAnticipoDigitale = v, StornoAccontoAnalogico = v, StornoAccontoDigitale = v } }
            .MapExport().Single();

        Assert.That(new[] { x.StornoAnticipoAnalogico, x.StornoAnticipoDigitale, x.StornoAccontoAnalogico, x.StornoAccontoDigitale },
            Is.All.EqualTo(decimal.Parse(atteso, System.Globalization.CultureInfo.InvariantCulture)));
    }

    // Tutte le righe senza storni (NULL dalla vista: fattura senza righe %STORN%): le colonne restano,
    // le celle sono vuote e la riga Totali non si rompe.
    [Test]
    public void Saldi_NonFatturate_StorniTuttiNull_ColonnePresenti_TotaleZero()
    {
        var riga = new GestioneFattureReportDto { TipologiaFattura = "PRIMO SALDO", Stato = "ELIMINATA", TotaleFatturaImponibile = 5m };
        var bytes = new List<IEnumerable<FattureRelExcelDto>> { new List<FattureRelExcelDto>(), new List<FattureRelExcelDto>() }
            .ReportFattureRel(null, [], new[] { riga }.MapExport(), Mese, "PRIMO SALDO");
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet("Non Fatturate");
        var headers = Headers(ws);
        var col = headers.IndexOf("Storno Acconto Digitale") + 1;

        Assert.Multiple(() =>
        {
            Assert.That(headers, Is.SupersetOf(Intestazioni));
            Assert.That(ws.Cell(2, col).IsEmpty(), Is.True, "NULL resta cella vuota, non 0.");
            Assert.That(ws.LastRowUsed()!.Cell(col).CachedValue.GetNumber(), Is.EqualTo(0d));
        });
    }

    // Togliere le colonne nel report ANTICIPO non deve spostare i totali: sotto "Totale Fattura Imponibile"
    // deve restare la somma di quella colonna, non quella di uno storno rimosso.
    [Test]
    public void Anticipo_NonFatturate_TotaliRestanoAllineatiDopoLaRimozione()
    {
        static GestioneFattureReportDto R(decimal totale) => new()
        {
            TipologiaFattura = "ANTICIPO", Stato = "POSTICIPATA", TotaleFatturaImponibile = totale,
            StornoAnticipoAnalogico = 1000m, StornoAnticipoDigitale = 2000m, StornoAccontoAnalogico = 3000m, StornoAccontoDigitale = 4000m
        };
        var bytes = new List<IEnumerable<FattureCommessaExcelDto>> { new List<FattureCommessaExcelDto> { new() { MeseValidita = 2 } } }
            .ReportFattureModuloCommessa(Mese, new[] { R(7m), R(8m) }.MapExport());
        using var wb = new XLWorkbook(new MemoryStream(bytes));
        var ws = wb.Worksheet($"Non Fatturate {Mese}");
        var headers = Headers(ws);
        var totali = ws.LastRowUsed()!;
        var col = headers.IndexOf("Totale Fattura Imponibile") + 1;

        Assert.Multiple(() =>
        {
            Assert.That(headers, Has.None.StartsWith("Storno"));
            Assert.That(headers.Last(), Is.EqualTo("Tipo Contratto"), "Nessuna colonna orfana dopo l'ultima.");
            Assert.That(totali.Cell(col).FormulaA1, Does.StartWith("SUBTOTAL(9,"));
            Assert.That(totali.Cell(col).CachedValue.GetNumber(), Is.EqualTo(15d));
            Assert.That(totali.LastCellUsed()!.Address.ColumnNumber, Is.LessThanOrEqualTo(headers.Count),
                "Nessuna formula oltre l'ultima colonna.");
        });
    }

    // Il report ANTICIPO non deve "sporcare" quelli generati dopo: la rimozione agisce sulla tabella, non sul DTO.
    [Test]
    public void Anticipo_PoiSaldo_IlSaldoHaAncoraGliStorni()
    {
        var righe = new[] { Riga() }.MapExport().ToList();
        _ = new List<IEnumerable<FattureCommessaExcelDto>> { new List<FattureCommessaExcelDto> { new() { MeseValidita = 2 } } }
            .ReportFattureModuloCommessa(Mese, righe);
        var bytes = new List<IEnumerable<FattureRelExcelDto>> { new List<FattureRelExcelDto>(), new List<FattureRelExcelDto>() }
            .ReportFattureRel(null, [], righe, Mese, "PRIMO SALDO");
        using var wb = new XLWorkbook(new MemoryStream(bytes));

        Assert.That(Headers(wb.Worksheet("Non Fatturate")), Is.SupersetOf(Intestazioni));
    }

    // Report delle non inviate: l'acconto passa da ReportFattureSospeseAcconto, l'anticipo dallo stesso
    // ReportFattureModuloCommessa del report emesse (mese vuoto -> sheet "Non Fatturate").
    [Test]
    public void NonInviate_Acconto_HaGliStorni_Anticipo_No()
    {
        var acconto = new List<IEnumerable<FattureAccontoExcelDto>> { new List<FattureAccontoExcelDto> { new() { Mese = 2, TotaleFattura = 1m } } }
            .ReportFattureSospeseAcconto("", new[] { Riga() }.MapExport());
        var anticipo = new List<IEnumerable<FattureCommessaExcelDto>> { new List<FattureCommessaExcelDto> { new() { MeseValidita = 2 } } }
            .ReportFattureModuloCommessa("", new[] { Riga() }.MapExport());
        using var wbAcconto = new XLWorkbook(new MemoryStream(acconto));
        using var wbAnticipo = new XLWorkbook(new MemoryStream(anticipo));

        Assert.Multiple(() =>
        {
            Assert.That(Headers(wbAcconto.Worksheet("Non Fatturate")), Is.SupersetOf(Intestazioni));
            Assert.That(Headers(wbAnticipo.Worksheet("Non Fatturate")), Has.None.StartsWith("Storno"));
        });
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
