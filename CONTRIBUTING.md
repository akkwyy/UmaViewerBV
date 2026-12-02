# 反馈和 PR

这是个人 fork，不是官方仓库。上游 Windows/Android 也有的问题请发到 [上游 issues](https://github.com/Yuweisha/UmaViewerBV/issues)，iOS 构建、IL2CPP、OpenFruit、签包和启动问题放这个仓库。

## 分支

- `master` 跟上游，放 fork 声明、通用文档和必要维护。
- `local/ios` 放 iOS 移植代码，平台改动默认提到这里。
- 不要直接往 `master` 塞 iOS 功能代码。

## 提 Issue

请写清楚：

- 提交 hash 或分支
- Unity 版本和安装的模块
- 复现步骤或执行命令
- 报错 / 崩溃日志
- 设备型号、iOS 版本和安装方式

不要把 token、证书、Unity license、IPA、`meta`、`master.mdb` 或游戏资源贴上来。

## 本地构建

iOS 构建前置和命令见 [docs/IOS_PORT.md](https://github.com/akkwyy/UmaViewerBV/blob/local/ios/docs/IOS_PORT.md)。本地验证环境是 Unity `2022.3.62f3c1`，需要 iOS Build Support 和 Windows Build Support (IL2CPP)。

## PR

说清楚改了什么、会不会影响 Windows/Android、有没有碰平台相关代码。不要把 IPA、资源包、数据库和签名文件带进提交。
