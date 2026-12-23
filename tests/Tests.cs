using System;
using System.IO;

namespace KickDesk
{
    internal static partial class Tests
    {
        static int checks;

        static void Assert(bool ok, string what)
        {
            if (!ok)
                throw new Exception(what);
            checks++;
        }

        static void Reject(Action run, string what)
        {
            try
            {
                run();
            }
            catch (IOException)
            {
                checks++;
                return;
            }
            catch (InvalidDataException)
            {
                checks++;
                return;
            }
            throw new Exception(what);
        }

        [STAThread]
        public static int Main()
        {
            try
            {
                Frames();
                PanelTests();
                BacklightLevels();
                Transactions();
                ExtendedTransactions();
                TestHardwareModes();
                Extras();
                LocalTests();
                MapTests();
                NavigationTests();
                LightingNavigationTests();
                Draw();
                Console.WriteLine(checks + " checks passed, rendered " + Screens + " screens");
                return 0;
            }
            catch (Exception e)
            {
                Console.WriteLine(e.GetType() + " " + e.Message + " " + e.StackTrace);
                return 1;
            }
        }
    }
}
