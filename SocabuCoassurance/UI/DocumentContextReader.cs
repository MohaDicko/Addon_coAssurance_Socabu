using System;
using System.Runtime.InteropServices;
using SAPbobsCOM;
using Socabu.Coassurance.Data;
using Socabu.Coassurance.Models;
using Socabu.Coassurance.Services;

namespace Socabu.Coassurance.UI
{
    /// <summary>
    /// Construit le contexte CoassuranceDocumentContext depuis les documents SAP B1 (ORDR, OINV, OSCL).
    /// </summary>
    internal class DocumentContextReader
    {
        private readonly Company _co;

        public DocumentContextReader(Company co)
        {
            _co = co;
        }

        public CoassuranceDocumentContext ReadFromOrdr(int docEntry)
        {
            var doc = (Documents)_co.GetBusinessObject(BoObjectTypes.oOrders);
            try
            {
                if (!doc.GetByKey(docEntry))
                {
                    DiagnosticLogger.Warn("DocumentContextReader", $"ORDR DocEntry={docEntry} introuvable.");
                    return null;
                }

                string coassFlag = Convert.ToString(doc.UserFields.Fields.Item(UiConfig.UdfCoass).Value);
                if (!string.Equals(coassFlag, "OUI", StringComparison.OrdinalIgnoreCase))
                    return null;

                var ctx = new CoassuranceDocumentContext
                {
                    SourceType = SourceDocumentType.ORDR,
                    DocEntry = doc.DocEntry,
                    DocNum = doc.DocNum.ToString(),
                    BaseOrdrDocEntry = doc.DocEntry,
                    Serie = doc.Series.ToString(),
                    NumPolice = TryGetUdf(doc.UserFields, "U_NUM_POLICE", doc.NumAtCard),
                    CardCodeSouscripteur = doc.CardCode,
                    DocDate = doc.DocDate,
                    TypeCoassurance = ParseType(Convert.ToString(doc.UserFields.Fields.Item(UiConfig.UdfType).Value)),
                    ConventionDocEntry = ToInt(doc.UserFields.Fields.Item(UiConfig.UdfConv).Value),
                    TypeAffaire = TryGetUdfAny(doc.UserFields, new[] { "U_BusinType", "U_TYPE_AFFAIRE" }, "Direct"),
                    TypeIntermediaire = TryGetUdfAny(doc.UserFields, new[] { "U_AgentTyp", "U_TYPE_INTERM" }, "NA"),
                    TypeContrat = TryGetUdfAny(doc.UserFields, new[] { "U_IndGroup", "U_GRP_IND" }, "Individual"),
                    Frequence = TryGetUdfAny(doc.UserFields, new[] { "U_RenPeriod", "U_FREQUENCE" }, "0"),
                    CodeJE = TryGetUdf(doc.UserFields, "U_CODE_JE", "NA"),
                    PrimeTotale = doc.DocTotal
                };

                double sumComm = 0;
                for (int i = 0; i < doc.Lines.Count; i++)
                {
                    doc.Lines.SetCurrentLine(i);
                    double commLine = ToDouble(TryGetUdfObj(doc.Lines.UserFields, "U_CommAm")
                                            ?? TryGetUdfObj(doc.Lines.UserFields, "U_MNT_COMM"));
                    sumComm += commLine;

                    string categ = GetItemGroupName(doc.Lines.ItemCode);
                    if (string.IsNullOrWhiteSpace(categ))
                        categ = TryGetUdf(doc.Lines.UserFields, "U_CATEG_ASSUR", "NA");

                    ctx.Lines.Add(new DocumentLineContext
                    {
                        LineNum = doc.Lines.LineNum,
                        Garantie = doc.Lines.ItemCode,
                        CategorieAssurance = categ,
                        PrimeNette = doc.Lines.LineTotal,
                        MontantCommission = commLine
                    });
                }

                ctx.TotalCommissionIntermediaire = sumComm;
                return ctx;
            }
            finally
            {
                Marshal.ReleaseComObject(doc);
            }
        }

        public (string CoassFlag, string TypeCoass, int ConvDocEntry, int OrdrDocEntry) LookupCoassFromPolice(string numPolice)
        {
            if (string.IsNullOrWhiteSpace(numPolice))
                return ("NON", string.Empty, 0, 0);

            string sql = $@"
                SELECT TOP 1 ""DocEntry"", ""U_SOC_COASS"", ""U_SOC_TYPE"", ""U_SOC_CONV""
                FROM ""ORDR""
                WHERE ""NumAtCard"" = '{SqlHelper.Escape(numPolice.Trim())}'
                  AND ""CANCELED"" = 'N'
                ORDER BY ""DocEntry"" DESC";

            var rs = SqlHelper.Query(_co, sql);
            try
            {
                if (rs.EoF) return ("NON", string.Empty, 0, 0);
                return (
                    Convert.ToString(rs.Fields.Item("U_SOC_COASS").Value),
                    Convert.ToString(rs.Fields.Item("U_SOC_TYPE").Value),
                    ToInt(rs.Fields.Item("U_SOC_CONV").Value),
                    ToInt(rs.Fields.Item("DocEntry").Value)
                );
            }
            finally
            {
                Marshal.ReleaseComObject(rs);
            }
        }

        private string GetItemGroupName(string itemCode)
        {
            if (string.IsNullOrWhiteSpace(itemCode)) return null;
            string sql = $@"
                SELECT T1.""ItmsGrpNam""
                FROM ""OITM"" T0
                INNER JOIN ""OITB"" T1 ON T0.""ItmsGrpCod"" = T1.""ItmsGrpCod""
                WHERE T0.""ItemCode"" = '{SqlHelper.Escape(itemCode.Trim())}'";
            return SqlHelper.ExecuteScalar<string>(_co, sql, null);
        }

        private static string TryGetUdfAny(UserFields userFields, string[] names, string fallback)
        {
            foreach (var name in names)
            {
                object obj = TryGetUdfObj(userFields, name);
                string s = obj == null ? null : Convert.ToString(obj);
                if (!string.IsNullOrWhiteSpace(s)) return s.Trim();
            }
            return fallback;
        }

        private string GetSeriesName(int seriesCode)
        {
            return SqlHelper.ExecuteScalar<string>(_co,
                $"SELECT \"SeriesName\" FROM \"NNM1\" WHERE \"Series\" = {seriesCode}",
                seriesCode.ToString());
        }

        private static CoassuranceType ParseType(string val)
        {
            if (string.Equals(val, "Acceptée", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(val, "Acceptee", StringComparison.OrdinalIgnoreCase))
                return CoassuranceType.Acceptee;
            if (string.Equals(val, "Cédée", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(val, "Cedee", StringComparison.OrdinalIgnoreCase))
                return CoassuranceType.Cedee;
            return CoassuranceType.None;
        }

        private static string TryGetUdf(UserFields userFields, string name, string fallback)
        {
            object obj = TryGetUdfObj(userFields, name);
            string s = obj == null ? null : Convert.ToString(obj);
            return string.IsNullOrWhiteSpace(s) ? fallback : s;
        }

        private static object TryGetUdfObj(UserFields userFields, string name)
        {
            try
            {
                return userFields.Fields.Item(name).Value;
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Warn("DocumentContextReader", $"Champ UDF '{name}' introuvable ou illisible : {ex.Message}");
                return null;
            }
        }

        private static int ToInt(object v) => (v == null || v == DBNull.Value) ? 0 : Convert.ToInt32(v);
        private static double ToDouble(object v) => (v == null || v == DBNull.Value) ? 0.0 : Convert.ToDouble(v);
    }
}
