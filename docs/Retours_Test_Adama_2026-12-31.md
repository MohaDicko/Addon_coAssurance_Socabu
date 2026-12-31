# Retours Test Coassurance SOCABU — Adama Guindo (31/12/2026)

## 1. ORDR (Commande client)
- Ne pas recréer les 5 UDF en doublon (`SOC_PROD`, `SOC_TYPAFF`, `SOC_TYPINT`, `SOC_GRPIND`, `SOC_PERIOD`) — *déjà retirés du code dans `6ac5f6e`, à nettoyer sur la base de test*.
- Champ `SOC_CONV` : faciliter la sélection via liaison vers la Convention (CFL / UDO).
- Ajouter un contrôle bloquant à l'enregistrement/mise à jour de l'`ORDR` si `Affaire en coassurance = OUI` et que `Type de coassurance` ou `Convention` est vide.
- **Blocage critique HANA** : `SalesOrder:CreateInvoice()` échoue avec :
  `invalid number: not a valid number string 'SOC_REG_COMPTA' at implicit type conversion`
  → Cause : `ManageSeries = tYES` sur l'UDO `SOC_REG_COMPTA` insère `'SOC_REG_COMPTA'` dans `NNM1.ObjectCode` / `ONNM.ObjectCode`, ce qui fait planter les requêtes SQL sans quotes du vertical lors de `CreateInvoice()`.

## 2. OSCL (Sinistres)
- Non testable tant que la finalisation du contrat (`CreateInvoice`) est bloquée.

## 3. Convention (`SOC_CONV`)
- Supprimer les champs d'en-tête redondants (`NUM_POLICE`, `MNT_PRIME_SOC`, `MNT_APER_SOC`, `MNT_SIN_SOC`, `COMM_INT_SOC`) car gérés au niveau des lignes.
- Déclencher tous les contrôles aussi bien à la **création** qu'à la **mise à jour**.
- Contrôle QP = 100 % (`QP SOCABU + QP Coassureurs = 100 %`).
- Rendre `Nom convention` obligatoire.
- Rendre `Date début` et `Date fin` obligatoires, avec `Date fin >= Date début`.
- Bloquer les doublons de coassureur.
- Forcer la présence d'un apériteur unique.
- Auto-remplir `Compagnie` à la saisie du `Code coassureur`.

## 4. Règles Comptables
- Besoin de clarifications fonctionnelles supplémentaires.
