-- be.vwGestioneFattureFormAnniMesi: combinazioni tipologia/anno/mese/azione ammesse in Gestione Fatture
-- (form Elimina/Posticipa) e nel campo fattura.azione di POST api/fatture (PF-1003).
-- DDL reale v1.3 di DATA (estratta da UAT il 26/11/2026), con CREATE OR ALTER al posto di CREATE.
-- Dalla v1.2 le finestre NON dipendono piu' da GETDATE() ma dall'ultima REL di pfd.RelTestata per
-- tipologia (MAX(year), poi MAX(month) di quell'anno): la finestra parte dal mese SUCCESSIVO.
--   Anticipo, Acconto, Primo Saldo -> dall'ultima REL PRIMO SALDO + 1 fino a dicembre dell'anno prossimo
--   Secondo Saldo                  -> dall'ultima REL SECONDO SALDO + 1 fino a dicembre dell'anno prossimo
--   Var. Semestrale, Sem. Sospesi  -> 12 mesi dall'ultima REL della propria tipologia + 1
-- Una tipologia senza REL non ha finestra. Il MAX e' sull'INTERA tabella: una REL inserita da un test per
-- qualunque ente sposta la finestra di tutti (v. FattureAzioneTestData).
-- Colonna tipologia_fattura in Title Case ('Secondo Saldo'): il confronto con i valori uppercase funziona
-- perche' la collation e' case-insensitive.
/*
  Data creazione:        30/06/2026
  Data ultima modifica:  25/11/2026
  Descrizione:           1.0 Anni e Mesi per ogni tipologia fattura da mostrare in Gestione Fatture
                         1.2 Nuova logica di eliminazione e posticipazione basata sulle rel, applicata sia nella pagina Documenti Emessi che nel form Gestione fatture
                         1.3 Visualizzazione dei 12 mesi per tipologie Var. Semestrale e Sem. Sospesi
  Target utilizzo:       Form Elimina/Posticipa della pagina PF "GestioneFatture"
  Versione:              1.3
*/
CREATE OR ALTER VIEW [be].[vwGestioneFattureFormAnniMesi] AS
WITH
--------- OTTENGO MAX ANNO/MESE ---------
rel_primo_saldo AS (
SELECT TOP(1) DATEFROMPARTS(MAX(year),MAX(month),1) as d
    FROM pfd.RelTestata
    where TipologiaFattura = 'PRIMO SALDO'
    group by year
    order by year desc
)
,rel_secondo_saldo AS (
SELECT TOP(1) DATEFROMPARTS(MAX(year),MAX(month),1) as d
    FROM pfd.RelTestata
    where TipologiaFattura = 'SECONDO SALDO'
    group by year
    order by year desc
)
,rel_var_semestrale AS (
SELECT TOP(1) DATEFROMPARTS(MAX(year),MAX(month),1) as d
    FROM pfd.RelTestata
    where TipologiaFattura = 'VAR. SEMESTRALE'
    group by year
    order by year desc
)
,rel_sem_sospesi AS (
SELECT TOP(1) DATEFROMPARTS(MAX(year),MAX(month),1) as d
    FROM pfd.RelTestata
    where TipologiaFattura = 'SEM. SOSPESI'
    group by year
    order by year desc
)
--------- CALCOLO FINO AL PROSSIMO ANNO ---------
,mesi_anticipo AS (
    SELECT DATEADD(MONTH, 1, d) as d FROM rel_primo_saldo
    UNION ALL
    SELECT DATEADD(MONTH, 1, d)
    FROM mesi_anticipo
    WHERE d < DATEFROMPARTS(YEAR(GETDATE()) + 1, 12, 1)
),
mesi_acconto AS (
    SELECT DATEADD(MONTH, 1, d) as d FROM rel_primo_saldo
    UNION ALL
    SELECT DATEADD(MONTH, 1, d)
    FROM mesi_acconto
    WHERE d < DATEFROMPARTS(YEAR(GETDATE()) + 1, 12, 1)
),
mesi_primo_saldo AS (
    SELECT DATEADD(MONTH, 1, d) as d FROM rel_primo_saldo
    UNION ALL
    SELECT DATEADD(MONTH, 1, d)
    FROM mesi_primo_saldo
    WHERE d < DATEFROMPARTS(YEAR(GETDATE()) + 1, 12, 1)
),
mesi_secondo_saldo AS (
    SELECT DATEADD(MONTH, 1, d) as d FROM rel_secondo_saldo
    UNION ALL
    SELECT DATEADD(MONTH, 1, d)
    FROM mesi_secondo_saldo
    WHERE d < DATEFROMPARTS(YEAR(GETDATE()) + 1, 12, 1)
),
mesi_var_semestrale AS
    (SELECT   DATEADD(MONTH, 1, d)  AS d,
              DATEADD(MONTH, 12, d) AS fine
       FROM         rel_var_semestrale
       UNION ALL
       SELECT   DATEADD(MONTH, 1, d), fine
       FROM         mesi_var_semestrale
       WHERE     d < fine),
mesi_sem_sospesi AS
    (SELECT   DATEADD(MONTH, 1, d)  AS d,
              DATEADD(MONTH, 12, d) AS fine
       FROM         rel_sem_sospesi
       UNION ALL
       SELECT   DATEADD(MONTH, 1, d), fine
       FROM         mesi_sem_sospesi
       WHERE     d < fine),
tutte_tipologie_fattura AS (
SELECT
    CAST('Anticipo' AS varchar(30)) AS tipologia_fattura,
    YEAR(d) AS anno,
    MONTH(d) AS mese,
    CAST('ELIMINA' AS varchar(20)) AS Azione
FROM mesi_anticipo

UNION ALL

SELECT
    CAST('Acconto' AS varchar(30)) AS tipologia_fattura,
    YEAR(d) AS anno,
    MONTH(d) AS mese,
    CAST('ELIMINA' AS varchar(20)) AS Azione
FROM mesi_acconto

UNION ALL

SELECT
    CAST('Primo Saldo' AS varchar(30)) AS tipologia_fattura,
    YEAR(d) AS anno,
    MONTH(d) AS mese,
    CAST('POSTICIPA' AS varchar(20)) AS Azione
FROM mesi_primo_saldo

UNION ALL

SELECT
    CAST('Secondo Saldo' AS varchar(30)) AS tipologia_fattura,
    YEAR(d) AS anno,
    MONTH(d) AS mese,
    CAST('POSTICIPA' AS varchar(20)) AS Azione
FROM mesi_secondo_saldo

UNION ALL

SELECT
    CAST('Var. Semestrale' AS varchar(30)) AS tipologia_fattura,
    YEAR(d) AS anno,
    MONTH(d) AS mese,
    CAST('POSTICIPA' AS varchar(20)) AS Azione
FROM mesi_var_semestrale

UNION ALL

SELECT
    CAST('Sem. Sospesi' AS varchar(30)) AS tipologia_fattura,
    YEAR(d) AS anno,
    MONTH(d) AS mese,
    CAST('POSTICIPA' AS varchar(20)) AS Azione
FROM mesi_sem_sospesi
)
select
[tipologia_fattura],
[anno],
[mese],
[Azione]
from tutte_tipologie_fattura
