using System.Configuration;
using System.Data;
using System.Windows;

namespace Monopoly5D
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                SignalRMultiplayerServer.ShutdownSharedAsync().GetAwaiter().GetResult();
            }
            catch
            {
                // Exit cleanup is best-effort; the process is already shutting down.
            }

            base.OnExit(e);
        }
    }

}
