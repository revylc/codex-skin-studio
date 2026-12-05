// Compile with the .NET Framework csc.exe, then pass the built Studio EXE as the sole argument.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class QuickLaunchTests {
    const uint EventObjectShow = 0x8002;
    const uint RootWindow = 2;
    delegate void WindowEvent(IntPtr hook, uint eventId, IntPtr window, int objectId,
        int childId, uint eventThread, uint eventTime);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WindowEvent handler,
        uint process, uint thread, uint flags);
    [DllImport("user32.dll")]
    static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")]
    static extern IntPtr GetAncestor(IntPtr window, uint flags);

    delegate int RunQuick(Func<Task<bool>> apply, Func<string> failureMessage, Action<string> log);

    static void Require(bool condition, string message) {
        if (!condition) throw new Exception(message);
    }

    static async Task<bool> WaitForOwnProcess(Type launcherType) {
        using (var form = (Form)Activator.CreateInstance(launcherType, true))
        using (var process = Process.GetCurrentProcess()) {
            var wait = launcherType.GetMethod("AwaitMenuExit", BindingFlags.Instance | BindingFlags.NonPublic);
            var label = (Label)launcherType.GetField("status", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
            string initialStatus = label.Text;
            // Exercise the real slow-quit branch without sending a quit command to any app.
            bool exited = await (Task<bool>)wait.Invoke(form, new object[] { process, 4000 });
            Require(!exited && label.Text != initialStatus, "The delayed quit-status update did not run.");
            Require(!form.Visible, "The delayed quit-status update showed the management form.");
            return exited;
        }
    }

    static void Check(RunQuick run, Type launcherType, string scenario) {
        int windowsShown = 0, applyCalls = 0;
        bool visibleForm = false;
        bool resumedOnSta = false;
        WindowEvent observe = delegate(IntPtr hookHandle, uint eventId, IntPtr window, int objectId,
                                      int childId, uint threadId, uint eventTime) {
            if (objectId == 0 && childId == 0 && window != IntPtr.Zero) {
                // A short-lived window may have closed before its queued event was delivered.
                IntPtr root = GetAncestor(window, RootWindow);
                if (root == window || root == IntPtr.Zero) windowsShown++;
            }
        };
        IntPtr hook = SetWinEventHook(EventObjectShow, EventObjectShow, IntPtr.Zero, observe,
            (uint)Process.GetCurrentProcess().Id, 0, 0);
        if (hook == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
        var messages = new List<string>();
        int callerThread = Thread.CurrentThread.ManagedThreadId;
        try {
            int code = run(async delegate {
                applyCalls++;
                visibleForm |= Application.OpenForms.Cast<Form>().Any(form => form.Visible);
                await Task.Delay(50);
                resumedOnSta = Application.MessageLoop && Thread.CurrentThread.ManagedThreadId == callerThread;
                visibleForm |= Application.OpenForms.Cast<Form>().Any(form => form.Visible);
                if (scenario == "exception") throw new InvalidOperationException("simulated exception");
                if (scenario == "slow quit") return await WaitForOwnProcess(launcherType);
                return scenario == "success";
            }, delegate { return "simulated unconfirmed theme"; }, messages.Add);
            Application.DoEvents(); // Deliver any final queued window-show events.
            Require(applyCalls == 1 && resumedOnSta, "Apply did not run once on the pumped STA.");
            Require(code == (scenario == "success" ? 0 : 1), "Unexpected exit code " + code);
            if (scenario != "success") {
                string expected = scenario == "exception" ? "simulated exception" : "simulated unconfirmed theme";
                Require(messages.Any(message => message.Contains(expected)), "Unexpected diagnostics: " + String.Join(", ", messages));
            }
            Require(!visibleForm && windowsShown == 0, "A form or native top-level window was shown.");
            Console.WriteLine("PASS {0}: exit={1}, visibleForms=0, windowShowEvents=0", scenario, code);
        } finally {
            UnhookWinEvent(hook);
            GC.KeepAlive(observe);
        }
    }

    [STAThread]
    static int Main(string[] args) {
        try {
            if (args.Length != 1) throw new ArgumentException("Pass the built launcher EXE path.");
            var launcher = Assembly.LoadFrom(args[0]);
            var launcherType = launcher.GetType("Reze", true);
            var method = launcherType.GetMethod("RunQuick", BindingFlags.Static | BindingFlags.NonPublic);
            var run = (RunQuick)Delegate.CreateDelegate(typeof(RunQuick), method);
            using (var deadline = new System.Threading.Timer(delegate {
                Console.Error.WriteLine("FAIL: quick launch did not exit within 15 seconds.");
                Environment.Exit(1);
            }, null, 15000, Timeout.Infinite)) {
                foreach (string scenario in new[] { "success", "unconfirmed", "exception", "slow quit" }) Check(run, launcherType, scenario);
            }
            return 0;
        } catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
