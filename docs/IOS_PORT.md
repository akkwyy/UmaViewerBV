# iOS port

Target editor: Unity 2022.3.62f3c1 (China edition).

Required editor modules:

- iOS Build Support
- Windows Build Support (IL2CPP)

## First milestone

Export a Unity-generated Xcode project from Windows without changing the upstream desktop or Android behavior.

Use:

```text
UmaViewer > iOS > Export Xcode Project
```

or run batch mode with:

```text
-executeMethod UmaViewer.EditorTools.BuildIos.ExportFromCommandLine
```

The generated project is written to `Builds/iOS` and remains ignored by Git.

## Platform behavior in the first pass

- CySpring uses the arm64 iOS static library at `Assets/Plugins/iOS/libUmaSpringNative.a` and is linked through `__Internal`.
- Live MP4 export is hidden and rejected on iOS. It still works on Windows and Android.
- Standalone mode is recognized on iOS, but rebuilding game databases is still Windows/Android-only.
- SQLite3MC 2.7.1 is built as an arm64 iOS static library at `Assets/Plugins/iOS/libsqlite3mc.a` and linked through `__Internal`.
- iOS requires prebuilt `meta_umaviewer` and `master_umaviewer.mdb` in the configured standalone data path.
- File picker, sharing, safe-area layout, and a native VideoToolbox encoder are follow-up work.

## Bundle settings

The editor script currently applies:

- Bundle ID: `com.yuweisha.umaviewerbv`
- Minimum iOS: `15.0`
- Architecture: ARM64
- Scripting backend: IL2CPP
- Graphics API: Metal
- Device family: iPhone and iPad
- Default orientation: landscape
- `UIFileSharingEnabled = true`，允许通过 Files / Finder 访问 App 的 Documents。

## GitHub Actions

`.github/workflows/build-ios.yml` 是手动触发的 macOS 工作流。默认构建 `local/ios`，先导出 Xcode 工程，再用 Xcode 构建未签名 IPA。

运行前需要在仓库 Secrets 中配置 `UNITY_LICENSE` 或 `UNITY_SERIAL`，以及 `UNITY_EMAIL`、`UNITY_PASSWORD`。CI 只上传 artifact，不发布 Release。

Windows 原生 OpenFruit 打包流程见 [Windows 构建 iOS IPA](WINDOWS_IOS_BUILD.md)。
