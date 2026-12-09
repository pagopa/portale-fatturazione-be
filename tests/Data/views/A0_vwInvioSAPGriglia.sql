/*
  Data creazione:        27/10/2026
  Data ultima modifica:  27/11/2026
  Descrizione:
                         1.0 Visualizza i gruppi delle fatture emesse nella pagina Invio a SAP, esclude le fatture in Gestione Fatture
                         1.1 Esclusione fatture con importo <= 0; esclusione fatture ente PagoPA
  Target utilizzo:       Pagina Invio a SAP
  Versione:              1.1
*/
-- Copia della vista di UAT (script del 03/12/2026 12:35): unica differenza CREATE OR ALTER al posto di CREATE,
-- perche' il seed deve poterla riapplicare.

CREATE OR ALTER VIEW [be].[vwInvioSAPGriglia]
AS

WITH cte_fattureEmesse AS (
    SELECT
         ft.[FkTipologiaFattura]    AS TipologiaFattura
        ,ft.FatturaInviata            AS StatoFattura        -- Lo stato della fattura è sempre preso da pfd.FattureTestata
        ,ft.AnnoRiferimento            AS Anno
        ,ft.MeseRiferimento            AS Mese
        ,ft.TotaleFattura            AS TotaleFattura
    FROM pfd.FattureTestata ft
    WHERE
    ft.TotaleFattura > 0                                        -- Fatture con importo maggiore di zero
    AND ft.FkIdEnte <> '4a4149af-172e-4950-9cc8-63ccc9a6d865'    -- esclusione fatture di PagoPa
    AND NOT EXISTS (                                            -- Esclusione delle fatture presenti in Gestione Fatture
        SELECT 1
        FROM cfg.GestioneFatture gf
        WHERE gf.FkIdFattura = ft.IdFattura
            AND gf.Stato IN (0, 3)                        -- Esclusione delle fatture Posticipate oppure Eliminate
    )
)
SELECT
     TipologiaFattura        AS [TipologiaFattura]
    ,StatoFattura            AS [StatoFattura]
    ,COUNT(*)                AS [NumeroFatture]
    ,Anno                    AS [Anno]
    ,Mese                    AS [Mese]
    ,SUM(TotaleFattura)        AS [Importo Totale]
FROM cte_fattureEmesse
GROUP BY TipologiaFattura, StatoFattura, Anno, Mese

GO
