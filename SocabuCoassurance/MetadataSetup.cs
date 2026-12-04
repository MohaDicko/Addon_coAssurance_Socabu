using System;
using System.Runtime.InteropServices;
using SAPbobsCOM;

namespace Socabu.Coassurance
{
    /// <summary>
    /// Crée (idempotent) les métadonnées : champs utilisateur sur Commande client (ORDR),
    /// Facture client (OINV) et Appel de service (OSCL), + table des quotes-parts.
    /// </summary>
    internal class MetadataSetup
    {
        private readonly Company _co;
        private readonly SAPbouiCOM.Application _app;

        public MetadataSetup(Company co, SAPbouiCOM.Application app) { _co = co; _app = app; }

        public void Run()
        {
            // Table des quotes-parts (lignes par document de vente)
            AddTable("SOC_COASS", "Coassurance - quotes-parts", BoUTBTableType.bott_NoObject);
            AddField("@SOC_COASS", "ORDER_DOCENTRY", "Commande client", BoFieldTypes.db_Numeric, 11);
            AddField("@SOC_COASS", "COASSUREUR", "Coassureur (BP)", BoFieldTypes.db_Alpha, 15);
            AddField("@SOC_COASS", "QUOTE_PART", "Quote-part %", BoFieldTypes.db_Float, 10, BoFldSubTypes.st_Percentage);
            AddField("@SOC_COASS", "COMM_APERITION", "Commission apérition %", BoFieldTypes.db_Float, 10, BoFldSubTypes.st_Percentage);
            AddField("@SOC_COASS", "ROLE", "Rôle", BoFieldTypes.db_Alpha, 1); // A = apériteur, C = coassureur

            // Documents standards
            foreach (var t in new[] { "ORDR", "OINV", "OSCL" })
            {
                AddField(t, "SOC_COASS", "Coassurance", BoFieldTypes.db_Alpha, 1, validValues: new[] { "Y", "N" }, defaultValue: "N");
                AddField(t, "SOC_ROLE", "Rôle Socabu", BoFieldTypes.db_Alpha, 1, validValues: new[] { "A", "C" });
            }
            // Traçabilité : facture/appel de service -> commande d'origine
            AddField("OINV", "SOC_ORDER", "Commande coassurance", BoFieldTypes.db_Numeric, 11);
            AddField("OSCL", "SOC_ORDER", "Commande coassurance", BoFieldTypes.db_Numeric, 11);
        }

        private void AddTable(string name, string desc, BoUTBTableType type)
        {
            var t = (UserTablesMD)_co.GetBusinessObject(BoObjectTypes.oUserTables);
            try
            {
                if (t.GetByKey(name)) return;
                t.TableName = name; t.TableDescription = desc; t.TableType = type;
                Check(t.Add());
            }
            finally { Marshal.ReleaseComObject(t); }
        }

        private void AddField(string table, string name, string desc, BoFieldTypes type, int size,
            BoFldSubTypes sub = BoFldSubTypes.st_None, string[] validValues = null, string defaultValue = null)
        {
            if (FieldExists(table, name)) return;
            var f = (UserFieldsMD)_co.GetBusinessObject(BoObjectTypes.oUserFields);
            try
            {
                f.TableName = table; f.Name = name; f.Description = desc;
                f.Type = type; f.SubType = sub;
                if (type != BoFieldTypes.db_Float) f.EditSize = size;
                if (validValues != null)
                    foreach (var v in validValues) { f.ValidValues.Value = v; f.ValidValues.Description = v; f.ValidValues.Add(); }
                if (defaultValue != null) f.DefaultValue = defaultValue;
                Check(f.Add());
            }
            finally { Marshal.ReleaseComObject(f); }
        }

        private bool FieldExists(string table, string name)
        {
            var rs = (Recordset)_co.GetBusinessObject(BoObjectTypes.BoRecordset);
            try
            {
                rs.DoQuery($"SELECT 1 FROM CUFD WHERE \"TableID\"='{table}' AND \"AliasID\"='{name}'");
                return !rs.EoF;
            }
            finally { Marshal.ReleaseComObject(rs); }
        }

        private void Check(int rc)
        {
            if (rc != 0 && rc != -2035 && rc != -1120) // déjà existant
                throw new Exception(_co.GetLastErrorDescription());
        }
    }
}
