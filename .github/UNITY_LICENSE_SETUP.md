# Unity CI 激活

`Activate.yml` 只生成 `.alf` 文件，不保存 license。

个人版：

1. 打开 Actions → Acquire activation file → Run workflow。
2. 下载生成的 artifact。
3. 打开 <https://license.unity3d.com/manual>，上传 `.alf`，下载 `.ulf`。
4. 在 Settings → Secrets and variables → Actions 里添加 `UNITY_LICENSE`、`UNITY_EMAIL`、`UNITY_PASSWORD`。
5. 复制完 `.ulf` 后退出 Unity Hub，释放本机的 Personal license 席位。

Plus / Pro 再加 `UNITY_SERIAL`。

不要把 `.alf`、`.ulf`、密码、serial 或 keystore 提交进仓库。
