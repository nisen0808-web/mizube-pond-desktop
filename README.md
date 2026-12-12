# 水边的电车 · 完整离线包

[主仓库和使用说明](https://github.com/nisen0808-web/mizube-pond-desktop) · [按需下载单项文件](https://github.com/nisen0808-web/mizube-pond-desktop/releases/tag/v1.0.0)

1. 将本分支 ZIP 完整解压到较短的路径，例如 `D:\Pond`，保留其中的 `parts` 文件夹。
2. 需要 Python 3.10 或更高版本，无需安装第三方库。Windows 双击 `Unpack.cmd`，其他平台在此目录运行 `python3 unpack.py`。
3. 脚本在当前目录创建 `Mizube`，逐包进行 SHA-256 校验，最后校验 1,642 个文件。解压后请再保留至少 5 GB 可用空间。
4. 打开 `Mizube/outputs`，其中有分镜、两张无损原画和 `Mizube_Living_Desktop.zip`。使用 Windows 桌面前，请先将这个 ZIP 解压到新目录。

离线还原期间不需要网络，不会更改桌面或删除已有文件。重跑会校验已存在的文件，内容有冲突时会停止。
