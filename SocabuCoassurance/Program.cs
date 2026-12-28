using System;
using System.Windows.Forms;
using SAPbouiCOM;
using Socabu.Coassurance.Services;

namespace Socabu.Coassurance
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                DiagnosticLogger.Info("Program", "=== Démarrage Add-on Coassurance Socabu ===");

                var sboGuiApi = new SboGuiApi();
                using (DiagnosticLogger.Measure("Program", "SboGuiApi.Connect", 2000))
                    sboGuiApi.Connect(args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("SAPBO_CONNECTION"));

                SAPbouiCOM.Application app = sboGuiApi.GetApplication(-1);

                SAPbobsCOM.Company company;
                using (DiagnosticLogger.Measure("Program", "DiConnection.FromUiApplication", 2000))
                    company = DiConnection.FromUiApplication(app);

                new MetadataSetup(company, app).Run();

                using (DiagnosticLogger.Measure("Program", "AccountingRulesSeeder.SeedIfEmpty", 2000))
                    new Data.AccountingRulesSeeder(company).SeedIfEmpty();

                var handler = new EventHandlers(app, company);
                handler.Register();

                DiagnosticLogger.Info("Program", $"Add-on prêt. Fichier log : {DiagnosticLogger.CurrentLogFile}");
                app.StatusBar.SetText($"Add-on Coassurance chargé. Logs : {DiagnosticLogger.CurrentLogFile}",
                    BoMessageTime.bmt_Medium, BoStatusBarMessageType.smt_Success);
                System.Windows.Forms.Application.Run();
            }
            catch (Exception ex)
            {
                DiagnosticLogger.Error("Program", "Erreur fatale au démarrage de l'add-on", ex);
                MessageBox.Show(ex.ToString() + "\n\nLogs : " + DiagnosticLogger.CurrentLogFile, "Coassurance Socabu");
            }
        }
    }
}
