using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

internal static class ApplySkin {
    static void Trace(string msg) { try { File.AppendAllText(Path.Combine(Path.GetTempPath(),"CodexSkinStudio-apply.log"),DateTime.Now.ToString("s")+" "+msg+Environment.NewLine); } catch(IOException) {} }
    const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern int GetPackageFamilyName(IntPtr process, ref uint length, StringBuilder name);
    [DllImport("msi.dll",CharSet=CharSet.Unicode)]
    static extern int MsiQueryProductState(string product);
    static bool CorrectWindow(Process p) {
        try {
            if (p.SessionId != Process.GetCurrentProcess().SessionId || p.MainWindowHandle == IntPtr.Zero) return false;
            uint n=256; var family=new StringBuilder((int)n);
            return GetPackageFamilyName(p.Handle, ref n, family)==0 && family.ToString()==Family;
        } catch(System.ComponentModel.Win32Exception) {return false;}
          catch(InvalidOperationException) {return false;}
    }
    static string Hash(string file) {
        using(var input=File.OpenRead(file)) using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
    }
    static void Install(bool repair) {
        string dir=Path.Combine(Path.GetTempPath(),"SkinStudio-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"CodexSkinStudio.msi");
        try {
            using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Package"))
            using(var output=new FileStream(path,FileMode.CreateNew)) input.CopyTo(output);
            string arguments = "/i \"" + path + "\" /passive /norestart";
            if (repair) arguments += " REINSTALL=ALL REINSTALLMODE=amus";
            using(var proc=Process.Start(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),arguments)) {
                proc.WaitForExit();
                if(proc.ExitCode!=0 && proc.ExitCode!=3010) throw new Exception("Windows Installer: "+proc.ExitCode);
            }
        } finally { File.Delete(path); Directory.Delete(dir); }
    }
    static AutomationElement[] Menus(AutomationElement window) {
        return window.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem)).Cast<AutomationElement>().ToArray();
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window,int state);
    static bool QuitNormally(Process p) {
        if (IsIconic(p.MainWindowHandle)) ShowWindowAsync(p.MainWindowHandle,9);
        SetForegroundWindow(p.MainWindowHandle);
        for(int attempt=0; ;attempt++) {
            try {
                if (p.HasExited) return true;
                var root=AutomationElement.FromHandle(p.MainWindowHandle);
                var items=Menus(root);
                var quit=items.FirstOrDefault(IsQuit);
                if(quit!=null) {
                    ((InvokePattern)quit.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                    Trace("Invoked Codex quit command");
                    break;
                }
                var file=items.FirstOrDefault(x=>new[]{"文件","檔案","File","ファイル"}.Contains(x.Current.Name.Trim()));
                if(file!=null) {
                    var expand=(ExpandCollapsePattern)file.GetCurrentPattern(ExpandCollapsePattern.Pattern);
                    if(expand.Current.ExpandCollapseState==ExpandCollapseState.Collapsed) expand.Expand();
                }
            } catch(ElementNotAvailableException) {} catch(InvalidOperationException) {}
            if(attempt>=60) throw new Exception("无法调用 Codex 的退出菜单。");
            Thread.Sleep(250);
        }        // Codex owns any confirmation dialog. A cancelled quit leaves the session intact.
        bool exited=p.WaitForExit(60000); Trace("Native process exited: "+exited); return exited;
    }
    static bool IsQuit(AutomationElement item) {
        return item.Current.Name.TrimEnd().EndsWith("Ctrl+Q",StringComparison.OrdinalIgnoreCase) ||
            string.Equals(item.Current.AcceleratorKey,"Ctrl+Q",StringComparison.OrdinalIgnoreCase);
    }
    [MTAThread]
    static int Main() {
        bool acquired;
        using(var single=new Mutex(true,@"Local\RevySkinStudioApply285",out acquired)) {
            if(!acquired) return 0;
            Trace("Start");
            try {
                string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodexSkinStudio","CodexSkinStudio.exe");
                bool installed = MsiQueryProductState(PackageInfo.Product) == 5;
                if (!installed || !File.Exists(file) || Hash(file) != PackageInfo.LauncherDigest) Install(installed);
                Trace("Installed");
                if(Hash(file)!=PackageInfo.LauncherDigest) throw new Exception("安装文件校验失败。");
                var apps=Process.GetProcessesByName("ChatGPT").Concat(Process.GetProcessesByName("Codex")).Where(CorrectWindow).ToArray();
                Trace("Open windows: "+apps.Length);
                if(apps.Length>1) throw new Exception("找到多个 Codex 主进程。");
                if(apps.Length==1 && !QuitNormally(apps[0])) return 1;
                Trace("Starting installed theme");
                Process.Start(new ProcessStartInfo(file,"--apply"){WorkingDirectory=Path.GetDirectoryName(file)});
                return 0;
            } catch(Exception e){Trace(e.ToString());MessageBox.Show(e.Message,"Codex Skin Studio",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
        }
    }
}
