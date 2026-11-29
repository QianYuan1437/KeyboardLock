using System;
using System.Diagnostics;
using System.IO.Ports;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using KeyboardLock;

// Runs only in the disposable guest's interactive desktop. The hypervisor
// sends the same F6 key through the PS/2 and USB keyboard emulators.
internal static class Guest
{
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
    private static bool SawF6(int milliseconds)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < milliseconds)
        {
            if ((GetAsyncKeyState(0x75) & 0x8000) != 0) return true;
            Thread.Sleep(8);
        }
        return false;
    }
    public static int Main(string[] args)
    {
        if (args.SequenceEqual(new[] { "--crash-child" }))
        {
            using (var ready = EventWaitHandle.OpenExisting("KeyboardLockGuestReady"))
            using (new FilterSession(new WindowsKeyboards(), new Driver(), reason => Environment.Exit(2)))
            {
                ready.Set();
                Thread.Sleep(30000);
            }
            return 0;
        }
        using (var port = new SerialPort("COM2", 9600))
        {
            port.Encoding = System.Text.Encoding.UTF8;
            port.Open();
            try
            {
                var devices = new WindowsKeyboards();
                foreach (var k in devices.Scan()) port.WriteLine("KBD " + k.HardwareId + " internal=" + (k.Group != null));
                using (var driver = new Driver())
                {
                    for (int n = 1; n <= 10; n++) port.WriteLine("SLOT " + n + " " + driver.HardwareId(n));
                    foreach (var pair in FilterSession.Match(devices.Scan(), driver))
                    {
                        driver.Filter(pair.Key, true);
                        port.WriteLine("MASK set=0x" + Driver.KeyboardMask.ToString("X4")
                            + " read=0x" + driver.Mask(pair.Key).ToString("X4") + " id=" + driver.HardwareId(pair.Key));
                        port.WriteLine("PHASE capture");
                        int input = driver.Wait(10000);
                        Stroke down;
                        if (input != pair.Key || !driver.Read(input, out down))
                            throw new Exception("driver did not capture test key, slot=" + input);
                        int release = driver.Wait(2000);
                        Stroke up;
                        if (release != input || !driver.Read(release, out up) || down.Code != 0x40 || down.Code != up.Code ||
                            (down.State & 1) != 0 || (up.State & 1) == 0)
                            throw new Exception("driver did not capture the matching key-up");
                        port.WriteLine("CAPTURE make and break verified");
                        driver.Filter(pair.Key, false);
                        port.WriteLine("MASK clear=0x" + driver.Mask(pair.Key).ToString("X4"));
                    }
                }
                port.WriteLine("PHASE baseline");
                if (!SawF6(45000)) throw new Exception("missing baseline PS/2 input");
                Thread.Sleep(650);
                string failure = null;
                using (var session = new FilterSession(devices, new Driver(), reason => failure = reason))
                {
                    port.WriteLine("PHASE locked");
                    if (SawF6(5000)) throw new Exception("internal F6 reached desktop while locked");
                    port.WriteLine("PHASE external");
                    if (!SawF6(60000)) throw new Exception("external F6 failed");
                    if (devices.Scan().All(k => k.Group != null)) throw new Exception("no external keyboard present");
                }
                if (failure != null) throw new Exception(failure);
                Thread.Sleep(650);
                port.WriteLine("PHASE restore");
                if (!SawF6(45000)) throw new Exception("restored PS/2 F6 failed");
                Thread.Sleep(650);
                using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, "KeyboardLockGuestReady"))
                using (var child = Process.Start(new ProcessStartInfo(
                    System.Reflection.Assembly.GetExecutingAssembly().Location, "--crash-child") {
                    UseShellExecute = false, CreateNoWindow = true
                }))
                {
                    try
                    {
                        if (!ready.WaitOne(10000)) throw new Exception("child did not lock");
                        port.WriteLine("PHASE child");
                        if (SawF6(5000)) throw new Exception("child lock leaked input");
                    }
                    finally
                    {
                        if (!child.HasExited) child.Kill();
                        child.WaitForExit();
                    }
                }
                port.WriteLine("PHASE crash-recovery");
                if (!SawF6(45000)) throw new Exception("input did not recover after forced process exit");
                port.WriteLine("PASS guest");
                return 0;
            }
            catch (Exception e) { port.WriteLine("FAIL " + e); return 1; }
        }
    }
}
