using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;

[assembly: AssemblyTitle("KeyboardLock")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]

namespace KeyboardLock
{
    internal sealed class Panel
    {
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
        private readonly Window window;
        private readonly Button toggle, refresh;
        private readonly TextBlock status, detail;
        private readonly IKeyboards devices;
        private readonly Func<IFilter> open;
        private readonly Func<bool> keysHeld;
        private FilterSession active;
        private bool closed;

        internal Panel(Window window, IKeyboards devices, Func<IFilter> open, Func<bool> keysHeld = null)
        {
            this.window = window;
            this.devices = devices;
            this.open = open;
            this.keysHeld = keysHeld ?? (() => Enumerable.Range(8, 247).Any(key => (GetAsyncKeyState(key) & 0x8000) != 0));
            toggle = (Button)window.FindName("Toggle");
            refresh = (Button)window.FindName("Refresh");
            status = (TextBlock)window.FindName("Status");
            detail = (TextBlock)window.FindName("Detail");
            toggle.Click += delegate { Toggle(); };
            refresh.Click += delegate { Refresh(null); };
            ((Button)window.FindName("Guide")).Click += delegate {
                try { Process.Start(new ProcessStartInfo("https://qianyuan1437.github.io/KeyboardLock/#driver") { UseShellExecute = true }); }
                catch (Exception e) { detail.Text = e.Message; }
            };
            window.Closed += delegate {
                closed = true;
                SystemEvents.SessionSwitch -= SessionSwitch;
                SystemEvents.PowerModeChanged -= PowerChanged;
                Stop();
            };
            SystemEvents.SessionSwitch += SessionSwitch;
            SystemEvents.PowerModeChanged += PowerChanged;
            window.Dispatcher.ShutdownStarted += delegate { Stop(); };
            Refresh(null);
        }
        private void SessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.SessionLogoff)
                EndOnDesktopChange();
        }
        private void PowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend || e.Mode == PowerModes.Resume) EndOnDesktopChange();
        }
        private void EndOnDesktopChange()
        {
            window.Dispatcher.BeginInvoke(new Action(() => {
                if (!closed && active != null) { Stop(); Refresh("会话或电源状态已变化，已恢复输入。"); }
            }));
        }
        private void Stop()
        {
            if (active != null) active.Dispose();
            active = null;
        }
        private void Toggle()
        {
            if (active != null) { Stop(); Refresh(null); return; }
            try
            {
                // A modifier already held down would otherwise lose its key-up.
                if (keysHeld())
                {
                    detail.Text = "请先松开键盘上按住的键，再点击关闭。";
                    return;
                }
                FilterSession starting = null;
                starting = new FilterSession(devices, open(), reason =>
                    window.Dispatcher.BeginInvoke(new Action(() => {
                        if (closed || active != starting) return;
                        Stop(); Refresh(reason);
                    })));
                active = starting;
                status.Text = "已关闭输入";
                detail.Text = "现在可以放上蓝牙键盘。移开后，点击下方按钮恢复内置键盘。";
                toggle.Content = "开启内置键盘";
                refresh.IsEnabled = false;
            }
            catch (Exception e) { Refresh(e.Message); }
        }
        private void Refresh(string message)
        {
            refresh.IsEnabled = true;
            toggle.Content = "关闭内置键盘";
            toggle.IsEnabled = false;
            try
            {
                var all = devices.Scan();
                var count = all.Count(k => k.Group != null);
                if (count == 0) throw new InvalidOperationException("未识别到支持的 ACPI、PS/2 或 I²C 内置键盘。");
                using (var probe = open()) FilterSession.Match(all, probe);
                status.Text = "可正常输入";
                detail.Text = message ?? "请先松开按键，再关闭内置键盘。蓝牙键盘可继续输入。";
                toggle.IsEnabled = true;
            }
            catch (Exception e)
            {
                status.Text = "过滤未就绪";
                detail.Text = message ?? e.Message;
            }
        }
    }

    internal static class App
    {
        internal static Window LoadWindow()
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
                return (Window)XamlReader.Load(resource);
        }
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, @"Local\KeyboardLock.471B084B", out first))
            {
                if (!first) { MessageBox.Show("KeyboardLock 已在运行。", "KeyboardLock"); return; }
                var app = new Application();
                var window = LoadWindow();
                new Panel(window, new WindowsKeyboards(), () => new Driver());
                app.Run(window);
                GC.KeepAlive(mutex);
            }
        }
    }
}
