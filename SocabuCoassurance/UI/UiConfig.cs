namespace Socabu.Coassurance.UI
{
    /// <summary>
    /// Identifiants UI API centralisés (FormTypeEx et ItemUID).
    /// Adapter les constantes marquées [A CONFIRMER] aux IDs exacts du vertical assurance.
    /// </summary>
    internal static class UiConfig
    {
        // FormTypes standards SAP B1
        public const string FormOrdr = "139";          // Commande client (Police)
        public const string FormOinv = "133";          // Facture client
        public const string FormOscl = "60110";        // Appel de service (Claim)

        // FormTypes UDO / Vertical [A CONFIRMER]
        public const string FormConvention = "UDO_FT_SOC_CONV";
        public const string FormClaimEstimations = "60110";
        public const string FormEmissionPeriodique = "133";

        // ItemUIDs des boutons déclencheurs [A CONFIRMER]
        public const string BtnOrdrFinalize = "btnFin";          // Bouton Finalize sur ORDR
        public const string BtnClaimFinalizeInv = "btnFinInv";   // Bouton Finalize Invoice sur Claim Estimations
        public const string BtnEmissionGen = "btnGenFac";        // Bouton Générer factures
        public const string BtnEmissionAnnul = "btnAnnFac";      // Bouton Annuler factures
        public const string BtnSapOkAdd = "1";                   // Bouton Créer / OK standard SAP
        public const string BtnSapCancelClose = "2";             // Bouton Annuler / Fermer standard SAP

        // ItemUIDs des champs UDF Side Menu
        public const string UdfCoass = "U_SOC_COASS";
        public const string UdfType = "U_SOC_TYPE";
        public const string UdfConv = "U_SOC_CONV";
        public const string UdfOrder = "U_SOC_ORDER";

        // ItemUIDs spécifiques Claim Estimations [A CONFIRMER]
        public const string MatrixClaimEstim = "mtxEstim";
        public const string ColClaimStatus = "Status";
        public const string ColClaimCodeEstim = "TypeCode";
        public const string ColClaimMontant = "MntEstim";
        public const string TxtClaimPolice = "U_POLICE";
    }
}
