using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SAPbobsCOM;
using Socabu.Coassurance.Data;
using Socabu.Coassurance.Services;

namespace Socabu.Coassurance
{
    /// <summary>
    /// Crée de manière idempotente les UDT, UDO et UDF nécessaires à la gestion de la coassurance SOCABU.
    /// </summary>
    internal class MetadataSetup
    {
        private readonly Company _co;
        private readonly SAPbouiCOM.Application _app;

        public MetadataSetup(Company co, SAPbouiCOM.Application app)
        {
            _co = co;
            _app = app;
        }

        private HashSet<string> _existingFields;

        public void Run()
        {
            using (DiagnosticLogger.Measure("MetadataSetup", "Run()", 3000))
            {
                _existingFields = LoadExistingFields();
                SetupConventionMetadata();
                SetupAccountingRulesMetadata();
                SetupTraceabilityTable();
                SetupStandardDocumentFields();
            }
        }

        private void SetupConventionMetadata()
        {
            // En-tête Convention de Coassurance
            AddTable("SOC_CONV", "Convention de Coassurance", BoUTBTableType.bott_Document);
            AddField("@SOC_CONV", "CODE_CONV", "Code Convention", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_CONV", "NOM_CONV", "Nom Convention", BoFieldTypes.db_Alpha, 150);
            AddField("@SOC_CONV", "QP_COMP", "Quote-part SOCABU (%)", BoFieldTypes.db_Float, 10, BoFldSubTypes.st_Percentage);
            AddField("@SOC_CONV", "APERITRICE", "SOCABU Apéritrice", BoFieldTypes.db_Alpha, 5,
                validValues: new[] { "-", "OUI", "NON" }, defaultValue: "-");
            AddField("@SOC_CONV", "TAUX_APER", "Frais/Commission apérition (%)", BoFieldTypes.db_Float, 10, BoFldSubTypes.st_Percentage);
            AddField("@SOC_CONV", "DATE_DEB", "Date Début", BoFieldTypes.db_Date, 10);
            AddField("@SOC_CONV", "DATE_FIN", "Date de Fin", BoFieldTypes.db_Date, 10);
            AddField("@SOC_CONV", "STATUT", "Statut", BoFieldTypes.db_Alpha, 20,
                validValues: new[] { "Actif", "Inactif", "Interrompu" }, defaultValue: "Actif");
            AddField("@SOC_CONV", "NUM_POLICE", "N° Police", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_CONV", "MNT_PRIME_SOC", "Quote-part prime SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV", "MNT_APER_SOC", "Frais/Comm apérition SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV", "MNT_SIN_SOC", "Quote-part sinistre SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV", "COMM_INT_SOC", "Commission intermédiaire SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);

            // Lignes Coassureurs
            AddTable("SOC_CONV_L", "Convention Coassureurs", BoUTBTableType.bott_DocumentLines);
            AddField("@SOC_CONV_L", "CODE_COASS", "Code Coassureur", BoFieldTypes.db_Alpha, 15,
                linkedSystemObject: UDFLinkedSystemObjectTypesEnum.ulBusinessPartners);
            AddField("@SOC_CONV_L", "COMPAGNIE", "Compagnie", BoFieldTypes.db_Alpha, 100);
            AddField("@SOC_CONV_L", "APERITRICE", "Apéritrice", BoFieldTypes.db_Alpha, 5,
                validValues: new[] { "NON", "OUI" }, defaultValue: "NON");
            AddField("@SOC_CONV_L", "QP_COASS", "Quote-part Coassureur (%)", BoFieldTypes.db_Float, 10, BoFldSubTypes.st_Percentage);
            AddField("@SOC_CONV_L", "SERIE", "Série", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_CONV_L", "ID_CONTRAT", "ID du Contrat", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_CONV_L", "NUM_POLICE", "N° Police", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_CONV_L", "PRIME_SOC", "Quote-part Prime SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "PRIME_COASS", "Quote-part Prime Coassureur", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "COMM_APER", "Commission d'apérition", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "FRAIS_APER", "Frais d'apérition", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "COMM_INT_SOC", "Comm intermédiaire SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "COMM_INT_COASS", "Comm intermédiaire Coassureur", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "SIN_SOC", "Montant Sinistre SOCABU", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);
            AddField("@SOC_CONV_L", "SIN_COASS", "Montant Sinistre Coassureur", BoFieldTypes.db_Float, 19, BoFldSubTypes.st_Sum);

            RegisterUdo("SOC_CONV", "Convention de Coassurance", BoUDOObjType.boud_Document, "SOC_CONV", "SOC_CONV_L",
                new[] { "DocEntry", "DocNum", "U_CODE_CONV", "U_NOM_CONV", "U_NUM_POLICE", "U_STATUT" });
        }

        private void SetupAccountingRulesMetadata()
        {
            // Règles de comptabilisation (DocEntry 1 à 8)
            AddTable("SOC_REG_COMPTA", "Règles Comptables Coassurance", BoUTBTableType.bott_Document);
            AddField("@SOC_REG_COMPTA", "TYPE_REGLE", "Type Règle", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_REG_COMPTA", "ACTIF", "Actif", BoFieldTypes.db_Alpha, 5,
                validValues: new[] { "OUI", "NON" }, defaultValue: "OUI");
            AddField("@SOC_REG_COMPTA", "APERITRICE", "Apéritrice", BoFieldTypes.db_Alpha, 5,
                validValues: new[] { "OUI", "NON" }, defaultValue: "OUI");
            AddField("@SOC_REG_COMPTA", "DESC_REGLE", "Description", BoFieldTypes.db_Alpha, 200);

            AddTable("SOC_REG_COMPTA_L", "Lignes Règles Comptables", BoUTBTableType.bott_DocumentLines);
            AddField("@SOC_REG_COMPTA_L", "TYPE_AFFAIRE", "Type d'affaire", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_REG_COMPTA_L", "SERIE_SRC", "Série Source", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_REG_COMPTA_L", "GARANTIE", "Garantie", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_REG_COMPTA_L", "FREQUENCE", "Fréquence", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_REG_COMPTA_L", "CATEG_ASSUR", "Catégorie d'assurance", BoFieldTypes.db_Alpha, 60);
            AddField("@SOC_REG_COMPTA_L", "TYPE_OP", "Type d'Opération", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_REG_COMPTA_L", "TYPE_CONTRAT", "Type de Contrat", BoFieldTypes.db_Alpha, 40);
            AddField("@SOC_REG_COMPTA_L", "CODE_JE", "Code JE", BoFieldTypes.db_Alpha, 20);
            AddField("@SOC_REG_COMPTA_L", "TYPE_INTERM", "Type Intermédiaire", BoFieldTypes.db_Alpha, 80);
            AddField("@SOC_REG_COMPTA_L", "CODE_ESTIM", "Code Estimation", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_REG_COMPTA_L", "SENS_DC", "Débit/Crédit", BoFieldTypes.db_Alpha, 10);
            AddField("@SOC_REG_COMPTA_L", "TYPE_SEL", "Type de Sélection", BoFieldTypes.db_Alpha, 20);
            AddField("@SOC_REG_COMPTA_L", "COMPTE", "Compte", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_REG_COMPTA_L", "SRC_MONTANT", "Source Montant", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_REG_COMPTA_L", "SIGNE", "Signe", BoFieldTypes.db_Alpha, 5);
            AddField("@SOC_REG_COMPTA_L", "ROLE_PART", "Rôle Partenaire", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_REG_COMPTA_L", "ANNULATION", "Pour Annulation", BoFieldTypes.db_Alpha, 5,
                validValues: new[] { "N", "O" }, defaultValue: "N");

            RegisterUdo("SOC_REG_COMPTA", "Règles Comptables Coassurance", BoUDOObjType.boud_Document, "SOC_REG_COMPTA", "SOC_REG_COMPTA_L",
                new[] { "DocEntry", "U_TYPE_REGLE", "U_APERITRICE", "U_ACTIF" });
        }

        private void SetupTraceabilityTable()
        {
            AddTable("SOC_COASS_LOG", "Traçabilité EJ Coassurance", BoUTBTableType.bott_NoObject);
            AddField("@SOC_COASS_LOG", "SRC_TYPE", "Type Document Source", BoFieldTypes.db_Alpha, 20);
            AddField("@SOC_COASS_LOG", "SRC_DOCENTRY", "DocEntry Source", BoFieldTypes.db_Numeric, 11);
            AddField("@SOC_COASS_LOG", "SRC_SERIE", "Série Source", BoFieldTypes.db_Alpha, 30);
            AddField("@SOC_COASS_LOG", "LINE_NUM", "N° Ligne", BoFieldTypes.db_Numeric, 11);
            AddField("@SOC_COASS_LOG", "NUM_POLICE", "N° Police", BoFieldTypes.db_Alpha, 50);
            AddField("@SOC_COASS_LOG", "CONV_DOCENTRY", "DocEntry Convention", BoFieldTypes.db_Numeric, 11);
            AddField("@SOC_COASS_LOG", "TYPE_COASS", "Type Coassurance", BoFieldTypes.db_Alpha, 20);
            AddField("@SOC_COASS_LOG", "TYPE_REGLE", "Type Règle", BoFieldTypes.db_Alpha, 40);
            AddField("@SOC_COASS_LOG", "JE_TRANSID", "TransId Écriture (OJDT)", BoFieldTypes.db_Numeric, 11);
            AddField("@SOC_COASS_LOG", "DATE_GEN", "Date Génération", BoFieldTypes.db_Date, 10);
        }

        private void SetupStandardDocumentFields()
        {
            foreach (var t in new[] { "ORDR", "OINV", "OSCL" })
            {
                AddField(t, "SOC_COASS", "Affaire en coassurance", BoFieldTypes.db_Alpha, 5,
                    validValues: new[] { "NON", "OUI" }, defaultValue: "NON");
                AddField(t, "SOC_TYPE", "Type de coassurance", BoFieldTypes.db_Alpha, 20,
                    validValues: new[] { "Acceptée", "Cédée" });
                AddField(t, "SOC_CONV", "Convention de coassurance", BoFieldTypes.db_Alpha, 20);
            }

            // Traçabilité document -> ORDR de base
            AddField("OINV", "SOC_ORDER", "ORDR de base", BoFieldTypes.db_Numeric, 11);
            AddField("OSCL", "SOC_ORDER", "ORDR de base", BoFieldTypes.db_Numeric, 11);

            // Side Menu Émission Périodique / Facture (OINV)
            AddField("OINV", "SOC_PROD", "Produit souscrit", BoFieldTypes.db_Alpha, 50);
            AddField("OINV", "SOC_TYPAFF", "Type d'affaire", BoFieldTypes.db_Alpha, 50);
            AddField("OINV", "SOC_TYPINT", "Type d'intermédiaire", BoFieldTypes.db_Alpha, 50);
            AddField("OINV", "SOC_GRPIND", "Group/Individuel", BoFieldTypes.db_Alpha, 30);
            AddField("OINV", "SOC_PERIOD", "Périodicité émission primes", BoFieldTypes.db_Alpha, 30);
        }

        private void AddTable(string name, string desc, BoUTBTableType type)
        {
            var t = (UserTablesMD)_co.GetBusinessObject(BoObjectTypes.oUserTables);
            try
            {
                if (t.GetByKey(name)) return;
                t.TableName = name;
                t.TableDescription = desc;
                t.TableType = type;
                Check(t.Add(), $"AddTable({name})");
            }
            finally
            {
                Marshal.ReleaseComObject(t);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        private void AddField(
            string table,
            string name,
            string desc,
            BoFieldTypes type,
            int size,
            BoFldSubTypes sub = BoFldSubTypes.st_None,
            string[] validValues = null,
            string defaultValue = null,
            string linkedTable = null,
            string linkedUdo = null,
            UDFLinkedSystemObjectTypesEnum linkedSystemObject = UDFLinkedSystemObjectTypesEnum.ulNone)
        {
            if (FieldExists(table, name)) return;
            var f = (UserFieldsMD)_co.GetBusinessObject(BoObjectTypes.oUserFields);
            ValidValuesMD vv = null;
            try
            {
                f.TableName = table;
                f.Name = name;
                f.Description = desc;
                f.Type = type;
                f.SubType = sub;
                if (type != BoFieldTypes.db_Float && type != BoFieldTypes.db_Date)
                    f.EditSize = size;
                if (!string.IsNullOrEmpty(linkedTable))
                    f.LinkedTable = linkedTable;
                if (!string.IsNullOrEmpty(linkedUdo))
                    f.LinkedUDO = linkedUdo;
                if (linkedSystemObject != UDFLinkedSystemObjectTypesEnum.ulNone)
                    f.LinkedSystemObject = linkedSystemObject;
                if (validValues != null)
                {
                    vv = f.ValidValues;
                    foreach (var v in validValues)
                    {
                        vv.Value = v;
                        vv.Description = v;
                        vv.Add();
                    }
                }
                if (defaultValue != null)
                    f.DefaultValue = defaultValue;
                Check(f.Add(), $"AddField({table}.{name})");
                _existingFields?.Add($"{table}|{name}".ToUpperInvariant());
            }
            finally
            {
                if (vv != null) Marshal.ReleaseComObject(vv);
                Marshal.ReleaseComObject(f);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        private void RegisterUdo(string code, string name, BoUDOObjType type, string mainTable, string childTable, IEnumerable<string> findColumns)
        {
            var udo = (UserObjectsMD)_co.GetBusinessObject(BoObjectTypes.oUserObjectsMD);
            try
            {
                if (udo.GetByKey(code)) return;
                udo.Code = code;
                udo.Name = name;
                udo.ObjectType = type;
                udo.TableName = mainTable;
                udo.CanCancel = BoYesNoEnum.tYES;
                udo.CanClose = BoYesNoEnum.tYES;
                udo.CanDelete = BoYesNoEnum.tYES;
                udo.CanFind = BoYesNoEnum.tYES;
                udo.CanLog = BoYesNoEnum.tYES;
                udo.ManageSeries = BoYesNoEnum.tYES;

                if (!string.IsNullOrEmpty(childTable))
                {
                    udo.ChildTables.TableName = childTable;
                    udo.ChildTables.Add();
                }

                foreach (var col in findColumns)
                {
                    udo.FindColumns.ColumnAlias = col;
                    udo.FindColumns.ColumnDescription = col;
                    udo.FindColumns.Add();
                }

                Check(udo.Add(), $"RegisterUdo({code})");
            }
            finally
            {
                Marshal.ReleaseComObject(udo);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        private HashSet<string> LoadExistingFields()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rs = SqlHelper.Query(_co, "SELECT \"TableID\", \"AliasID\" FROM \"CUFD\"");
            try
            {
                while (!rs.EoF)
                {
                    string t = Convert.ToString(rs.Fields.Item("TableID").Value)?.Trim();
                    string a = Convert.ToString(rs.Fields.Item("AliasID").Value)?.Trim();
                    if (!string.IsNullOrEmpty(t) && !string.IsNullOrEmpty(a))
                        set.Add($"{t}|{a}".ToUpperInvariant());
                    rs.MoveNext();
                }
            }
            finally
            {
                Marshal.ReleaseComObject(rs);
            }
            return set;
        }

        private bool FieldExists(string table, string name)
        {
            if (_existingFields != null)
                return _existingFields.Contains($"{table}|{name}".ToUpperInvariant());
            string sql = $"SELECT 1 FROM CUFD WHERE \"TableID\"='{SqlHelper.Escape(table)}' AND \"AliasID\"='{SqlHelper.Escape(name)}'";
            return SqlHelper.ExecuteScalar<int>(_co, sql, 0) == 1;
        }

        private void Check(int rc, string context = null)
        {
            if (rc == 0 || rc == -2035 || rc == -1120) return;

            int errCode = _co.GetLastErrorCode();
            string errDesc = _co.GetLastErrorDescription();
            DiagnosticLogger.Error("MetadataSetup", $"Échec {context} : rc={rc}, SAPCode={errCode}, Desc={errDesc}");

            // Si un champ standard (ORDR/OINV/OSCL) renvoie -5002 (ex: déjà présent ou verrouillé par un formulaire ouvert),
            // on journalise l'anomalie sans bloquer le démarrage de l'add-on.
            if (rc == -5002 && context != null && context.StartsWith("AddField(", StringComparison.Ordinal))
            {
                DiagnosticLogger.Warn("MetadataSetup", $"Champ ignoré suite à -5002 : {context}. Vérifiez sa présence dans Zones utilisateur - Gestion.");
                return;
            }

            throw new Exception(errDesc);
        }
    }
}
