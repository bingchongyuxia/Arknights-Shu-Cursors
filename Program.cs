using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("黍的动态光标")]
[assembly: AssemblyProduct("Shu Cursors")]
[assembly: AssemblyDescription("稻穗摇摇 · 黍泡泡 | Windows 光标尺寸选择器")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static int Main(string[] args)
    {
        SetProcessDPIAware();
        if (args.Length == 1 && args[0] == "--guard")
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { return Engine.Watch(); }
            catch { return 1; }
        }
        if (args.Length == 1 && args[0] == "--login")
        {
            try { return Engine.Login(); }
            catch { return 1; }
        }
        if (args.Length == 1 && args[0] == "--check")
        {
            // Validate the exact layout of a release without applying anything.
            try
            {
                int count = 0;
                foreach (string t in new string[] { "Harvest", "Paopao" })
                {
                    if (!Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Shu-" + t)))
                        continue;
                    foreach (int n in new int[] { 32, 48, 64 }) Engine.Validate(t, n);
                    count++;
                }
                return count == 0 ? 2 : 0;
            }
            catch { return 1; }
        }
        if (args.Length != 0) return 2;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            using (ShuWindow form = new ShuWindow())
            using (Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            {
                if (icon != null) form.Icon = icon;
                Application.Run(form);
            }
            return 0;
        }
        catch (Exception error)
        {
            MessageBox.Show("请完整解压安装包后再打开。\r\n" + error.Message,
                            "黍的动态光标", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
    }
}
