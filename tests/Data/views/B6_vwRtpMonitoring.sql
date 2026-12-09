/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Esecuzioni dei processi DATA del flusso RTP (ingestion mensile, calcolo trimestrale
                         dei documenti contabili) con stato. Codici di stato allineati all'Orchestratore
                         (0 Programmato, 1 Eseguito, 2 Eseguito senza dati, 3 Errore).
                         *** MOCK PF-1040 *** esecuzioni fittizie scritte nella vista.
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, pagina "Monitoring" RTP
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpMonitoring]
AS
SELECT
      CAST(e.tipologia_flusso AS nvarchar(20))   AS tipologia_flusso
    , CAST(CASE e.tipologia_flusso
            WHEN 'INGESTION' THEN N'Ingestion dati RTP'
            ELSE N'Calcolo Documenti Contabili RTP' END AS nvarchar(100)) AS tipologia_flusso_descrizione
    , CAST(e.[year] AS int)                       AS [year]
    , CAST(e.[month] AS int)                      AS [month]
    , CAST(e.data_inizio AS datetime2(0))         AS data_inizio
    , CAST(e.data_fine AS datetime2(0))           AS data_fine
    , CAST(e.stato AS smallint)                   AS stato
    , CAST(CASE e.stato
            WHEN 0 THEN N'Programmato'
            WHEN 1 THEN N'Eseguito'
            WHEN 2 THEN N'Eseguito senza dati'
            ELSE N'Errore' END AS nvarchar(50))   AS stato_descrizione
    , CAST(e.messaggio AS nvarchar(1000))         AS messaggio
FROM (VALUES
    -- tipologia,   anno, mese, inizio,                fine,                  stato, messaggio
      ('INGESTION',  2026, 10, '2026-11-05 02:00:00', '2026-11-05 02:41:12', 1, NULL)
    , ('INGESTION',  2026, 11, '2026-12-05 02:00:00', '2026-12-05 02:12:03', 3, N'Errore di lettura del flusso sorgente')
    , ('INGESTION',  2026, 11, '2026-12-06 02:00:00', '2026-12-06 02:38:47', 1, N'Riesecuzione')
    , ('INGESTION',  2026, 12, '2027-01-05 02:00:00', '2027-01-05 02:35:10', 1, NULL)
    , ('CALCOLO_DC', 2026, 12, '2027-01-10 03:00:00', '2027-01-10 03:22:54', 1, N'Trimestre 2026_4')
    , ('INGESTION',  2027, 1,  '2027-02-05 02:00:00', '2027-02-05 02:01:30', 2, N'Nessun dato per il mese')
    , ('INGESTION',  2027, 2,  '2027-03-05 02:00:00', '2027-03-05 02:44:02', 1, NULL)
    , ('INGESTION',  2027, 3,  '2027-04-05 02:00:00', NULL,                  0, NULL)
    , ('CALCOLO_DC', 2027, 3,  '2027-04-10 03:00:00', NULL,                  0, N'Trimestre 2027_1')
) AS e (tipologia_flusso, [year], [month], data_inizio, data_fine, stato, messaggio)
GO
