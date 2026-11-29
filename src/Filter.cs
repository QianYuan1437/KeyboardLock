using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace KeyboardLock
{
    internal interface IFilter : IDisposable
    {
        string HardwareId(int slot);
        bool Filtered(int slot);
        void Filter(int slot, bool on);
        int Wait(int milliseconds);
        bool Read(int slot, out Stroke stroke);
        bool Forward(int slot, ref Stroke stroke);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Stroke { public ushort Code, State; public uint Information; }

    internal sealed class Driver : IFilter
    {
        private IntPtr context;
        private const string Library = "interception.dll";
        // Only these seven bits are defined for keyboards in interception.h.
        // Reserved bits from FILTER_KEY_ALL need not survive a round trip.
        internal const ushort KeyboardMask = 0x007f;
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int Predicate(int slot);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr interception_create_context();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void interception_destroy_context(IntPtr ctx);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint interception_get_hardware_id(IntPtr ctx, int slot, [Out] byte[] buffer, uint size);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern ushort interception_get_filter(IntPtr ctx, int slot);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void interception_set_filter(IntPtr ctx, Predicate select, ushort filter);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int interception_wait_with_timeout(IntPtr ctx, uint milliseconds);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int interception_receive(IntPtr ctx, int slot, out Stroke stroke, uint count);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int interception_send(IntPtr ctx, int slot, ref Stroke stroke, uint count);

        internal Driver()
        {
            context = interception_create_context();
            if (context == IntPtr.Zero)
                throw new InvalidOperationException("无法连接键盘过滤驱动。请查看驱动说明，或退出其他占用驱动的程序。");
        }
        public string HardwareId(int slot)
        {
            var bytes = new byte[4096];
            uint count = interception_get_hardware_id(context, slot, bytes, (uint)bytes.Length);
            if (count == 0 || count > bytes.Length || count % 2 != 0) return "";
            return Encoding.Unicode.GetString(bytes, 0, (int)count).Split('\0')[0];
        }
        internal ushort Mask(int slot) { return interception_get_filter(context, slot); }
        public bool Filtered(int slot) { return (Mask(slot) & KeyboardMask) == KeyboardMask; }
        public void Filter(int slot, bool on)
        {
            interception_set_filter(context, n => n == slot ? 1 : 0, (ushort)(on ? KeyboardMask : 0));
        }
        public int Wait(int milliseconds) { return interception_wait_with_timeout(context, (uint)milliseconds); }
        public bool Read(int slot, out Stroke stroke) { return interception_receive(context, slot, out stroke, 1) == 1; }
        public bool Forward(int slot, ref Stroke stroke) { return interception_send(context, slot, ref stroke, 1) == 1; }
        public void Dispose()
        {
            if (context != IntPtr.Zero) interception_destroy_context(context);
            context = IntPtr.Zero;
        }
    }

    internal sealed class FilterSession : IDisposable
    {
        private readonly IFilter driver;
        private readonly Dictionary<int, string> targets;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly Thread worker;
        private static readonly StringComparer Ids = StringComparer.OrdinalIgnoreCase;
        private bool disposed;

        internal static Dictionary<int, string> Match(Keyboard[] devices, IFilter filter)
        {
            var candidates = devices.Where(k => k.Group != null).ToArray();
            if (candidates.Length == 0 || candidates.Select(k => k.Group).Distinct(Ids).Count() != 1)
                throw new InvalidOperationException("未能唯一识别内置键盘。");
            var slots = Enumerable.Range(1, 10).ToDictionary(n => n, filter.HardwareId);
            var targets = new Dictionary<int, string>();
            foreach (var k in candidates)
            {
                if (k.State != KeyState.Ready || String.IsNullOrEmpty(k.HardwareId) ||
                    devices.Count(other => Ids.Equals(other.HardwareId, k.HardwareId)) != 1)
                    throw new InvalidOperationException("内置键盘状态异常，或硬件标识与另一设备重复。");
                var matches = slots.Where(pair => Ids.Equals(pair.Value, k.HardwareId)).ToArray();
                if (matches.Length != 1) throw new InvalidOperationException("驱动无法唯一匹配内置键盘接口。");
                targets.Add(matches[0].Key, k.HardwareId);
            }
            return targets;
        }

        internal FilterSession(IKeyboards devices, IFilter filter, Action<string> ended)
        {
            driver = filter;
            try
            {
                targets = Match(devices.Scan(), driver);
                foreach (var pair in targets)
                {
                    if (!Ids.Equals(driver.HardwareId(pair.Key), pair.Value))
                        throw new InvalidOperationException("键盘连接已变化。");
                    driver.Filter(pair.Key, true);
                    if (!driver.Filtered(pair.Key)) throw new InvalidOperationException("驱动未确认关闭。");
                }
                worker = new Thread(() => Pump(ended)) { IsBackground = true };
                worker.Start();
            }
            catch { driver.Dispose(); stop.Dispose(); throw; }
        }

        private void Pump(Action<string> ended)
        {
            string failure = null;
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (!stop.WaitOne(0))
                {
                    int slot = driver.Wait(75);
                    if (slot != 0)
                    {
                        if (slot < 1 || slot > 10) throw new InvalidOperationException("驱动返回了非键盘接口。");
                        Stroke key;
                        if (!driver.Read(slot, out key)) throw new InvalidOperationException("读取键盘接口失败。");
                        string expected;
                        if (!targets.TryGetValue(slot, out expected) || !Ids.Equals(driver.HardwareId(slot), expected))
                        {
                            if (!driver.Forward(slot, ref key)) throw new InvalidOperationException("转交设备输入失败。");
                            throw new InvalidOperationException("键盘连接已变化，已结束过滤。");
                        }
                        // Consume this stroke only. No key history is retained.
                    }
                    if (clock.ElapsedMilliseconds < 750) continue;
                    if (targets.Any(p => !Ids.Equals(driver.HardwareId(p.Key), p.Value) || !driver.Filtered(p.Key)))
                        throw new InvalidOperationException("键盘接口已断开，已结束过滤。");
                    clock.Restart();
                }
            }
            catch (Exception e) { failure = e.Message; }
            finally
            {
                driver.Dispose();
                if (failure != null) ended(failure);
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            stop.Set();
            worker.Join();
            stop.Dispose();
        }
    }
}
