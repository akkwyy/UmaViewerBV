# Windows 构建 iOS IPA

本文记录本 fork 在 Windows 上生成未签名 IPA 的实际流程。该流程不使用 Mac，也不依赖 Xcode，使用 Unity 导出 iOS 工程，再由本地 patched OpenFruit 链接和打包。

> 仓库不附带 Unity、OpenFruit、LLVM、iPhoneOS SDK、`il2cpp-runtime.a`、`il2cpp-symbol-shims.o`、游戏数据或 IPA。以下工具和兼容产物必须在本机单独准备，且不要提交到仓库。

## 已验证环境

- Windows 11 x64
- Unity `2022.3.62f3c1`（中国版）
- iOS Build Support
- Windows Build Support (IL2CPP)
- patched OpenFruit
- LLVM 工具链（本文示例为 23.1.5）
- iPhoneOS SDK（本文示例为 iPhoneOS16.5.sdk）
- Python 3
- 7-Zip 或等价 ZIP 工具

目录通过环境变量配置，不要把个人绝对路径写进仓库：

```powershell
$UnityExe   = '<UnityRoot>\Editor\Unity.exe'
$ProjectDir = '<RepoRoot>'
$ToolsRoot  = '<ToolsRoot>'
$SdkRoot    = '<iPhoneOSSdkRoot>'
$OpenFruit  = '<OpenFruitRoot>\bin\openfruit.exe'
```

## 1. 导出 Unity iOS 工程

缓存和临时目录建议放在非系统盘：

```powershell
$env:UPM_CACHE_ROOT = '<CacheRoot>\Unity\cache'
$env:TEMP = '<CacheRoot>\Temp'
$env:TMP  = $env:TEMP

& $UnityExe -batchmode -nographics -quit `
  -projectPath $ProjectDir `
  -executeMethod UmaViewer.EditorTools.BuildIos.ExportFromCommandLine `
  -logFile '<RepoRoot>\iOS-export.log'
```

成功后应得到：

```text
<RepoRoot>\Builds\iOS\Unity-iPhone.xcodeproj
<RepoRoot>\Builds\iOS\Libraries\libiPhone-lib.a
<RepoRoot>\Builds\iOS\Libraries\libil2cpp.a
<RepoRoot>\Builds\iOS\Il2CppOutputProject\Source\il2cppOutput
```

## 2. 修改生成的 Xcode 工程

每次 Unity 重新导出后都要重新应用这些修改，导出产物不提交到 Git。

### UnityFramework

- 删除 `Images.xcassets` 的 PBXBuildFile、PBXFileReference 和 Resources 引用
- 删除 `UnityFramework` 对 `GameAssembly` target 的依赖
- `libGameAssembly.a` 的路径改为：

```text
Libraries/libGameAssembly.test.a
```

- `libil2cpp.a` 的路径改为：

```text
Libraries/il2cpp-runtime.a
```

### 主 App

四个构建配置都需要在 `OTHER_LDFLAGS` 中显式加入：

```text
-framework Foundation
-framework UIKit
```

同时删除 Unity 生成配置中的：

```text
$(OTHER_LDFLAGS_FRAMEWORK)
```

### Framework Info.plist

保留：

```xml
<key>NSPrincipalClass</key>
<string>UnityFramework</string>
```

## 3. 准备 IL2CPP 兼容库

将已准备的兼容运行时放到：

```text
Builds\iOS\Libraries\il2cpp-runtime.a
```

准备符号 shim 对象：

```text
Builds\iOS\Libraries\il2cpp-symbol-shims.o
```

这些文件是本机构建产物，不要提交到 Git。

使用 Unity 自带 IL2CPP 生成 iOS arm64 GameAssembly：

```powershell
$Il2Cpp = '<UnityRoot>\Editor\Data\il2cpp\build\deploy\il2cpp.exe'
$LibDir = '<RepoRoot>\Builds\iOS\Libraries'
$Generated = '<RepoRoot>\Builds\iOS\Il2CppOutputProject\Source\il2cppOutput'
$Cache = '<CacheRoot>\Il2Cpp\UmaViewerBV'

& $Il2Cpp --compile-cpp `
  --platform=iOS `
  --architecture=arm64 `
  --dont-deploy-baselib `
  "--baselib-directory=$LibDir" `
  "--generatedcppdir=$Generated" `
  "--outputpath=$LibDir\libGameAssembly.test.a" `
  "--cachedirectory=$Cache" `
  --configuration=Release `
  --dotnetprofile=unityaot-macos `
  '--tool-chain-path=<OpenFruitIOS toolchain>' `
  '--sysroot-path=<iPhoneOS sdk path>' `
  --additional-defines=IL2CPP_DEBUG=0 `
  --incremental-g-c-time-slice=3 `
  --profiler-report `
  --print-command-line `
  --jobs=8
