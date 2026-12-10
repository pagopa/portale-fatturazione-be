using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Common;
using PortaleFatture.BE.Infrastructure.Common.RTP.Contratti.Dto;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// Ripartizione delle righe dei report RTP negli sheet (PF-1040): uno sheet per tipologia, nell'ordine dei
/// requisiti, sempre tutti anche se vuoti; nessuna riga persa.
/// </summary>
[Category("RTP")]
public class RtpSheetExtensionsTests
{
    private static RtpContrattoDto Riga(string contratto, string? tipologia) => new()
    {
        ContractId = contratto,
        Name = $"Ente {contratto}",
        TipologiaContratto = tipologia,
        TipologiaContrattoDescrizione = $"descr {tipologia}",
        DataAdesione = new DateTime(2026, 10, 1),
        Year = 2026,
        Month = 10
    };

    [Test]
    public void SheetAnagrafica_ShouldAvere_NomiDeiRequisiti_EntroI31Caratteri()
    {
        var nomi = RtpTipologiaContratto.SheetAnagrafica.Select(s => s.Nome).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(nomi, Is.EqualTo(new[] { "Anagrafica RTP PSP PagoPA", "Anagrafica RTP Altri", "Anagrafica RTP CR" }));
            Assert.That(nomi, Has.All.Length.LessThanOrEqualTo(31), "limite di Excel sul nome dello sheet");
            Assert.That(RtpTipologiaContratto.SheetAnagrafica.Select(s => s.Codice), Is.EqualTo(RtpTipologiaContratto.Tutte));
        });
    }

    [Test]
    public void FillRtpSheets_ShouldSmistareLeRighe_PerTipologia_NellOrdineDegliSheet()
    {
        var righe = new[] { Riga("C1", "CR"), Riga("P1", "PSP_PAGOPA"), Riga("A1", "ALTRI"), Riga("P2", "PSP_PAGOPA") };

        var ds = righe.FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetAnagrafica);

        Assert.Multiple(() =>
        {
            Assert.That(ds.Tables.Cast<System.Data.DataTable>().Select(t => t.TableName),
                Is.EqualTo(new[] { "Anagrafica RTP PSP PagoPA", "Anagrafica RTP Altri", "Anagrafica RTP CR" }));
            Assert.That(ds.Tables[0].Rows.Cast<System.Data.DataRow>().Select(r => r["ContractId"]), Is.EqualTo(new[] { "P1", "P2" }),
                "l'ordine delle righe resta quello della vista");
            Assert.That(ds.Tables[1].Rows.Count, Is.EqualTo(1));
            Assert.That(ds.Tables[2].Rows.Count, Is.EqualTo(1));
        });
    }

    [Test]
    public void FillRtpSheets_TipologiaAssente_ShouldCreare_LoSheetVuotoConLIntestazione()
    {
        var ds = new[] { Riga("P1", "PSP_PAGOPA") }.FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetAnagrafica);

        Assert.Multiple(() =>
        {
            Assert.That(ds.Tables.Count, Is.EqualTo(3), "gli sheet ci sono sempre tutti (Q5, assunzione del §15.0)");
            Assert.That(ds.Tables[1].Rows.Count, Is.Zero);
            Assert.That(ds.Tables[1].Columns.Count, Is.EqualTo(ds.Tables[0].Columns.Count));
        });
    }

    /// <summary>
    /// Una tipologia che il report non conosce (es. un codice nuovo di DATA) non sparisce: finisce in uno
    /// sheet in fondo, così Excel e griglia restano coerenti.
    /// </summary>
    [Test]
    public void FillRtpSheets_TipologiaNonPrevista_ShouldFinire_InUnUltimoSheet()
    {
        var ds = new[] { Riga("P1", "PSP_PAGOPA"), Riga("X1", "NUOVA"), Riga("X2", null) }
            .FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetAnagrafica);

        Assert.Multiple(() =>
        {
            Assert.That(ds.Tables.Count, Is.EqualTo(4));
            Assert.That(ds.Tables[3].TableName, Is.EqualTo(RtpSheetExtensions.SheetTipologiaNonPrevista));
            Assert.That(ds.Tables[3].Rows.Count, Is.EqualTo(2));
            Assert.That(RtpSheetExtensions.SheetTipologiaNonPrevista.Length, Is.LessThanOrEqualTo(31));
        });
    }

    [Test]
    public void FillRtpSheets_ShouldEsportare_LeColonneDelReport_SenzaIlCodiceTipologia()
    {
        var ds = new[] { Riga("P1", "PSP_PAGOPA") }.FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetAnagrafica);

        var intestazioni = ds.Tables[0].Columns.Cast<System.Data.DataColumn>().Select(c => c.Caption);
        Assert.That(intestazioni, Is.EqualTo(new[] { "Contratto", "Id Ente", "Ragione Sociale", "Codice Fiscale",
            "Tipologia Contratto", "Id TSP", "TSP", "Data Adesione", "Anno", "Mese" }));
    }

    /// <summary>
    /// Il DataSet passa dal motore Excel pagoPA: il file si apre e ha gli sheet nell'ordine giusto.
    /// </summary>
    [Test]
    public void ToExcel_ShouldProdurre_UnXlsxConITreSheet()
    {
        var ds = new[] { Riga("P1", "PSP_PAGOPA"), Riga("C1", "CR") }
            .FillRtpSheets(x => x.TipologiaContratto, RtpTipologiaContratto.SheetAnagrafica);

        using var stream = ds.ToExcel();
        using var doc = SpreadsheetDocument.Open(stream, false);
        var sheets = doc.WorkbookPart!.Workbook.Sheets!.Elements<Sheet>().Select(s => s.Name!.Value).ToList();

        Assert.That(sheets, Is.EqualTo(new[] { "Anagrafica RTP PSP PagoPA", "Anagrafica RTP Altri", "Anagrafica RTP CR" }));
    }
}
