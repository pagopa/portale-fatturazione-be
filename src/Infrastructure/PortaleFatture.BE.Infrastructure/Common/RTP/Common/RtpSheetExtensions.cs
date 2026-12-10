using System.Data;
using PortaleFatture.BE.Infrastructure.Common.pagoPA.Documenti.Common;

namespace PortaleFatture.BE.Infrastructure.Common.RTP.Common;

/// <summary>
/// Ripartizione delle righe di un report RTP negli sheet, una per tipologia (PF-1040). È solo presentazione:
/// le righe arrivano dalla vista così come sono, e qui vengono soltanto smistate.
/// </summary>
public static class RtpSheetExtensions
{
    /// <summary>
    /// Nome dello sheet che raccoglie le righe con una tipologia non prevista dal report. Compare solo se
    /// ce ne sono: serve a non perdere in silenzio righe che la griglia invece mostra (es. un codice nuovo
    /// introdotto da DATA).
    /// </summary>
    public const string SheetTipologiaNonPrevista = "Tipologia non prevista";

    /// <summary>
    /// Crea un DataSet con uno sheet per ciascuna voce di <paramref name="sheets"/>, nell'ordine dato e
    /// sempre tutti, anche vuoti (con la sola intestazione). Le righe con una tipologia non elencata vanno
    /// in un ultimo sheet <see cref="SheetTipologiaNonPrevista"/>, creato solo se serve.
    /// </summary>
    /// <typeparam name="T">DTO con le colonne decorate da <see cref="HeaderPagoPAAttribute"/>.</typeparam>
    /// <param name="righe">Le righe del report.</param>
    /// <param name="tipologia">La colonna di ripartizione.</param>
    /// <param name="sheets">Gli sheet del report, nell'ordine in cui devono comparire.</param>
    /// <returns>Il DataSet da passare a <c>ToExcel()</c>.</returns>
    public static DataSet FillRtpSheets<T>(this IEnumerable<T> righe, Func<T, string?> tipologia, IReadOnlyList<RtpSheet> sheets)
    {
        var lista = righe.ToList();
        var ds = new DataSet();
        foreach (var sheet in sheets)
            ds.Tables.Add(lista.Where(r => tipologia(r) == sheet.Codice).FillTable(sheet.Nome));

        var codici = sheets.Select(s => s.Codice).ToHashSet();
        var altre = lista.Where(r => !codici.Contains(tipologia(r) ?? string.Empty)).ToList();
        if (altre.Count > 0)
            ds.Tables.Add(altre.FillTable(SheetTipologiaNonPrevista));

        return ds;
    }
}
