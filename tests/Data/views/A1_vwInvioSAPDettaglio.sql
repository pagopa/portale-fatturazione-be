/*
  Data creazione:        27/10/2026
  Data ultima modifica:  02/12/2026
  Descrizione:           1.1 Visualizza il dettaglio delle fatture emesse nella pagina Invio a SAP.
                         1.2 l'ultimo invio di ogni fattura si cerca con OUTER APPLY TOP (1) invece che
                                con ROW_NUMBER, cosi' i filtri su anno/mese/tipologia/stato arrivano a FattureTestata
                                e usano IX_FattureTestata_Periodo_Tipologia. Stesse colonne e stesse righe della 1.1.
                         1.3 Esclusione fatture con importo <= 0; esclusione fatture ente PagoPA
                         1.4 Esclusione dei processi in errore da pfw.RegistrioInvioSAP
  Target utilizzo:       Pagina Invio a SAP
  Versione:              1.4
*/
-- Copia della vista di UAT (script del 03/12/2026 12:34): unica differenza CREATE OR ALTER al posto di CREATE,
-- perche' il seed deve poterla riapplicare.
CREATE OR ALTER VIEW [be].[vwInvioSAPDettaglio]
AS
    SELECT
        ft.IdFattura, ft.FkIdTipoDocumento, ft.FkTipologiaFattura, ft.FkIdEnte,
        e.[description] AS RagioneSociale, ft.DataFattura, ft.IdentificativoFattura,
        ft.TotaleFattura, ft.AnnoRiferimento, ft.MeseRiferimento,
        ft.CausaleFattura, ft.CodiceContratto, ft.IdDocumento,
        ft.DataDocumento, ft.Progressivo, ft.FatturaInviata,
        ft.Semestre, ft.FaseFatturazione,
        ui.dataCompletamento AS DataUltimaGenerazione,
        ui.nomeFile          AS NomeFile,
        (
            SELECT d.Nota
              FROM pfw.DettaglioInvioSAP AS d
              INNER JOIN pfw.RegistroInvioSAP AS rsap
                ON rsap.batchId = d.FkBatchId
             WHERE d.FkIdFattura = ft.IdFattura
                AND Stato = 'COMPLETATO'        -- recupero l'ultima esecuzione del processo con stato Completato
             ORDER BY d.FkBatchId
             FOR JSON PATH, INCLUDE_NULL_VALUES
        ) AS NoteInvio
    FROM pfd.FattureTestata AS ft
    INNER JOIN pfd.Enti AS e
        ON e.InternalIstitutionId = ft.FkIdEnte
    OUTER APPLY                                     -- ultimo invio della fattura (NULL se mai inviata)
    (
        SELECT TOP (1) rsap.dataCompletamento, rsap.nomeFile
          FROM pfw.DettaglioInvioSAP AS dsap
          INNER JOIN pfw.RegistroInvioSAP AS rsap
             ON rsap.batchId = dsap.FkBatchId
         WHERE dsap.FkIdFattura = ft.IdFattura
            AND Stato = 'COMPLETATO'                -- recupero l'ultima esecuzione del processo con stato Completato
         ORDER BY rsap.dataCompletamento DESC, rsap.batchId DESC
    ) AS ui
    WHERE
    ft.TotaleFattura > 0                                        -- Fatture con importo maggiore di zero
    AND ft.FkIdEnte <> '4a4149af-172e-4950-9cc8-63ccc9a6d865'   -- esclusione fatture di PagoPa
    AND NOT EXISTS
    (
        SELECT 1
          FROM cfg.GestioneFatture gf
         WHERE gf.FkIdFattura = ft.IdFattura
           AND gf.Stato IN (0, 3)
    );
GO
