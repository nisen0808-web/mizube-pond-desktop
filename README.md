# 水边的电车 · Mizube Desktop 3.1 RC2

![水边的电车，富士山下的水塘和列车](https://raw.githubusercontent.com/nisen0808-web/mizube-pond-desktop/v3.0.0/releases/v3.0.0/pond.png)

Windows 10 / 11 x64 动态桌面，原画为 7680 × 2160。程序离线运行，四列车每五分钟循环。

[下载 3.1 RC2 候选版](https://github.com/nisen0808-web/mizube-pond-desktop/releases/tag/v3.1.0-rc.2) · [3.0 正式版](https://github.com/nisen0808-web/mizube-pond-desktop/releases/tag/v3.0.0) · [完整操作说明](desktop/使用说明.txt) · [早期版本与制作素材](https://github.com/nisen0808-web/mizube-pond-desktop/tree/archive-legacy-v3)

## 先预览

将 Windows x64 ZIP 解压到新目录，双击 `Preview.cmd`。按 1 至 4 看列车，按 7 看雪纳瑞起身，Esc 退出。单独预览不会替换桌面或修改登录项。

退出旧版后，双击 `Mizube.exe` 或在预览中点「设为桌面」。首次成功应用时默认开启当前用户登录自启，可以在托盘关闭。运行 `Restore.cmd` 可结束当前桌面。需要回到 3.0 时，在原目录重新运行旧版，并核对自启选项。

## 这次更新

- 锁屏、熄屏、断开会话或单个普通窗口盖住目标屏幕工作区时暂停。收到 DXGI 遮挡状态后约每 250 毫秒试探一次。半透明窗口和多窗口拼接不计入工作区覆盖。
- 电池供电最多 60 帧，系统省电模式最多 30 帧。托盘设置保存在当前用户目录，临时降帧和显示器断开不会改写选择。
- 桌面默认开启均匀帧间隔。上限设为 120 时，144 Hz 屏幕目标为 72 帧，165 Hz 屏幕为 82.5 帧。选「自动」可以跟随更高刷新率。副屏按设备名匹配刷新率分数。可选在列车间歇降至最多 60 帧。
- 预编译分层着色器，分批并行解码 PNG。保留 72 张原始贴图，只将使用中的 61 张嵌入 EXE。资源管理器重建桌面时保留健康设备和纹理。回退至软件渲染后，在播放期间约每 45 秒重试硬件。
- 原画为默认模式。托盘里的高效模式和低显存模式可以分别开启，切换完成前会暂时占用额外显存。

| 预览入口 | 渲染方式 | 注意事项 |
| --- | --- | --- |
| `Preview.cmd` | 原画，逐帧绘制天空 | 默认推荐 |
| `Preview-Efficient.cmd` | 30 Hz 天空缓存、倒影复用、裁剪六套图集 | 云层与局部采样有细微差别 |
| `Preview-LowMemory.cmd` | 高效模式再加六张图集的 BC7 压缩 | 有损，局部边缘色差更明显，不支持时回退 |

## 构建和验证

源码包可直接在 Windows x64 上执行下面的命令。仓库检出后请先进入 `desktop`。详细说明见 [开发文档](desktop/README.txt)。

```bat
Build.cmd
Build.cmd test
qa\CheckCpu.cmd
qa\CheckGpu.cmd
```

[Windows 构建工作流](.github/workflows/publish-v31.yml) 从同次提交的干净源码包编译，运行 CPU 检查，核对 ZIP、生成构建来源证明并在发布前验证。显卡检查在本机单独运行。EXE 未做 Windows 代码签名。安装 GitHub CLI 后可以验证下载的 Windows 包。

```sh
gh attestation verify Mizube_Desktop_3.1_RC2_Windows_x64.zip --repo nisen0808-web/mizube-pond-desktop --signer-workflow nisen0808-web/mizube-pond-desktop/.github/workflows/publish-v31.yml
```

## 本机测试记录

在同一台 Windows 电脑上，`Pacing30.exe` 对 380 至 404 秒场景按 120 Hz 离屏绘制 2,880 帧，分辨率 7680 × 2160。下表为一次顺序测试的 GPU 时间戳，受频率、驱动和负载影响。

| 模式 | 每帧平均耗时 | 第 95 百分位耗时 |
| --- | ---: | ---: |
| 3.0 | 0.878 ms | 1.282 ms |
| 3.1 RC2 原画 | 0.595 ms | 0.877 ms |
| 3.1 RC2 高效 | 0.577 ms | 2.007 ms |

缓存更新时单帧更重，高效模式在这轮的第 95 百分位耗时更高。隐藏窗口另测 2,400 帧，平均提交 119.94 帧/秒，有 1 次间隔超过 12 ms。实际显示帧率与能耗需要在目标电脑上测量。

- 在同轮 `Check.exe test-speed 7680 2160 360` 中，3.0 报告加载用时 5,243 ms，本版原画为 1,075 ms。另以 1024 × 288 绘制两遍 30 分钟循环，共 144,000 帧，按秒抽查的 1,800 对画面完全一致。
- 3.0 与本版默认模式导出的 14 张 1920 × 540 样本逐字节一致。原画与高效模式的 4 张 7680 × 2160 样本，RGB 每通道平均绝对差约 0.019/255，最大 37/255。
- 仅开启 BC7 相比原画约省 322 MiB。先开高效再开 BC7 约再省 268 MiB。数字按图集和各级 mip 计算，不含驱动分配、窗口缓冲及切换开销。BC7 在另 4 张 7680 × 2160 样本中，单通道最大差 122/255。
- 模拟会话和电源通知、遮挡状态、窗口重建、WARP 切回硬件均已检查。主屏做过实测，59.94/119.88 Hz 副屏使用模拟路径验证。尚未实测真实锁屏、断电、异刷新率多屏及驱动重启。

3.0 及更早的源码、素材、旧工作流和发布记录完整保存在 [归档分支](https://github.com/nisen0808-web/mizube-pond-desktop/tree/archive-legacy-v3)。3.1 分支只保留本版自包含的桌面项目和构建流程。
