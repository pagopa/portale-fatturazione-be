namespace PortaleFatture.BE.Infrastructure.Common.RTP.Common;

/// <summary>
/// Periodo di riferimento dei report RTP (PF-1040): risoluzione in SQL dell'anno e del mese di una vista,
/// e intervallo di date di un anno o di un mese per i listini con validità.
/// </summary>
public static class RtpPeriodo
{
    /// <summary>
    /// Risolve il periodo nelle variabili @anno e @mese sulla vista data: anno assente = ultimo anno della
    /// vista, mese assente = ultimo mese di quell'anno. La vista deve avere le colonne [year] e [month].
    /// </summary>
    /// <param name="vista">Il nome qualificato della vista, es. <c>[be].[vwRtpCanoniApplicati]</c>.</param>
    /// <returns>Le DECLARE di @anno e @mese (parametri @Year e @Month, facoltativi).</returns>
    public static string Declare(string vista) =>
        $" DECLARE @anno int = COALESCE(@Year, (SELECT MAX([year]) FROM {vista}));" +
        $" DECLARE @mese int = COALESCE(@Month, (SELECT MAX([month]) FROM {vista} WHERE [year] = @anno));";

    /// <summary>
    /// Intervallo di date coperto da un anno o da un mese, estremi inclusi.
    /// </summary>
    /// <param name="year">L'anno; null = nessun intervallo.</param>
    /// <param name="month">Il mese (1-12); null = tutto l'anno.</param>
    /// <param name="intervallo">Primo e ultimo giorno del periodo; null se l'anno è assente.</param>
    /// <returns>false se anno o mese sono fuori dominio (nessun periodo possibile), true altrimenti.</returns>
    public static bool TryIntervallo(int? year, int? month, out (DateTime Inizio, DateTime Fine)? intervallo)
    {
        intervallo = null;
        if (!year.HasValue)
            return true;
        if (year < 1 || year > 9999 || month is < 1 or > 12)
            return false;

        var inizio = new DateTime(year.Value, month ?? 1, 1);
        var fine = month.HasValue ? inizio.AddMonths(1).AddDays(-1) : new DateTime(year.Value, 12, 31);
        intervallo = (inizio, fine);
        return true;
    }
}
