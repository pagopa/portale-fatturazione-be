

/*
  Data creazione:        28/10/2026
  Data ultima modifica:  03/12/2026
  Descrizione:
                         1.0 Visualizza tutte le fatture re-inviate con relativo batch completato
                         1.1 Esclusione delle fatture con importo <= 0; esclusione fatture ente PagoPA
                         1.2 Una riga per invio COMPLETATO: DataFattura, Progressivo, NumeroDocStorno e Nota
                             dell'invio (pfw.DettaglioInvioSAP); tolto ConteggioInvio
  Target utilizzo:       Download report fatture re-inviate Pagina Invio a SAP
  Versione:              1.2
*/
-- Copia della vista di UAT (script del 03/12/2026 12:35; l'intestazione di UAT dice ancora 1.1): unica differenza
-- CREATE OR ALTER al posto di ALTER, perche' il seed parte da un DB vuoto.

CREATE OR ALTER VIEW [be].[vwInvioSAPReportFattureReInviate]
AS

-- per calcolare quelle reinviate
WITH cte_fattureReInviate AS (

    SELECT
        d.FkIdFattura
        ,count(d.FkIdFattura) as ConteggioInvio
    FROM pfw.DettaglioInvioSAP d
        INNER JOIN pfw.RegistroInvioSAP r
            ON r.BatchId = d.FkBatchId
    WHERE
        r.Stato = 'COMPLETATO'
        AND r.DataCompletamento IS NOT NULL
    GROUP BY d.FkIdFattura
    HAVING count(d.FkIdFattura) > 1
)
, cte_fatture AS (
    SELECT
        ft.IdFattura
        ,ft.FkIdTipoDocumento
        ,ft.FkTipologiaFattura
        ,ft.FkIdEnte
        ,e.description AS [RagioneSociale]
        ,d.DataFattura
        ,CAST(ft.TotaleFattura AS decimal(10,2)) AS TotaleFattura
        ,ft.AnnoRiferimento
        ,ft.MeseRiferimento
        ,d.Progressivo
        ,d.NumeroDocStorno
        --,fr.ConteggioInvio
        ,d.Nota
        FROM pfw.DettaglioInvioSAP d
        INNER JOIN pfw.RegistroInvioSAP r ON r.BatchId = d.FkBatchId
        INNER JOIN pfd.FattureTestata ft ON d.FkIdFattura = ft.IdFattura
        INNER JOIN cte_fattureReInviate fr ON fr.FkIdFattura = ft.IdFattura
        INNER JOIN pfd.Enti e ON e.InternalIstitutionId = ft.FkIdEnte
    WHERE
        r.Stato = 'COMPLETATO'
        AND r.DataCompletamento IS NOT NULL AND
        ft.TotaleFattura > 0 -- Fatture con importo maggiore di zero
        AND ft.FkIdEnte <> '4a4149af-172e-4950-9cc8-63ccc9a6d865' -- esclusione fatture di PagoPa
)
SELECT
         IdFattura            AS IdFattura
        ,FkIdTipoDocumento    AS TipoDocumento
        ,FkTipologiaFattura    AS TipologiaFattura
        ,FkIdEnte            AS IdEnte
        ,RagioneSociale        AS RagioneSociale
        ,DataFattura        AS DataFattura
        ,TotaleFattura        AS TotaleFattura
        ,AnnoRiferimento    AS AnnoRiferimento
        ,MeseRiferimento    AS MeseRiferimento
        ,Progressivo        AS Progressivo
        ,NumeroDocStorno    AS NumeroDocStorno
        ,Nota            AS Note
FROM cte_fatture

GO