```

将符号 shim 合并进 GameAssembly：

```powershell
& '<LLVMRoot>\bin\llvm-ar.exe' rcs `
  "$LibDir\libGameAssembly.test.a" `
  "$LibDir\il2cpp-symbol-shims.o"
```

检查关键符号：

```powershell
& '<LLVMRoot>\bin\llvm-nm.exe' --defined-only `
  "$LibDir\libGameAssembly.test.a" |
  Select-String 'GetReadableStackTrace|GetStacktracetNativeOption|GetiOSAppDocumentsDir|color_uquant_to_scrambled_pquant_tables|Il2CppCodeGenWriteBarrier'
```

生成代码和链接时常见问题：

- `InputSystemUIInputModule` 被还原成 `RuntimeObject` 时，需要在生成 C++ 中转成 `UnityEngine.Object*`
- `libiPhone-lib.a` 可能缺 `Stacktrace`、`Geo`、ASTC 量化表等符号
- `Stacktrace` 的 C++ 签名必须严格使用 `void* const*`
- 修改 shim 后必须用 `llvm-nm --defined-only` 核对 mangled name

## 4. OpenFruit 打包

设置 OpenFruit 环境变量。路径按本机实际位置替换：

```powershell
$env:OPENFRUIT_HOME = '<OpenFruitRoot>'
$env:OPENFRUIT_USER_STATE = '<OpenFruitUserState>'
$env:OPENFRUIT_CACHE_ROOT = '<OpenFruitCache>'
$env:OPENFRUIT_IOS_SDK = '<iPhoneOSSdkRoot>'
$env:OPENFRUIT_SWIFT_BIN = '<IOS toolchain>\usr\bin'
$env:OPENFRUIT_LLVM_BIN = '<OpenFruitRoot>\toolchains\llvm\23.1.5\bin'
$env:OPENFRUIT_SKIP_SWIFT = '1'
```

执行：

```powershell
& $OpenFruit package `
  '<RepoRoot>\Builds\iOS\Unity-iPhone.xcodeproj' `
  --scheme Unity-iPhone `
  --configuration Release `
  --sdk-path '<iPhoneOSSdkRoot>' `
  --cache-path '<OpenFruitCache>'
```

日志不要写进 `Builds\iOS` 内部，否则可能干扰 OpenFruit 的工程扫描。

## 5. 补图标和验收

OpenFruit 不执行 Xcode 的 asset catalog 编译流程。可以删除 `Images.xcassets` 引用，再向 IPA 的 `Payload/UmaViewerBV.app/` 放入松散 PNG 图标，例如：

```text
AppIcon.png
AppIcon20x20@2x.png
AppIcon20x20@3x.png
AppIcon29x29@2x.png
AppIcon29x29@3x.png
AppIcon40x40@2x.png
AppIcon40x40@3x.png
AppIcon60x60@2x.png
AppIcon60x60@3x.png
AppIcon76x76.png
AppIcon76x76@2x~ipad.png
```

图标权限必须为 `0644`。

交付前检查：

- ZIP 完整性
- 主程序为 arm64 Mach-O
- `LC_BUILD_VERSION` 的 `minos` 正确
- `CFBundleIdentifier`
- `CFBundleVersion` 和 `CFBundleShortVersionString`
- `MinimumOSVersion`
- `UIFileSharingEnabled`
- `UnityFramework` 的 `NSPrincipalClass`
- 图标文件和权限

## 6. 运行时日志

应用启动后会把运行日志写入 `Application.persistentDataPath/Logs`。iOS 上该目录位于 App 的 `Documents/Logs`，可通过 AFC/Files 读取。日志包含启动信息、Warning/Error、预载队列、Live 阶段和每 5 秒一次的内存/帧率心跳。

## 7. 不要提交的内容

以下内容只属于本机构建环境：

- OpenFruit 二进制、源码、缓存和用户状态
- LLVM、iOS SDK、toolchain
- Unity 安装目录、许可证和缓存
- `il2cpp-runtime.a`
- `il2cpp-symbol-shims.o`
- `Builds/`、`Logs/`、`.ipa`
- `meta_umaviewer`、`master_umaviewer.mdb`、`dat`
- 证书、描述文件、token

仓库只保留 Unity 工程源码、可复现的配置和文档。
