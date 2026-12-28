using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SAPbobsCOM;
using Socabu.Coassurance.Services;

namespace Socabu.Coassurance.Data
{
    internal static class SqlHelper
    {
        private const long SlowQueryThresholdMs = 300;

        public static string Escape(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value.Replace("'", "''");
        }

        public static bool IsHana(Company company)
        {
            return company.DbServerType == BoDataServerTypes.dst_HANADB;
        }

        public static Recordset Query(Company company, string sql)
        {
            var rs = (Recordset)company.GetBusinessObject(BoObjectTypes.BoRecordset);
            var sw = Stopwatch.StartNew();
            try
            {
                rs.DoQuery(sql);
                sw.Stop();
                if (sw.ElapsedMilliseconds >= SlowQueryThresholdMs)
                    DiagnosticLogger.Warn("SqlHelper", $"SLOW_SQL ({sw.ElapsedMilliseconds} ms): {CompactSql(sql)}");
                return rs;
            }
            catch (Exception ex)
            {
                sw.Stop();
                Marshal.ReleaseComObject(rs);
                DiagnosticLogger.Error("SqlHelper", $"Échec requête SQL ({sw.ElapsedMilliseconds} ms): {CompactSql(sql)}", ex);
                throw;
            }
        }

        public static T ExecuteScalar<T>(Company company, string sql, T defaultValue = default)
        {
            var rs = (Recordset)company.GetBusinessObject(BoObjectTypes.BoRecordset);
            var sw = Stopwatch.StartNew();
            try
            {
                rs.DoQuery(sql);
                sw.Stop();
                if (sw.ElapsedMilliseconds >= SlowQueryThresholdMs)
                    DiagnosticLogger.Warn("SqlHelper", $"SLOW_SQL ({sw.ElapsedMilliseconds} ms): {CompactSql(sql)}");

                if (rs.EoF) return defaultValue;
                object val = rs.Fields.Item(0).Value;
                if (val == null || val == DBNull.Value) return defaultValue;
                return (T)Convert.ChangeType(val, typeof(T));
            }
            catch (Exception ex)
            {
                sw.Stop();
                DiagnosticLogger.Error("SqlHelper", $"Échec ExecuteScalar ({sw.ElapsedMilliseconds} ms): {CompactSql(sql)}", ex);
                throw;
            }
            finally
            {
                Marshal.ReleaseComObject(rs);
            }
        }

        private static string CompactSql(string sql)
            => string.IsNullOrWhiteSpace(sql) ? string.Empty : string.Join(" ", sql.Split(new[] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
    }
}
