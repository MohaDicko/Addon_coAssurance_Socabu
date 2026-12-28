# Synthèse Call Fonctionnel — Gestion Coassurance SOCABU

- **Date du call** : 18 décembre 2026 (10h24 — 50m38s)
- **Participants** : Abib Baya (Consultant fonctionnel), Mohamed Dicko
- **Périmètre actuel** : Assurance de personnes uniquement (hors véhicules pour le moment).

---

## 1. Flux & Règles Métier Validées

### 1.1 Lien Commande (`ORDR`) ↔ Convention (`@SOC_CONV`)
- Lors de la liaison d'une Convention (`U_SOC_CONV`) sur une commande (`ORDR`), le type de coassurance (`U_SOC_TYPE`) est déduit automatiquement :
  - `Apéritrice = OUI` (SOCABU propriétaire de l'affaire) → **Cédée**
  - `Apéritrice = NON` → **Acceptée**
- Contrôle de validité de la Convention : Statut `Actif`, `DateDebut <= DocDate <= DateFin`, somme des quote-parts = 100 %, pas de doublon de coassureur, une seule apéritrice.
- Sélection des coassureurs dans `@SOC_CONV_L` depuis `OCRD` (groupe assureurs) avec remplissage automatique de `U_COMPAGNIE` (`CardName`).

### 1.2 Formules de Calcul des Quote-Parts
- **Cas 1 : SOCABU Apéritrice = OUI (Cédée)** :
  - Le montant du document représente **100 %** de l'affaire.
  - Part SOCABU = `Montant * QP_SOCABU`.
  - Part Coassureur = `Montant * QP_Coassureur`.
  - **Commission d'apérition** perçue par SOCABU = `Prime_Coassureur * Taux_Aperition`.
- **Cas 2 : SOCABU Apéritrice = NON (Acceptée)** :
  - Le montant saisi sur le document représente **la part SOCABU uniquement**.
  - Base 100 % reconstituée par règle de 3 : `Base_100 = Montant / QP_SOCABU`.
  - Part Coassureur = `Base_100 * QP_Coassureur`.
  - **Frais d'apérition** payés par SOCABU à l'apéritrice = `Prime_SOCABU * Taux_Aperition` (frais d'acquisition).
- **Commissions intermédiaires** : somme de la colonne `U_MNT_COMM` sur les lignes du document, puis même logique de répartition selon `Apéritrice = OUI / NON`.

### 1.3 Déclencheurs & Mise à jour de la Convention
1. **Commande client (`ORDR`)** : bouton *Finalize* (`btnFin`).
2. **Sinistre / Service Après-Vente (`OSCL`)** : table Estimations, ligne avec statut **Postée**, bouton *Finalize Invoice* (`btnFinInv`), liaison via `N° Police`.
3. **Émission périodique (`OINV`)** : module externe déjà développé ; génération/annulation de factures (`FAC-LFH`) avec reprise des mêmes calculs sur le montant de facture et les commissions.
- **Mise à jour `@SOC_CONV` / `@SOC_CONV_L`** : à chaque exécution, alimenter `U_SERIE`, `U_ID_CONTRAT`, `U_NUM_POLICE` et cumuler les montants calculés (primes, apérition, commissions, sinistres).
- **Blocage anti-double comptabilisation** (`@SOC_COASS_LOG`) : bloquer toute re-finalisation sur la même police + même ID contrat + même série (ou même ligne d'estimation).

### 1.4 Comptabilisation (`@SOC_REG_COMPTA`)
- Génération atomique (transaction DI API) des écritures au journal (`OJDT`) selon les 8 règles (`PRIME`, `COMMISSIONINTERMEDIAIRE`, `COMMISSION-FraisAPERITION`, `PRESTATION` × `Apéritrice OUI/NON`) et les critères documentaires (série, garantie, fréquence, catégorie d'assurance, Individuel/Groupe).

---

## 2. Points en attente de confirmation client / consultant
- Manuel d'utilisation / PowerPoint du module **Émission périodique** (attendu d'Abib Baya).
- Confirmation des `FormTypeEx` et `ItemUID` du vertical assurance dans `UI/UiConfig.cs` (`[A CONFIRMER]`).
- Compilation avec les DLL SAP B1 (`SAPbobsCOM.dll`, `SAPbouiCOM.dll`) et test bout-en-bout sur base de test SAP B1.
