using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;


namespace KeyboardLock
{
    internal enum KeyState { Ready, Disabled, Fault }

    internal sealed class Keyboard
    {
        public string Id, Group, HardwareId;
        public KeyState State;
    }

    internal interface IKeyboards
    {
        Keyboard[] Scan();
    }

    internal static class Identity
    {
        // Inspect only the keyboard itself or its immediate HID transport.
        // A USB/Bluetooth keyboard can also have ACPI much further up its tree.
        internal static string Group(string id, string parent, string service,
                                     string transportService, IEnumerable<string> transportIds)
        {
            if (id.StartsWith(@"ACPI\", StringComparison.OrdinalIgnoreCase) &&
                String.Equals(service, "i8042prt", StringComparison.OrdinalIgnoreCase))
                return id;
            if (!id.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(service, "kbdhid", StringComparison.OrdinalIgnoreCase) ||
                !parent.StartsWith(@"ACPI\", StringComparison.OrdinalIgnoreCase))
                return null;
            var known = new[] { @"ACPI\PNP0303", "*PNP0303", @"ACPI\PNP030B", "*PNP030B" };
            if (known.Intersect(transportIds, StringComparer.OrdinalIgnoreCase).Any() ||
                String.Equals(transportService, "hidi2c", StringComparison.OrdinalIgnoreCase))
                return parent;
            return null;
        }
    }

    internal sealed class WindowsKeyboards : IKeyboards
    {
        private const string KeyboardClass = "{4d36e96b-e325-11ce-bfc1-08002be10318}";
        private const uint PresentClass = 0x300, BufferSmall = 0x1a, NoDevNode = 0x0d;

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Get_Device_ID_ListW(string filter, [Out] char[] ids, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_Child(out uint child, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Get_Device_IDW(uint node, StringBuilder id, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern uint CM_Get_DevNode_Registry_PropertyW(uint node, uint property,
            out uint type, [Out] byte[] bytes, ref uint length, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);



        private static void Check(uint result, string action)
        {
            if (result != 0)
                throw new InvalidOperationException(String.Format("{0}失败（Windows CM 0x{1:X2}）。", action, result));
        }

        private static string[] Property(uint node, uint key)
        {
            uint size = 0, type;
            if (CM_Get_DevNode_Registry_PropertyW(node, key, out type, null, ref size, 0) != BufferSmall)
                return new string[0];
            var buffer = new byte[size];
            Check(CM_Get_DevNode_Registry_PropertyW(node, key, out type, buffer, ref size, 0), "读取设备");
            return Encoding.Unicode.GetString(buffer, 0, (int)size).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static uint Locate(string id)
        {
            uint node;
            Check(CM_Locate_DevNodeW(out node, id, 0), "定位键盘");
            return node;
        }

        private static KeyState Status(uint node)
        {
            uint status, problem;
            Check(CM_Get_DevNode_Status(out status, out problem, node, 0), "读取键盘状态");
            if (problem == 22) return KeyState.Disabled; // CM_PROB_DISABLED
            return problem == 0 && (status & 8) != 0 ? KeyState.Ready : KeyState.Fault;
        }

        private static Keyboard Inspect(string id, uint node)
        {
            uint parent, child;
            var key = new Keyboard { Id = id, HardwareId = Property(node, 2).FirstOrDefault(), State = Status(node) };
            // Keep non-target keyboards in the inventory for collision detection.
            if (!Property(node, 9).Contains(KeyboardClass, StringComparer.OrdinalIgnoreCase) ||
                CM_Get_Child(out child, node, 0) != NoDevNode || CM_Get_Parent(out parent, node, 0) != 0)
                return key;
            var parentId = new StringBuilder(200);
            Check(CM_Get_Device_IDW(parent, parentId, (uint)parentId.Capacity, 0), "读取连接位置");
            key.Group = Identity.Group(id, parentId.ToString(), Property(node, 5).FirstOrDefault(),
                Property(parent, 5).FirstOrDefault(), Property(parent, 2).Concat(Property(parent, 3)));
            return key;
        }

        public Keyboard[] Scan()
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint size;
                Check(CM_Get_Device_ID_List_SizeW(out size, KeyboardClass, PresentClass), "枚举键盘");
                var ids = new char[size];
                uint result = CM_Get_Device_ID_ListW(KeyboardClass, ids, size, PresentClass);
                if (result == BufferSmall) continue;
                Check(result, "枚举键盘");
                return new string(ids).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(id => Inspect(id, Locate(id))).ToArray();
            }
            throw new InvalidOperationException("设备列表正在变化，请刷新后重试。");
        }

    }
}
