using System.Diagnostics;
using System.Text;
using System.Windows.Forms;

internal static partial class Setup
{
    private const string Title = "Interceptor Keyboard Mouse READ";

    private static bool SelectAction(ref bool remove)
    {
        var choice = MessageBox.Show("Yes: install or update.\nNo: uninstall.\nCancel: close.",
            Title, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        remove = choice == DialogResult.No;
        return choice != DialogResult.Cancel;
    }

    private static int RunInstaller(ProcessStartInfo info, bool remove)
    {
        info.CreateNoWindow = true;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        using (var process = Process.Start(info))
        {
            var log = new StringBuilder();
            DataReceivedEventHandler collect = (s, e) =>
            {
                if (e.Data != null)
                    lock (log) log.AppendLine(e.Data);
            };
            process.OutputDataReceived += collect;
            process.ErrorDataReceived += collect;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();

            if (process.ExitCode == 0)
                MessageBox.Show(remove ? "Uninstall complete." : "Installation complete.", Title);
            else if (process.ExitCode == 3010)
                MessageBox.Show(remove ? "Restart Windows, then run Uninstall again to finish cleanup." : "Restart Windows to load the driver.", Title);
            else
                ShowError(log.ToString());

            return process.ExitCode;
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
