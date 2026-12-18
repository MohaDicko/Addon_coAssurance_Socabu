using System;
using System.Runtime.InteropServices;
using SAPbobsCOM;
using Socabu.Coassurance.Data;
using Socabu.Coassurance.Models;

namespace Socabu.Coassurance.Services
{
    /// <summary>
    /// Gestion de la traçabilité des écritures générées et du contrôle anti-double génération.
    /// </summary>
    internal class TraceabilityService
    {
        private readonly Company _co;

        public TraceabilityService(Company co)
        {
            _co = co;
        }

        public bool IsAlreadyGenerated(CoassuranceDocumentContext ctx)
        {
            string sql;
            switch (ctx.SourceType)
            {
                case SourceDocumentType.ORDR:
                    // Règle C07 / C08 : même ORDR + même série => interdit ; série différente => autorisé
                    sql = $@"
                        SELECT COUNT(*) FROM ""@SOC_COASS_LOG""
                        WHERE ""U_SRC_TYPE"" = 'ORDR'
                          AND ""U_SRC_DOCENTRY"" = {ctx.DocEntry}
                          AND ""U_SRC_SERIE"" = '{SqlHelper.Escape(ctx.Serie)}'";
                    break;

                case SourceDocumentType.OSCL:
                    // Contrôle par ligne d'estimation : Claim + ligne + Convention + Type
                    string opTag = ctx.IsCancellation ? "_ANNUL" : "";
                    sql = $@"
                        SELECT COUNT(*) FROM ""@SOC_COASS_LOG""
                        WHERE ""U_SRC_TYPE"" = 'OSCL{opTag}'
                          AND ""U_SRC_DOCENTRY"" = {ctx.DocEntry}
                          AND ""U_LINE_NUM"" = {ctx.LineNum}
                          AND ""U_CONV_DOCENTRY"" = {ctx.ConventionDocEntry}
                          AND ""U_TYPE_COASS"" = '{SqlHelper.Escape(ctx.TypeCoassurance.ToString())}'";
                    break;

                case SourceDocumentType.EMISSION:
                    string emTag = ctx.IsCancellation ? "_ANNUL" : "";
                    sql = $@"
                        SELECT COUNT(*) FROM ""@SOC_COASS_LOG""
                        WHERE ""U_SRC_TYPE"" = 'EMISSION{emTag}'
                          AND ""U_SRC_DOCENTRY"" = {ctx.DocEntry}
                          AND ""U_CONV_DOCENTRY"" = {ctx.ConventionDocEntry}
                          AND ""U_TYPE_COASS"" = '{SqlHelper.Escape(ctx.TypeCoassurance.ToString())}'";
                    break;

                default:
                    return false;
            }

            return SqlHelper.ExecuteScalar<int>(_co, sql, 0) > 0;
        }

        public void LogGeneration(CoassuranceLogEntry entry)
        {
            var ut = _co.UserTables.Item("SOC_COASS_LOG");
            try
            {
                string code = Guid.NewGuid().ToString("N").Substring(0, 20);
                ut.Code = code;
                ut.Name = code;
                ut.UserFields.Fields.Item("U_SRC_TYPE").Value = entry.SourceType ?? string.Empty;
                ut.UserFields.Fields.Item("U_SRC_DOCENTRY").Value = entry.SourceDocEntry;
                ut.UserFields.Fields.Item("U_SRC_SERIE").Value = entry.SourceSerie ?? string.Empty;
                ut.UserFields.Fields.Item("U_LINE_NUM").Value = entry.LineNum;
                ut.UserFields.Fields.Item("U_NUM_POLICE").Value = entry.NumPolice ?? string.Empty;
                ut.UserFields.Fields.Item("U_CONV_DOCENTRY").Value = entry.ConventionDocEntry;
                ut.UserFields.Fields.Item("U_TYPE_COASS").Value = entry.TypeCoassurance ?? string.Empty;
                ut.UserFields.Fields.Item("U_TYPE_REGLE").Value = entry.TypeRegle ?? string.Empty;
                ut.UserFields.Fields.Item("U_JE_TRANSID").Value = entry.JournalEntryTransId;
                ut.UserFields.Fields.Item("U_DATE_GEN").Value = entry.DateGeneration;

                if (ut.Add() != 0)
                    throw new Exception("Erreur traçabilité : " + _co.GetLastErrorDescription());
            }
            finally
            {
                Marshal.ReleaseComObject(ut);
            }
        }
    }
}
