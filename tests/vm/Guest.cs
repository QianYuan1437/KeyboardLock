using System;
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
    public static int Main()
    {
        using (var port = new SerialPort("COM2", 9600))
        {
            port.Open();
            try
            {
                var devices = new WindowsKeyboards();
                foreach (var k in devices.Scan()) port.WriteLine("KBD " + k.HardwareId + " internal=" + (k.Group != null));
                using (var driver = new Driver())
                    for (int n = 1; n <= 10; n++) port.WriteLine("SLOT " + n + " " + driver.HardwareId(n));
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
                port.WriteLine("PASS guest");
                return 0;
            }
            catch (Exception e) { port.WriteLine("FAIL " + e); return 1; }
        }
    }
}
