# 水边的电车 · Mizube

日本乡间的夏日池塘，远处是稻田、道口和电车。这里保存了 32∶9 动态桌面的原画、分层、动画代码、导出工具和历次成品。

![两列普通电车和两列新干线的四幅分镜](four-trains.jpg)

**上图是四列车的设计分镜。** 可运行的 Living 版保留原先的两节车厢和草地上的兔子。四列车、移除兔子和 240 帧属于下一版的设计目标。

## 仓库内容

| 目录 | 内容 |
| --- | --- |
| [concept4](work/living_master/concept4) | 新干线、双向行驶、倒影及四车分镜合成 |
| [concept3](work/living_master/concept3) | 加长的两列普通车、鱼龟姿态与场景定位 |
| [living2](work/living_master/living2) | 树叶、飞鸟、池水、动物动作与视频导出 |
| [pkg](work/living_master/pkg) | 分层场景、铁轨遮挡、光影和水面 |
| [smooth](work/living_master/smooth) | Windows 播放器与帧率检查工具 |
| [still_fine](work/still_fine) · [still_perspective](work/still_perspective) | 原画拼接、透视和细节调整 |

主分支提供源码和分镜预览。素材文件按 SHA-256 去重，清单对应 1,642 个路径，完整还原约 4.10 GB。[文件清单](manifest.json) · [下载包 SHA-256](SHA256SUMS)

## Windows 桌面

将 `Mizube_Living_Desktop.zip` 完整解压到新目录。双击 `Preview.cmd` 预览，`Apply-Wallpaper.cmd` 应用，`Restore-Wallpaper.cmd` 恢复原壁纸。便携播放器适用于 Windows 10 / 11 x64，依赖 Microsoft Edge WebView2 Runtime。

同一画面有两条 7680 × 2160 静音视频，均循环 32 秒。可直接播放包里的 `scene.mp4`（60 fps）或 `scene120.mp4`（120 fps）。播放器会按刷新率和解码能力选择帧率。

## 文件说明

[还原工具](restore-assets.py) 只依赖 Python 标准库。运行 `python restore-assets.py --list` 查看文件名。使用本地完整的下载包时，运行 `python restore-assets.py --packs-dir packs --dest Mizube`。该工具会校验每个下载包和还原后的文件，遇到内容不一致的同名文件会停止。多个版本共用相同的图片及视频，直接分别解压部分 ZIP 无法还原全部路径。

历史制作脚本保留原来的相对目录，部分脚本依赖 FFmpeg、Node.js、浏览器及图像处理库。已移除本机用户目录和调试记录。桌面运行无需安装这些制作工具。

早期实拍实验引用的 [锦鲤](https://www.pexels.com/video/koi-fishes-856951/) 和 [林溪](https://www.pexels.com/video/stream-in-forest-13879922/) 可从 Pexels 原页面获取。归档不包含这两段实拍视频及其衍生视频包。第三方组件的许可见各自随附文件。
