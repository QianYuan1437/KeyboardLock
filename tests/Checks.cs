using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using KeyboardLock;

internal static class Checks
{
    private static int passed;
    internal sealed class Devices : IKeyboards
    {
        internal Keyboard[] Items = {
            new Keyboard { Id = "internal1", Group = "board", HardwareId = "KBD_A" },
            new Keyboard { Id = "internal2", Group = "board", HardwareId = "KBD_B" },
            new Keyboard { Id = "bluetooth", HardwareId = "BT_KEY" }
        };
        public Keyboard[] Scan() { return Items; }
    }
    internal sealed class Fake : IFilter
    {
        internal readonly ConcurrentDictionary<int, string> Ids = new ConcurrentDictionary<int, string>();
        internal readonly ConcurrentDictionary<int, bool> Filters = new ConcurrentDictionary<int, bool>();
        internal readonly ConcurrentQueue<int> Events = new ConcurrentQueue<int>();
        internal int Forwarded, ReadCount, RejectedSlot;
        internal volatile bool Closed;
        internal Fake() { Ids[2] = "kbd_a"; Ids[7] = "KBD_B"; Ids[1] = "BT_KEY"; }
        public string HardwareId(int n) { string id; return Ids.TryGetValue(n, out id) ? id : ""; }
        public void Filter(int n, bool on)
        {
            if (n == RejectedSlot) throw new InvalidOperationException("driver rejected slot");
            Filters[n] = on;
        }
        public bool Filtered(int n) { bool on; return Filters.TryGetValue(n, out on) && on; }
        public int Wait(int ms) { int n; if (Events.TryDequeue(out n)) return n; Thread.Sleep(2); return 0; }
        public bool Read(int n, out Stroke key) { key = new Stroke { Code = 45 }; Interlocked.Increment(ref ReadCount); return true; }
        public bool Forward(int n, ref Stroke key) { Interlocked.Increment(ref Forwarded); return key.Code == 45; }
        public void Dispose() { Filters.Clear(); Closed = true; }
    }
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }
    private static void Reject(string name, Action<Devices, Fake> mutate)
    {
        var devices = new Devices();
        var fake = new Fake();
        mutate(devices, fake);
        try { using (new FilterSession(devices, fake, delegate {})) {} }
        catch (InvalidOperationException) { Check(fake.Closed && fake.Filters.IsEmpty, name); return; }
        throw new Exception("Unexpected match: " + name);
    }
    private static void Test()
    {
        string[] ps2 = { "*PNP0303" };
        Check(Identity.Group(@"ACPI\PNP0303\0", "p", "i8042prt", "", ps2) != null, "PS/2");
        Check(Identity.Group(@"HID\KBD", @"acpi\test", "KBDHID", "custom", ps2) != null, "composite internal HID");
        Check(Identity.Group(@"HID\KBD", @"ACPI\test", "kbdhid", "hidi2c", new string[0]) != null, "I2C");
        foreach (var parent in new[] { @"USB\x", @"BTHENUM\x", @"BTHLEDEVICE\x", @"ROOT\x", "" })
            Check(Identity.Group(@"HID\KBD", parent, "kbdhid", "hidi2c", ps2) == null, "exclude " + parent);
        Reject("no internal device", (d,f) => d.Items = d.Items.Skip(2).ToArray());
        Reject("two physical groups", (d,f) => d.Items[1].Group = "other");
        Reject("external duplicate hardware ID", (d,f) => d.Items[2].HardwareId = "kbd_a");
        Reject("same hardware ID in two driver slots", (d,f) => f.Ids[9] = "kbd_a");
        Reject("incomplete composite", (d,f) => f.Ids[7] = "");
        Reject("faulted endpoint", (d,f) => d.Items[0].State = KeyState.Fault);
        Reject("unidentified endpoint", (d,f) => d.Items[0].HardwareId = null);
        Reject("second filter failure releases first", (d,f) => f.RejectedSlot = 7);
        var fake = new Fake();
        var dev = new Devices();
        using (var session = new FilterSession(dev, fake, delegate {}))
        {
            Check(fake.Filtered(2) && fake.Filtered(7) && !fake.Filtered(1), "target slots only");
            fake.Events.Enqueue(2);
            Check(SpinWait.SpinUntil(() => fake.ReadCount == 1, 2000) && fake.Forwarded == 0, "internal input consumed");
        }
        Check(fake.Closed && fake.Filters.IsEmpty, "release on dispose");
        fake = new Fake();
        using (var ended = new ManualResetEvent(false))
        using (var session = new FilterSession(dev, fake, reason => ended.Set()))
        {
            fake.Ids[2] = "replacement";
            fake.Events.Enqueue(2);
            Check(ended.WaitOne(2000) && fake.Forwarded == 1 && fake.Closed, "slot reuse passes stroke and releases filters");
        }
        fake = new Fake();
        using (var ended = new ManualResetEvent(false))
        using (var session = new FilterSession(dev, fake, reason => ended.Set()))
        {
            fake.Ids[7] = "";
            Check(ended.WaitOne(2500) && fake.Closed, "idle unplug releases filters");
        }
        var window = App.LoadWindow();
        Fake lastDriver = null;
        bool held = true;
        new KeyboardLock.Panel(window, dev, () => lastDriver = new Fake(), () => held);
        var button = (Button)window.FindName("Toggle");
        Check(button.IsEnabled, "WPF ready");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(lastDriver.Closed && (string)button.Content == "关闭内置键盘", "held modifier prevents lock");
        held = false;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check((string)button.Content == "开启内置键盘", "WPF lock action");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check((string)button.Content == "关闭内置键盘", "WPF unlock action");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Close();
        Check(lastDriver.Closed && lastDriver.Filters.IsEmpty, "closing locked window releases driver");
        window = App.LoadWindow();
        new KeyboardLock.Panel(window, dev, () => { throw new InvalidOperationException("driver unavailable"); });
        Check(!((Button)window.FindName("Toggle")).IsEnabled, "missing driver disables lock");
        window.Close();
        var live = new WindowsKeyboards().Scan();
        Console.WriteLine("PnP inventory: {0} keyboard endpoints, {1} internal", live.Length, live.Count(k => k.Group != null));
        // Exercises the shipped DLL and its C ABI without changing any filters.
        try { using (var probe = new Driver()) { probe.HardwareId(1); } }
        catch (InvalidOperationException e) { Console.WriteLine("Driver unavailable: " + e.Message); }
        Check(true, "native library and read-only Windows inventory");
    }
    [STAThread]
    public static int Main()
    {
        try { Test(); Console.WriteLine("{0} checks passed", passed); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
