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

    private static int RunInstaller(string folder, bool remove)
    {
        var log = new StringBuilder();
        try
        {
            int code = new ReadInstaller(folder, line => log.AppendLine(line)).Run(remove);
            if (code == 0)
                MessageBox.Show(remove ? "Uninstall complete." : "Installation complete.", Title);
            else if (code == 3010)
                MessageBox.Show(remove ? "Restart Windows, then run Uninstall again to finish cleanup." : "Restart Windows to load the driver.", Title);
            return code;
        }
        catch (System.Exception error)
        {
            var failure = error as InstallerFailure;
            ShowError(log.AppendLine(error.Message).ToString());
            return failure == null ? 1 : failure.ExitCode;
        }
    }

    private static void ShowError(string message)
    {
        MessageBox.Show(message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
