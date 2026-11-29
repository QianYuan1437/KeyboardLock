# Interception

KeyboardLock uses [Interception v1.0.1](https://github.com/oblitum/Interception/releases/tag/v1.0.1) by Francisco Lopes da Silva. The Windows package includes a modified user-mode library, its corresponding C sources and the LGPL v3 / GPL v3 texts. The kernel driver and installer come separately from upstream.

The baseline is [upstream commit 513556e](https://github.com/oblitum/Interception/tree/513556e660893ca294b2e287143abb40a9170bb3/library). On 2026-11-29 KeyboardLock added one exported operation to the library to return the result of the per-keyboard filter write. The original void setter discards that result. The Windows 11 guest captured a real emulated keyboard event while the original getter reported zero. The build produces a replaceable shared library named `KeyboardLock.Filter.dll`. The full build instructions are in the [project repository](https://github.com/QianYuan1437/KeyboardLock#构建).

The application source is MIT licensed. The Interception author provides separate terms for non-commercial and commercial use. See the [licensing terms](https://github.com/oblitum/Interception#license), [library source](https://github.com/oblitum/Interception/tree/v1.0.1/library), [LGPL v3](https://www.gnu.org/licenses/lgpl-3.0.html) and [GPL v3](https://www.gnu.org/licenses/gpl-3.0.html).

To rebuild only the shared library, extract `Interception-source.zip`, open an x64 Native Tools Command Prompt in that directory and run the following command. Close KeyboardLock before replacing its DLL.

```cmd
cl /nologo /O2 /MT /LD /DINTERCEPTION_EXPORT /D_CRT_SECURE_NO_WARNINGS interception.c /link /OUT:KeyboardLock.Filter.dll
```
