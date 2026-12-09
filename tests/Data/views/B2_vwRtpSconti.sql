/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Listino degli sconti RTP (adesione PSP pagoPA e Altri, fasce TSP).
                         *** MOCK PF-1040 *** valori dal documento dei requisiti PF-911, scritti nella vista.
                         Fasce TSP nella lettura "da 6 a 10" / "da 11 a 15" del deck (punto aperto Q6).
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, pagina "Scontistiche" RTP
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpSconti]
AS
SELECT
      CAST(s.tipologia_sconto AS nvarchar(20))     AS tipologia_sconto
    , CAST(s.descrizione AS nvarchar(255))         AS descrizione
    , CAST(s.anno AS int)                          AS anno
    , CAST(s.sp_aggregati_da AS int)               AS sp_aggregati_da
    , CAST(s.sp_aggregati_a AS int)                AS sp_aggregati_a
    , CAST(s.percentuale AS decimal(5, 2))         AS percentuale
    , CAST(s.note AS nvarchar(500))                AS note
FROM (VALUES
    -- tipologia,   descrizione,                              anno, da,   a,    perc,  note
      ('PSP_PAGOPA', N'Sconto adesione canone PSP pagoPA',    2027, NULL, NULL, 50.00, N'Applicato ai canoni 2027')
    , ('ALTRI',      N'Sconto adesione canone Altri',         2027, NULL, NULL, 50.00, N'Applicato ai canoni 2027')
    , ('TSP',        N'Sconto TSP 2 SP debitori aggregati',   NULL, 2,    2,    3.00,  NULL)
    , ('TSP',        N'Sconto TSP 3 SP debitori aggregati',   NULL, 3,    3,    5.00,  NULL)
    , ('TSP',        N'Sconto TSP 4 SP debitori aggregati',   NULL, 4,    4,    7.00,  NULL)
    , ('TSP',        N'Sconto TSP 5 SP debitori aggregati',   NULL, 5,    5,    10.00, NULL)
    , ('TSP',        N'Sconto TSP da 6 a 10 SP aggregati',    NULL, 6,    10,   15.00, NULL)
    , ('TSP',        N'Sconto TSP da 11 a 15 SP aggregati',   NULL, 11,   15,   20.00, NULL)
    , ('TSP',        N'Sconto TSP da 16 SP aggregati',        NULL, 16,   NULL, 20.00, N'Pricing totale calcolato sui TOP 15 SP in base al pricing adesione diretta, scontato del 20%')
) AS s (tipologia_sconto, descrizione, anno, sp_aggregati_da, sp_aggregati_a, percentuale, note)
GO
