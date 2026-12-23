using System;
using System.Windows;

namespace KickDesk
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--codex-hook")
            {
                CodexHooks.Receive();
                return;
            }
            using (var gate = new System.Threading.Mutex(false, @"Local\Kick75Desk2-19F5-1026"))
            {
                try
                {
                    if (!gate.WaitOne(0))
                    {
                        MessageBox.Show("Kick75 Desk 已在运行。");
                        return;
                    }
                }
                catch (System.Threading.AbandonedMutexException)
                {
                }
                try
                {
                    new Application().Run(new Desktop());
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Kick75 Desk");
                }
                finally
                {
                    gate.ReleaseMutex();
                }
            }
        }
    }
}
