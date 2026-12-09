/*
  Data creazione:        30/11/2026
  Data ultima modifica:  30/11/2026
  Descrizione:           Listino dei canoni RTP per tipologia di contratto (fasce, fisso, fee).
                         *** MOCK PF-1040 *** valori dal documento dei requisiti PF-911, scritti nella vista.
                         Il canone CR è 3.000 EUR come nel md dei requisiti (il deck dice 4.000: punto aperto Q6).
                         NON rilasciare in UAT/PROD.
  Target utilizzo:       Portale Fatturazione BE, pagina "Canone" RTP
  Versione:              0.1-mock
*/
CREATE OR ALTER VIEW [be].[vwRtpCanoni]
AS
SELECT
      CAST(l.tipologia_contratto AS nvarchar(20))  AS tipologia_contratto
    , CAST(l.componente AS nvarchar(20))           AS componente
    , CAST(l.descrizione AS nvarchar(255))         AS descrizione
    , CAST(l.trx_da AS bigint)                     AS trx_da
    , CAST(l.trx_a AS bigint)                      AS trx_a
    , CAST(l.importo AS decimal(18, 4))            AS importo
    , CAST(l.unita AS nvarchar(20))                AS unita
    , CAST('2026-01-01' AS date)                   AS data_inizio_validita
    , CAST(NULL AS date)                           AS data_fine_validita
FROM (VALUES
    -- tipologia,   componente, descrizione,                                   da,        a,          importo,  unita
      ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 1',                     0,         500000,     500,      'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 2',                     500001,    1000000,    1000,     'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 3',                     1000001,   5000000,    2000,     'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 4',                     5000001,   10000000,   3000,     'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 5',                     10000001,  15000000,   4000,     'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 6',                     15000001,  20000000,   5000,     'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 7',                     20000001,  30000000,   6200,     'MESE')
    , ('PSP_PAGOPA', 'FASCIA', N'Canone mensile fascia 8',                     30000001,  999000000,  7500,     'MESE')
    , ('ALTRI',      'FISSO',  N'Canone mensile flat',                         NULL,      NULL,       3000,     'MESE')
    , ('ALTRI',      'FEE',    N'Fee per RTP oltre le 100.000 RTP gestite',    100001,    NULL,       0.005,    'RTP')
    , ('CR',         'FISSO',  N'Canone mensile accesso Consultazione Repository', NULL,  NULL,       3000,     'MESE')
) AS l (tipologia_contratto, componente, descrizione, trx_da, trx_a, importo, unita)
GO
