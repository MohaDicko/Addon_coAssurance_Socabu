# Synthèse Call Fonctionnel — 28 décembre 2026

- **Participants** : Abib Baya (Consultant fonctionnel), Mohamed Dicko
- **Archive brute** : [Call_CoAssurance_SOCABU_2026-12-28.vtt](Call_CoAssurance_SOCABU_2026-12-28.vtt)

## Décisions & Ajustements
1. **Nettoyage UDF (`ORDR` / `OINV`)** :
   - Suppression des 5 UDF en doublon (`SOC_PROD`, `SOC_TYPAFF`, `SOC_TYPINT`, `SOC_GRPIND`, `SOC_PERIOD`).
   - Conservation des 3 champs coassurance (`U_SOC_COASS`, `U_SOC_TYPE`, `U_SOC_CONV`) + `U_SOC_ORDER`.
   - Abib Baya supprime les 3 anciens champs en majuscules (`AFF_COA`, `CONV`, `TYPE_CO`).
2. **Sinistres (`OSCL`)** :
   - Remplissage automatique des 3 champs coassurance depuis l'`ORDR` lors de la saisie du N° de Police.
   - Déclenchement sur *Claim Estimations* (ligne **Postée**) au clic sur *Finalize → Invoice*.
   - Tableau d'amortissement hors périmètre.
3. **Alignement technique des Règles Comptables (`@SOC_REG_COMPTA`)** :
   - **Série (`SERIE_SRC`)** : `ORDR.Series` est un code numérique (`95`, `96`, `97`, `98`, `99`...).
   - **Fréquence (`FREQUENCE`)** : `U_RenPeriod` stocke des codes numériques (`0` = Unique, `1` = Mensuel, `2` = Trimestriel, `3` = Annuel, `4` = Semestriel, `5` = Autre).
   - **Catégorie d'assurance (`CATEG_ASSUR`)** : lue depuis le groupe d'articles (`OITM` → `OITB.ItmsGrpNam`) de la garantie (`ItemCode`).
   - **Type de contrat (`TYPE_CONTRAT`)** : `U_IndGroup` (`Individual` / `Group`).
   - **Type d'affaire / Intermédiaire** : `U_BusinType` / `U_AgentTyp`.
   - **`NA`** = critère non pertinent (wildcard).
4. **Prochaine phase** : Émission périodique (après validation `ORDR` + `OSCL` + règles comptables).
