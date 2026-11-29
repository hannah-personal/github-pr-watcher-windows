using System.Diagnostics;

namespace PrTray;

internal static class Browser
{
    // Opens a URL in the user's default browser, showing a message if that fails
    public static void Open(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Couldn't open browser: " + ex.Message, "PR Tray");
        }
    }
}
