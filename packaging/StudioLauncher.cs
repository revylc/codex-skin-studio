using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Codex Skin Studio")]
[assembly: AssemblyProduct("Codex Skin Studio")]
[assembly: AssemblyVersion("2.8.5.0")]
[assembly: AssemblyFileVersion("2.8.5.0")]

[ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IActivation {
    [PreserveSig] int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string app,
        [MarshalAs(UnmanagedType.LPWStr)] string arguments, int options, out uint pid);
}
[ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
class ActivationManager {}

sealed class Reze : Form {
    const string StoreApp = "OpenAI.Codex_2p2nqsd0c76g0!App";
    const int Port = 49341;
    static readonly string InstallDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexSkinStudio");
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Codex Skin Studio.lnk");
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16000000 };
    static readonly string Origin = "http://127.0.0.1:" + Port;
    readonly Label status;
    readonly Button[] buttons;
    readonly CancellationTokenSource closing = new CancellationTokenSource();
    static CultureInfo language = CultureInfo.CurrentUICulture;
    bool busy;
    bool quickLaunch;

    static string T(string zh, string en, string ja) {
        switch (language.TwoLetterISOLanguageName) {
            case "zh": return zh;
            case "ja": return ja;
            default: return en;
        }
    }

    [STAThread]
    static int Main(string[] args) {
        var flags = new List<string>(args);
        int languageFlag = flags.IndexOf("--lang");
        if (languageFlag >= 0) {
            if (languageFlag + 1 >= flags.Count) return 2;
            try { language = CultureInfo.GetCultureInfo(flags[languageFlag + 1]); }
            catch (CultureNotFoundException) { return 2; }
            flags.RemoveRange(languageFlag, 2);
        }
        if (flags.Count == 2 && flags[0] == "--check") {
            string css = BuildStyle();
            if (!css.Contains("data:image/webp;base64,") || !css.Contains("data:video/mp4;base64,") ||
                !css.Contains(".main-surface") || !ReadText("SettingsJs").Contains("installSkinOptions") ||
                !ReadText("ControlsJs").Contains("studio-bomb-head") || !ReadText("Notices").Contains("Justin Finkelman")) return 2;
            File.WriteAllText(flags[1], String.Format("version={0}\nlocale={1}\nlauncher={2}\nentry=apply\nresources=OK\n",
                Assembly.GetExecutingAssembly().GetName().Version, language.Name, "Codex Skin Studio"));
            return 0;
        }
        bool manage = flags.Count == 1 && flags[0] == "--manage";
        if (!manage && flags.Count != 0 && !(flags.Count == 1 && flags[0] == "--apply")) return 2;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new Reze()) {
            if (manage) {
                Application.Run(form);
                return 0;
            }
            bool first;
            using (var guard = new Mutex(true, @"Local\CodexSkinStudioQuickApply", out first)) {
                if (!first) return 0;
                form.quickLaunch = true;
                return RunQuick(async delegate {
                    // The MSI owns the installed shortcuts. Keep standalone setup available
                    // when someone directly runs a copy of the core outside its install path.
                    if (!IsInstalledLauncher()) {
                        try { form.Install(); }
                        catch (Exception ex) { LogStartupFailure(ex.Message); }
                    }
                    return await form.OpenCodex(true);
                }, () => form.status.Text, LogStartupFailure);
            }
        }
    }

    static bool IsInstalledLauncher() {
        return String.Equals(Application.ExecutablePath, Path.Combine(InstallDirectory, "CodexSkinStudio.exe"),
            StringComparison.OrdinalIgnoreCase);
    }

    internal static int RunQuick(Func<Task<bool>> apply, Func<string> failureMessage, Action<string> log) {
        int exitCode = 1;
        using (var context = new ApplicationContext()) {
            EventHandler begin = null;
            begin = async delegate {
                Application.Idle -= begin;
                try {
                    if (await apply()) exitCode = 0;
                    else log(failureMessage());
                }
                catch (Exception ex) { log(ex.Message); }
                finally { context.ExitThread(); }
            };
            Application.Idle += begin;
            try { Application.Run(context); }
            finally { Application.Idle -= begin; }
        }
        return exitCode;
    }

    static void LogStartupFailure(string message) {
        try {
            Directory.CreateDirectory(InstallDirectory);
            File.WriteAllText(Path.Combine(InstallDirectory, "startup.log"),
                DateTimeOffset.Now.ToString("o") + " " + message + Environment.NewLine, Encoding.UTF8);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (System.Security.SecurityException) { }
    }

    Reze() {
        Text = "Codex Skin Studio";
        ClientSize = new Size(540, 280);
        MinimumSize = new Size(556, 319);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(16, 24, 36);
        ForeColor = Color.FromArgb(232, 243, 239);
        Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 10);
        var heading = new Label { Text = Text, Font = new Font(Font.FontFamily, 22, FontStyle.Bold),
            AutoSize = true, Location = new Point(24, 22), ForeColor = Color.FromArgb(152, 217, 189) };
        status = new Label { AutoEllipsis = false, Location = new Point(24, 139), Size = new Size(490, 104),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right };
        var install = MakeButton(T("安装快捷方式","Add shortcut","ショートカット作成"), 24);
        var start = MakeButton(T("应用皮肤","Apply theme","テーマを適用"), 190);
        var restore = MakeButton(T("启动原生 Codex","Start native Codex","標準の Codex を起動"), 356);
        buttons = new[] { install, start, restore };
        Controls.AddRange(new Control[] { heading, status, install, start, restore });
        install.Click += delegate {
            try { Install(); status.Text = T("开始菜单快捷方式已更新。","Start menu shortcut updated.","スタートメニューのショートカットを更新しました。"); }
            catch (Exception ex) { status.Text = ex.Message; }
        };
        start.Click += async delegate { if (await OpenCodex(true) && quickLaunch) Close(); };
        restore.Click += async delegate { await OpenCodex(false); };
        status.Text = T("双击启动器即可应用主题。在 Codex 左下角头像上方点击炸弹头，可切换皮肤和动态效果。",
            "Double-click the launcher to apply the theme. Use the bomb head above your avatar in Codex to choose a skin and motion settings.",
            "ランチャーをダブルクリックするとテーマが適用されます。Codex 左下のアバターの上にあるボムヘッドで、スキンとアニメーションを選べます。");
        FormClosing += delegate { closing.Cancel(); };
    }

    Button MakeButton(string title, int x) {
        return new Button { Text = title, Location = new Point(x, 82), Size = new Size(153, 42),
            FlatStyle = FlatStyle.Flat, ForeColor = ForeColor, BackColor = Color.FromArgb(25, 40, 55) };
    }

    static string ContentHash(string path) {
        using (var hash = SHA256.Create())
        using (var file = File.OpenRead(path))
            return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","").ToLowerInvariant();
    }

    void Install() {
        Directory.CreateDirectory(InstallDirectory);
        if ((File.GetAttributes(InstallDirectory) & FileAttributes.ReparsePoint) != 0)
            throw new IOException(T("安装目录指向另一个位置。","The install directory points elsewhere.","インストール先が別の場所を指しています。"));
        string current = Application.ExecutablePath;
        string hash = ContentHash(current);
        string installed = IsInstalledLauncher() ? current :
            Path.Combine(InstallDirectory, "CodexSkinStudio-v2.8.5-" + hash.Substring(0,12) + ".exe");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = shell.CreateShortcut(Shortcut);
        if (File.Exists(Shortcut)) {
            string target = (string)link.TargetPath;
            if (!String.Equals(Path.GetDirectoryName(target), InstallDirectory, StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(Path.GetFileName(target) ?? "", @"^CodexSkinStudio(?:-v[0-9.]+(?:-[0-9a-f]{12})?)?\.exe$", RegexOptions.IgnoreCase))
                throw new IOException(T("同名快捷方式已指向其他程序。","A different app owns that shortcut.","同名のショートカットが別のアプリを指しています。"));
        }
        if (!File.Exists(installed)) {
            string temp = Path.Combine(InstallDirectory, Guid.NewGuid().ToString("N") + ".tmp");
            try {
                File.Copy(current, temp, false);
                try { File.Move(temp, installed); }
                catch (IOException) { if (!File.Exists(installed)) throw; }
            } finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        if ((File.GetAttributes(installed) & FileAttributes.ReparsePoint) != 0 || ContentHash(installed) != hash)
            throw new IOException(T("已安装文件与此版本不符。","Installed file verification failed.","インストール済みファイルを検証できませんでした。"));
        link.TargetPath = installed;
        link.WorkingDirectory = InstallDirectory;
        link.Arguments = "--apply";
        link.Description = T("应用 Codex 皮肤","Apply a Codex skin","Codex にスキンを適用");
        link.Save();
        File.WriteAllText(Path.Combine(InstallDirectory, "THIRD_PARTY_NOTICES.txt"), ReadText("Notices"), new UTF8Encoding(false));
    }

    const string PackageFamily = "OpenAI.Codex_2p2nqsd0c76g0";
    static readonly int UserSession = Process.GetCurrentProcess().SessionId;
    static readonly SecurityIdentifier UserSid = WindowsIdentity.GetCurrent().User;

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetPackageFamilyName(IntPtr process, ref uint length, StringBuilder name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);
    [DllImport("advapi32.dll", SetLastError = true)]
    static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    static bool IsUserCodex(Process process) {
        IntPtr handle = IntPtr.Zero, token = IntPtr.Zero;
        try {
            if (process.SessionId != UserSession) return false;
            handle = OpenProcess(0x1000, false, process.Id); // PROCESS_QUERY_LIMITED_INFORMATION
            if (handle == IntPtr.Zero) return false;
            uint length = 160;
            var family = new StringBuilder((int)length);
            if (GetPackageFamilyName(handle, ref length, family) != 0 ||
                !String.Equals(family.ToString(), PackageFamily, StringComparison.OrdinalIgnoreCase)) return false;
            int capacity = 2048;
            var path = new StringBuilder(capacity);
            if (!QueryFullProcessImageName(handle, 0, path, ref capacity)) return false;
            string image = path.ToString();
            if (!image.EndsWith(@"\app\ChatGPT.exe", StringComparison.OrdinalIgnoreCase) &&
                !image.EndsWith(@"\app\Codex.exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (!OpenProcessToken(handle, 8, out token)) return false; // TOKEN_QUERY
            using (var identity = new WindowsIdentity(token)) return UserSid.Equals(identity.User);
        } catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
        finally {
            if (token != IntPtr.Zero) CloseHandle(token);
            if (handle != IntPtr.Zero) CloseHandle(handle);
        }
    }

    static int FindCodex(bool requireWindow) {
        int found = 0;
        var candidates = Process.GetProcessesByName("ChatGPT").Concat(Process.GetProcessesByName("Codex"));
        foreach (var process in candidates) using (process) {
            if (!IsUserCodex(process)) continue;
            try {
                if (!requireWindow) { found = process.Id; continue; }
                if (process.MainWindowHandle == IntPtr.Zero) continue;
                if (found != 0) throw new IOException(T("找到多个 Codex 实例，请关闭多余实例后重试。",
                    "More than one Codex instance is open. Close the extra instance and try again.",
                    "複数の Codex インスタンスが開いています。余分なインスタンスを閉じて再試行してください。"));
                found = process.Id;
            } catch (InvalidOperationException) { }
        }
        return found;
    }

    static uint ActivateCodex(string args) {
        uint pid;
        Marshal.ThrowExceptionForHR(((IActivation)new ActivationManager()).ActivateApplication(StoreApp, args, 2, out pid));
        return pid;
    }

    async Task<bool> AwaitMenuExit(Process app, int timeout) {
        var elapsed = Stopwatch.StartNew();
        bool reportedWait = false;
        while (true) {
            closing.Token.ThrowIfCancellationRequested();
            if (app.HasExited) return true;
            if (elapsed.ElapsedMilliseconds >= timeout) return false;
            if (!reportedWait && elapsed.ElapsedMilliseconds >= 2500) {
                status.Text = T("正在等待 Codex 正常退出。若 Codex 显示确认框，请在其中作出选择。",
                    "Waiting for Codex to quit. If Codex asks for confirmation, respond in its window.",
                    "Codex の終了を待っています。確認画面が出た場合は Codex 上で選択してください。");
                reportedWait = true;
            }
            await Task.Delay(150, closing.Token);
        }
    }

    async Task QuitCurrentCodex() {
        closing.Token.ThrowIfCancellationRequested();
        int pid = FindCodex(true);
        // The ordinary Store entry restores a tray-only instance.
        if (pid == 0) ActivateCodex("");
        for (int i = 0; i < 30 && pid == 0; i++) {
            await Task.Delay(100, closing.Token);
            pid = FindCodex(true);
        }
        if (pid == 0) throw WindowUnavailable();
        using (var app = Process.GetProcessById(pid)) {
            if (!IsUserCodex(app)) throw WindowUnavailable();
            // Keep a process handle open through the handover and wait for this exact instance.
            if (app.HasExited) return;
            IntPtr window = app.MainWindowHandle;
            if (IsIconic(window)) ShowWindowAsync(window, 9);
            if (GetForegroundWindow() != window) SetForegroundWindow(window);
            for (int i = 0; i < 15 && !CanSendQuit(window, pid); i++)
                await Task.Delay(100, closing.Token);
            closing.Token.ThrowIfCancellationRequested();
            if (!CanSendQuit(window, pid) || !IsUserCodex(app)) throw WindowUnavailable();
            RequestMenuQuit(window, pid);

            // The app's own Quit menu handles active work and may ask the user to confirm.
            if (await AwaitMenuExit(app, 30000)) return;
        }
        throw new InvalidOperationException(T("Codex 仍在运行。本次重开已取消，准备好后可以重试。",
            "Codex is still open. The restart was cancelled. Try again when ready.",
            "Codex は引き続き実行中です。再起動を中止しました。準備ができたら再試行してください。"));
    }

    static InvalidOperationException WindowUnavailable() {
        return new InvalidOperationException(T("无法确认 Codex 主窗口。请选中普通 Codex 窗口，松开快捷键后重试。",
            "Could not confirm the Codex window. Select its main window, release any modifier keys, and try again.",
            "Codex のウィンドウを確認できません。メインウィンドウを選び、修飾キーを離して再試行してください。"));
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr window);
    [DllImport("user32.dll")] static extern uint SendInput(uint count, KeyInput[] input, int size);
    [StructLayout(LayoutKind.Sequential)] struct KeyboardInput {
        public ushort key, scan;
        public uint flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)] struct MouseInput {
        public int x, y;
        public uint data, flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)] struct InputUnion {
        [FieldOffset(0)] public KeyboardInput keyboard;
        [FieldOffset(0)] public MouseInput mouse;
    }
    [StructLayout(LayoutKind.Sequential)] struct KeyInput {
        public uint type;
        public InputUnion data;
        public KeyInput(ushort key, bool up) {
            type = 1;
            data = new InputUnion { keyboard = new KeyboardInput { key = key, flags = up ? 2u : 0u } };
        }
    }
    static bool CanSendQuit(IntPtr window, int pid) {
        uint owner;
        return window != IntPtr.Zero && GetForegroundWindow() == window && IsWindowEnabled(window) &&
            GetWindowThreadProcessId(window, out owner) != 0 && owner == pid &&
            new[] { 16, 17, 18, 91, 92, 81 }.All(key => GetAsyncKeyState(key) >= 0);
    }
    static void RequestMenuQuit(IntPtr window, int pid) {
        // Codex's Windows File > Quit accelerator. Submit the full chord in one input batch
        // after checking foreground HWND/PID, so the menu uses the app's usual quit lifecycle.
        KeyInput[] keys = { new KeyInput(17,false), new KeyInput(81,false), new KeyInput(81,true), new KeyInput(17,true) };
        if (!CanSendQuit(window, pid) || SendInput(4, keys, Marshal.SizeOf(typeof(KeyInput))) != 4)
            throw WindowUnavailable();
    }

    async Task<bool> OpenCodex(bool themed) {
        if (busy) return false;
        busy = true;
        foreach (var button in buttons) button.Enabled = false;
        try {
            uint existingTheme = await Task.Run((Func<uint>)RunningThemePid);
            uint pid = themed ? existingTheme : 0;
            if (pid == 0 && FindCodex(false) != 0 && (themed || existingTheme != 0))
                await QuitCurrentCodex();
            closing.Token.ThrowIfCancellationRequested();
            bool alreadyOpen = pid != 0;
            if (!alreadyOpen) {
                if (themed && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x => x.Port == Port))
                    throw new InvalidOperationException(T("主题端口已被占用。","The theme port is already in use.","テーマ用のポートは既に使用中です。"));
                status.Text = T("正在启动 Codex…","Starting Codex…","Codex を起動しています…");
                pid = ActivateCodex(themed ? "--remote-debugging-address=127.0.0.1 --remote-debugging-port=" + Port : "");
            }
            if (themed) await ApplyStyle(pid);
            closing.Token.ThrowIfCancellationRequested();
            if (alreadyOpen && quickLaunch) RaiseCodex(pid);
            status.Text = themed
                ? T("主题已应用。点击头像上方的炸弹头可编辑外观。","Theme applied. Use the bomb head above your avatar to edit its appearance.","テーマを適用しました。アバターの上のボムヘッドで外観を変更できます。")
                : T("已启动原生 Codex。","Native Codex is open.","標準の Codex を起動しました。");
            return true;
        } catch (OperationCanceledException) {
            return false;
        } catch (Exception ex) {
            if (!IsDisposed) status.Text = T("启动未完成。 ","Could not start the theme. ","起動できませんでした。") + ex.Message;
            return false;
        } finally {
            busy = false;
            if (!IsDisposed) foreach (var button in buttons) button.Enabled = true;
        }
    }

    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);

    static void RaiseCodex(uint pid) {
        using (var app = Process.GetProcessById((int)pid)) {
            IntPtr window = app.MainWindowHandle;
            if (window == IntPtr.Zero) {
                uint ignored;
                ((IActivation)new ActivationManager()).ActivateApplication(StoreApp, "", 2, out ignored);
                return;
            }
            if (IsIconic(window)) ShowWindowAsync(window, 9); // SW_RESTORE
            SetForegroundWindow(window);
        }
    }

    static uint RunningThemePid() {
        if (!IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(x => x.Port == Port)) return 0;
        var pid = ListenerPid();
        if (pid == 0) return 0;
        try {
            using (var process = Process.GetProcessById((int)pid)) {
                if (IsUserCodex(process))
                    return pid;
            }
        } catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        throw UnexpectedListener();
    }

    static bool VerifyListener(uint pid) {
        uint actual = ListenerPid();
        if (actual == 0) return false;
        if (actual != pid) throw UnexpectedListener();
        return true;
    }

    static Exception UnexpectedListener() {
        return new InvalidOperationException(T("主题端口的地址或所属进程与 Codex 不符。",
            "The theme port does not belong to Codex on loopback.","テーマ用ポートのアドレスまたは所有プロセスが Codex と一致しません。"));
    }

    static uint ListenerPid() {
        using (var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netstat.exe"), "-ano -p tcp") {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true
        })) {
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            var rows = Regex.Matches(output, @"(?m)^\s*TCP\s+(\S+):" + Port + @"\s+(?:0\.0\.0\.0|\[::\]):0\s+\S+\s+(\d+)\s*$");
            if (rows.Count == 0) return 0;
            uint pid;
            if (rows.Count != 1 || rows[0].Groups[1].Value != "127.0.0.1" || !UInt32.TryParse(rows[0].Groups[2].Value, out pid))
                throw UnexpectedListener();
            return pid;
        }
    }

    static string Artwork(string resource, string mime = "image/webp") {
        using (var art = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (var data = new MemoryStream()) {
            art.CopyTo(data);
            return "url(\"data:" + mime + ";base64," + Convert.ToBase64String(data.ToArray()) + "\")";
        }
    }

    static string ReadText(string name) {
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var reader = new StreamReader(input, Encoding.UTF8)) return reader.ReadToEnd();
    }

    static string BuildStyle() {
        return ":root{--cafe-motion:" + Artwork("Animated") + ";--cafe-still:" + Artwork("Still") +
            ";--daisy-motion:" + Artwork("Daisy", "video/mp4") + ";--daisy-still:" + Artwork("DaisyStill") + ";--reze-glance:" + Artwork("Glance") + "}" + ReadText("SettingsCss");
    }

    static async Task ApplyStyle(uint pid) {
        string expression = "(() => { if (location.protocol !== 'app:' || location.hostname !== '-' || top !== self) return false;" +
            "if (!window.CodexSkinControls) {" + ReadText("ControlsJs") + "\n;} return " +
            ReadText("SettingsJs").Trim() + "(" + Json.Serialize(BuildStyle()) + "," +
            Json.Serialize(language.Name) + ",true);})()";
        using (var handler = new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        using (var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(2) }) {
            for (int attempt = 0; attempt < 40; attempt++) {
                if (await Task.Run(() => VerifyListener(pid))) {
                    string payload = null;
                    try { payload = await http.GetStringAsync(Origin + "/json/list"); }
                    catch (HttpRequestException) { }
                    catch (TaskCanceledException) { }
                    if (payload != null) {
                        var targets = Json.Deserialize<Dictionary<string, string>[]>(payload);
                        foreach (var target in targets) {
                            string url, socket;
                            Uri page, ws;
                            if (!target.TryGetValue("type", out url) || url != "page" ||
                                !target.TryGetValue("url", out url) || !Uri.TryCreate(url, UriKind.Absolute, out page) ||
                                page.Scheme != "app" || page.Host != "-" ||
                                !target.TryGetValue("webSocketDebuggerUrl", out socket) ||
                                !Uri.TryCreate(socket, UriKind.Absolute, out ws) || ws.Scheme != "ws" ||
                                ws.Host != "127.0.0.1" || ws.Port != Port ||
                                ws.UserInfo.Length != 0 || ws.Query.Length != 0 || ws.Fragment.Length != 0 ||
                                !Regex.IsMatch(ws.AbsolutePath, @"^/devtools/page/[A-Za-z0-9_-]+$")) continue;
                            if (await ApplyToWindow(ws, expression)) return;
                        }
                    }
                }
                await Task.Delay(500);
            }
        }
        throw new InvalidOperationException(T("无法确认 Codex 已加载主题。","Codex did not confirm that the theme loaded.","Codex でテーマの読み込みを確認できませんでした。"));
    }

    static async Task<bool> ApplyToWindow(Uri target, string expression) {
        using (var socket = new ClientWebSocket())
        using (var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
        using (var result = new MemoryStream()) {
            socket.Options.Proxy = null;
            try {
                await socket.ConnectAsync(target, limit.Token);
                var bytes = Encoding.UTF8.GetBytes(Json.Serialize(new { id = 1, method = "Runtime.evaluate",
                    @params = new { expression = expression, returnByValue = true } }));
                await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, limit.Token);
                var buffer = new byte[4096];
                WebSocketReceiveResult frame;
                do {
                    frame = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), limit.Token);
                    if (frame.MessageType != WebSocketMessageType.Text) return false;
                    result.Write(buffer, 0, frame.Count);
                } while (!frame.EndOfMessage);
                var reply = Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(result.ToArray()));
                object outer, inner, value;
                return reply.TryGetValue("result", out outer) &&
                    ((Dictionary<string, object>)outer).TryGetValue("result", out inner) &&
                    ((Dictionary<string, object>)inner).TryGetValue("value", out value) && Object.Equals(value, true);
            } catch (OperationCanceledException) { return false; }
            catch (WebSocketException) { return false; }
        }
    }
}
