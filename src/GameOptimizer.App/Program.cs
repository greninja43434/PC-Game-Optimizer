using GameOptimizer.UI;

namespace GameOptimizer;

internal static class Program
{
    private static Mutex? _instanceMutex;

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        try
        {
            _instanceMutex = new Mutex(initiallyOwned: true, @"Local\GameOptimizer.SingleInstance", out var createdNew);
            if (!createdNew)
            {
                MessageBox.Show(
                    "Game Optimizer is already running.",
                    "Game Optimizer",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }
        }
        catch
        {
            // If the mutex cannot be created, keep starting normally.
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => HandleFatalError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => HandleFatalError(e.ExceptionObject as Exception);

        Application.Run(new MainForm());
        GC.KeepAlive(_instanceMutex);
    }

    private static void HandleFatalError(Exception? exception)
    {
        // Best effort: put Windows back before the process ends.
        try
        {
            MainForm.TryEmergencyRestore();
        }
        catch
        {
            // The state backup stays on disk for recovery on next launch.
        }

        try
        {
            MessageBox.Show(
                "Game Optimizer hit an unexpected error:\n\n" + (exception?.Message ?? "Unknown error") +
                "\n\nGame Mode was restored when possible. Any pending restore is saved in %APPDATA%\\GameOptimizer\\state.json and will be offered the next time you open Game Optimizer.",
                "Game Optimizer",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            // Nothing else can be shown.
        }

        Environment.Exit(1);
    }
}
