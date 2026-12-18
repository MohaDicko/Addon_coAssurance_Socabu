using System;
using System.Windows.Forms;
using SAPbouiCOM;

namespace Socabu.Coassurance
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                var sboGuiApi = new SboGuiApi();
                sboGuiApi.Connect(args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("SAPBO_CONNECTION"));
                Application app = sboGuiApi.GetApplication(-1);

                var company = DiConnection.FromUiApplication(app);
                new MetadataSetup(company, app).Run();
                new Data.AccountingRulesSeeder(company).SeedIfEmpty();

                var handler = new EventHandlers(app, company);
                handler.Register();

                app.StatusBar.SetText("Add-on Coassurance Socabu chargé.",
                    BoMessageTime.bmt_Short, BoStatusBarMessageType.smt_Success);
                System.Windows.Forms.Application.Run();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Coassurance Socabu");
            }
        }
    }
}
