using System;
using Microsoft.Win32;

internal static class StartupPreference
{
    const string Studio = @"Software\Revy\CodexSkinStudio";
    const string Native = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\OpenAI.Codex_2p2nqsd0c76g0\App";
    const string Marker = "NativeStartupPreviouslyEnabled";

    static int Main(string[] args)
    {
        try
        {
            if (args.Length != 1 || (args[0] != "install" && args[0] != "uninstall")) return 2;
            using (var native = Registry.CurrentUser.OpenSubKey(Native, true))
            {
                if (native == null) return 0;
                using (var studio = Registry.CurrentUser.CreateSubKey(Studio))
                {
                    int state = Convert.ToInt32(native.GetValue("State", -1));
                    if (args[0] == "install" && state == 2)
                    {
                        studio.SetValue(Marker, 2, RegistryValueKind.DWord);
                        native.SetValue("State", 1, RegistryValueKind.DWord);
                    }
                    if (args[0] == "uninstall" && studio.GetValue(Marker) != null)
                    {
                        if (state == 1) native.SetValue("State", 2, RegistryValueKind.DWord);
                        studio.DeleteValue(Marker);
                    }
                }
            }
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
