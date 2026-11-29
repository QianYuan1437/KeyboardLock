# KeyboardLock

把蓝牙键盘放在笔记本上打字。KeyboardLock 提供一个鼠标可操作的开关，按设备过滤内置键盘，松开开关或关闭窗口即可恢复输入。

[项目主页](https://qianyuan1437.github.io/KeyboardLock/) · [下载 Windows x64 试用版](https://github.com/QianYuan1437/KeyboardLock/releases/download/v0.1.0/KeyboardLock-windows-x64.zip) · [全部版本](https://github.com/QianYuan1437/KeyboardLock/releases)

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

隔离测试使用的上游 `Interception.zip` 的 SHA-256 为 `AD038963D6413055765128B0B931F6E765147C9916DBA79E65D872B261F9AF10`，可用 `Get-FileHash .\Interception.zip` 核对。

## 验证

- **Windows 11 隔离测试通过。** 在全新 Windows 11 Enterprise LTSC x64 来宾里安装上游驱动并重启，用同一个 F6 验证模拟 PS/2 键盘输入被拦截、热插入的 USB 键盘输入到达桌面、正常开启恢复输入。强制终止正在过滤的进程后，PS/2 输入也恢复了。[完整按键与崩溃恢复记录](https://github.com/QianYuan1437/KeyboardLock/actions/runs/46245342702)
- **安装与卸载通过。** 独立的 Windows Server 2025 环境核对了驱动签名，卸载后键盘和鼠标类过滤器列表均恢复到安装前的值。[驱动安装与卸载记录](https://github.com/QianYuan1437/KeyboardLock/actions/runs/46244360743)
- **应用与网页通过。** 28 项检查覆盖复合键盘、蓝牙/USB/虚拟设备排除、标识冲突、部分失败回退、槽位更换、断开恢复和窗口开关。CI 另测发行程序启动退出、网页窄屏布局、鼠标与空格键切换。[Windows 构建与测试](https://github.com/QianYuan1437/KeyboardLock/actions/workflows/windows.yml)
- **硬件边界。** 隔离测试的外接设备是模拟 USB 键盘。蓝牙排除有自动化用例，具体笔记本与蓝牙键盘组合仍需实机验证。

PowerToys Keyboard Manager 的单键映射按虚拟键码查表，无法给内置键盘与蓝牙键盘的同一个键分别设置规则。本项目从设备标识确定过滤对象。[微软多键盘 FAQ](https://learn.microsoft.com/en-us/windows/powertoys/keyboard-manager#can-i-have-different-key-mappings-across-multiple-keyboards) · [映射源码](https://github.com/microsoft/PowerToys/blob/abe9f4ebc6535ea71cf13c20c3ffba59f1505530/src/modules/keyboardmanager/KeyboardManagerEngineLibrary/KeyboardEventHandlers.cpp#L420)

## 构建

在 x64 Windows 的 PowerShell 中运行 `.\tools\build.ps1 -Test`。构建需要 Visual Studio 的 x64 C++ 工具和 Windows SDK。脚本使用系统 C# 编译器，并从仓库内的源码编译用户态库，可离线运行。便携包输出到 `build/KeyboardLock-windows-x64.zip`。构建和默认测试只在项目目录写入文件。

应用源代码采用 MIT 许可。过滤驱动与库的授权见 [THIRD_PARTY.md](THIRD_PARTY.md)。
