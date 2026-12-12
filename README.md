# 水边的电车 · Mizube

日本乡间的夏日池塘，远处是稻田、道口和电车。这里保存了 32∶9 动态桌面的原画、分层、动画代码、导出工具和历次成品。

**[下载 Windows 动态桌面](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Living_Desktop.zip)**　·　[看视频预览](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Living_Preview.mp4)　·　[四车原分镜](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Four_Trains_Storyboard.png)　·　[全部 18 项下载](https://github.com/nisen0808-web/mizube-pond-desktop/releases/tag/v1.0.0)

[车身拉花原画 · 23040 × 6480 PNG](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Daylight_Livery_23040x6480.png)　·　[精修原画 · 15360 × 4320 PNG](https://github.com/nisen0808-web/mizube-pond-desktop/releases/download/v1.0.0/Mizube_Daylight_Fine_15360x4320.png)

![两列普通电车和两列新干线的四幅分镜](four-trains.jpg)

**上图是四列车的设计分镜。** 可运行的 Living 版保留原先的两节车厢和草地上的兔子。四列车、移除兔子和 240 帧属于下一版的设计目标。

## 完整下载

**[全部素材离线整包 ZIP · 约 3 GB](https://github.com/nisen0808-web/mizube-pond-desktop/archive/99e799ef5dea969ad191df2881987d46553b16d3.zip)**

一次下载全部原件和源码。请把 ZIP 解压到较短的路径，保留 parts 目录，Windows 双击 Unpack.cmd，其他平台运行 python3 unpack.py。需要 Python 3.10 或更高版本。解压后请再预留 5 GB 可用空间。脚本校验完成后，原画和独立成品位于 Mizube/outputs，分层位于 Mizube/work。

### 分项下载与断点恢复

只想使用动态壁纸时，下载上面的 Windows 桌面包即可。需要编辑原画或动画时，下载 [主分支 ZIP](https://github.com/nisen0808-web/mizube-pond-desktop/archive/refs/heads/main.zip)，解压后在有 `restore-assets.py` 的目录打开终端，使用 Python 3.10 或更高版本运行下面的命令。

```powershell
python restore-assets.py --dest Mizube --cache-dir cache
```

完整下载约 3.00 GB。保留下载缓存及还原的项目共需约 7.10 GB 空间。中断后可重跑同一条命令，已完整下载的文件会通过校验后复用。省去 `--cache-dir cache` 可在还原后自动移除临时包。

只取四车分镜及列车素材时可运行

```powershell
python restore-assets.py --dest Mizube --only Mizube_Four_Trains_Storyboard.png --only Mizube-01-Four-Trains.zip --only Mizube-00-Sources.zip
```

| 素材包 | 主要内容 |
| --- | --- |
| 00、01 | 制作源码，普通车和新干线车身、倒影、分镜原图及定位数据 |
| 02、03 | 底图、遮挡图层、树叶、动物姿态和分件 |
| 04、05 | 横幅绘画和大幅输出，最高 61440 × 17280 JPG |
| 06、07 | 分区原画、岸边细节、轨道和透视调整素材 |
| 08、09、10 | 自动播放、早期插画版本及水塘原型 |
| Autoplay、Smooth、Living | 三代独立桌面包。部分场景图层和视频由还原工具从这些包里提取 |

如使用 Git 只获取源码，请选 `git clone --single-branch --branch main https://github.com/nisen0808-web/mizube-pond-desktop.git`。单独的 `archive-v1` 分支用于封装发布文件，正常下载无需处理分块。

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
