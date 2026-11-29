# KeyboardLock

把蓝牙键盘放在笔记本上打字。KeyboardLock 提供一个鼠标可操作的开关，按设备过滤内置键盘，松开开关或关闭窗口即可恢复输入。

[项目主页](https://qianyuan1437.github.io/KeyboardLock/) · [Windows x64 下载](https://github.com/QianYuan1437/KeyboardLock/releases) · [Windows 自动化测试](https://github.com/QianYuan1437/KeyboardLock/actions/workflows/windows.yml)

## 使用

1. 阅读下方的驱动要求和测试记录，解压 Windows x64 发行包，保留同目录的 `KeyboardLock.Filter.dll`。
2. 运行 `KeyboardLock.exe`。界面会检查系统设备和驱动能否唯一匹配内置键盘。
3. 松开按键，点击 **关闭内置键盘**。显示 **已关闭输入** 后放上蓝牙键盘。
4. 移开蓝牙键盘，用鼠标点击 **开启内置键盘**，或关闭窗口。会话锁定、休眠或目标设备断开时也会结束过滤。

## 驱动与兼容性

使用 x64 Windows 和 .NET Framework 4.8。首次安装 Interception 时需要管理员权限和一次重启。日常运行应用使用普通用户权限。可以先打开应用查看检测结果。

应用识别由 ACPI 枚举的 PS/2 键盘，以及通过内置键盘控制器或 HID-over-I²C 枚举的键盘子接口。一个键盘有多个接口时，所有接口都必须成功匹配。USB 内置键盘、无法唯一匹配的机型会显示未就绪。电源键、固件 Fn 组合和独立消费控制接口由硬件或其他设备处理。

**安装前请阅读测试结果。** 上游声明测试范围至 Windows 10，部分 Windows 11 安全策略可能阻止驱动加载。上游还记录过设备反复热插拔后需要重启的情况。[上游说明](https://github.com/oblitum/Interception#driver-installation) · [已知问题](https://github.com/oblitum/Interception/issues/25)

- 安装。确认兼容后，从[上游发行页](https://github.com/oblitum/Interception/releases/tag/v1.0.1)下载 `Interception.zip`，在管理员终端进入 `command line installer`，执行 `.\install-interception.exe /install`，保存工作后自行重启。
- 卸载。先关闭 KeyboardLock，在同一目录执行 `.\install-interception.exe /uninstall`，然后重启。若 Windows 拒绝加载驱动，请保留现有安全设置。
- 工作机恢复。驱动涉及键盘和鼠标两个设备类。安装前可创建系统还原点。如果安装后两类设备都不能操作，可以在 Windows 恢复环境中选择系统还原并使用该还原点。[微软恢复说明](https://support.microsoft.com/en-us/windows/experience/backup-recovery/recovery-options-in-windows)

## 验证

- 本地测试覆盖内置复合键盘识别、蓝牙/USB/虚拟设备排除、硬件 ID 冲突、部分失败回退、槽位更换、断开恢复和窗口按钮。模拟驱动测试可在普通 Windows 上运行。
- Windows 原生只读测试会枚举当前键盘并实际调用随包 DLL。驱动未安装时，关闭按钮应不可用。
- 独立虚拟机测试设计为在一次性 Windows 11 来宾里安装驱动，以相同的 F6 测试 PS/2 键盘关闭、USB 键盘放行和 PS/2 恢复。运行结果见[隔离测试](https://github.com/QianYuan1437/KeyboardLock/actions/workflows/guest.yml)。该实验不能代替特定笔记本和蓝牙硬件的实测。

PowerToys Keyboard Manager 的单键映射按虚拟键码查表，无法给内置键盘与蓝牙键盘的同一个键分别设置规则。本项目从设备标识确定过滤对象。[微软多键盘 FAQ](https://learn.microsoft.com/en-us/windows/powertoys/keyboard-manager#can-i-have-different-key-mappings-across-multiple-keyboards) · [映射源码](https://github.com/microsoft/PowerToys/blob/abe9f4ebc6535ea71cf13c20c3ffba59f1505530/src/modules/keyboardmanager/KeyboardManagerEngineLibrary/KeyboardEventHandlers.cpp#L420)

## 构建

在 x64 Windows 的 PowerShell 中运行 `.\tools\build.ps1 -Test`。构建需要 Visual Studio 的 x64 C++ 工具和 Windows SDK。脚本使用系统 C# 编译器，并从仓库内的源码编译用户态库，可离线运行。便携包输出到 `build/KeyboardLock-windows-x64.zip`。构建和默认测试只在项目目录写入文件。

应用源代码采用 MIT 许可。过滤驱动与库的授权见 [THIRD_PARTY.md](THIRD_PARTY.md)。
