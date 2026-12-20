Mizube Desktop 3.1 RC70   /   可重建源码与纹理

详见 RC70.md，以下含历史开发记录。运行成品只需 Mizube.exe。
Build.cmd 会在 obj 内自动生成六张纹理的普通和高效两套 BC7 数据，并生成两端共用的 Mizube.bc7 文件。源图保留。CPU 测试核对数据、损坏回退和交接，原生硬件测试另运行 qa\CheckNative65.cmd 和 obj\Efficient70.exe --gpu。
本包已包含全部渲染纹理，无需下载第一版或使用第三方开发工具即可重新编译。

在 Windows x64 下双击 Build.cmd，以系统的 C# 编译器生成 Mizube.exe。
在命令提示符执行 Build.cmd test 可生成 Check.exe，以下测试不会应用桌面。
  Check.exe test-time
  Check.exe test-loops 1024 288
  Check.exe test-window 1920 540
  Check.exe --host-test
  Check.exe test-final 7680 2160 0 4.9 6.4 7 9.1 21.3 65.2 66.65 81.1 153.45 209.1 227.45 300 382.1 1800

src 包含桌面图层管理、托盘、预览、云层与水面渲染、农人、蝴蝶、池畔生物、树叶与四列车时序代码。
assets 保留 72 张原 PNG。Build.rsp 列出当前使用的 60 张及预编译着色器包 obj/Scene.shaders，Build.cmd 和 build.py 共用这份清单。应用为 x64，目标是 Windows 10 / 11 桌面。
--host-test 用独立窗口模拟两种桌面结构，没有替换系统壁纸。
窗口通过 Present(0) 提交画面。主屏配合 DwmFlush，副屏按 GDI 设备名匹配 QueryDisplayConfig 的刷新率分数与 DXGI 输出。刷新率读取失败时使用 GDI。等待目标输出垂直消隐超时后，回退到高精度定时器，稍后自动重试。
Panel27 和 Continuous29 统计的是窗口帧间隔，无法测量物理面板实际显示的帧数。
运行前请先阅读 使用说明.txt。

3.1 RC70 编译与验证
从解压后的源码目录依次执行
  Build.cmd
  Build.cmd test
  qa\CheckCpu.cmd
  qa\CheckFirstLoad.cmd
  qa\CheckGpu.cmd

Build.cmd 先编译 tools\ShaderBuild.cs，再由系统 d3dcompiler_47.dll 生成一个顶点和十个像素着色器。运行时直接加载字节码。普通模式最多同时解码三张 PNG，分块模式最多四张，上传由渲染器的拥有线程完成。
CheckCpu 覆盖 144000 步列车时序、偏好迁移、刷新率分频、间歇调度、动物与室内动作、快捷键和隔离目录内的登录快捷方式。GitHub Windows 构建从源码包解压后执行同样的命令。
CheckGpu 需要支持 D3D11 和 BC7 的硬件，包含隐藏窗口、离屏时间戳、软件渲染回退和恢复测试。会在内存里同时持有多个渲染器，建议预留至少 3 GiB 可用显存。
Power31 用真实通知窗口接收模拟会话和电源消息，模拟 Present 返回值。Recovery31 在测试窗口中重建桌面结构，测试设备保留、失效撤销、WARP 恢复和模式切换。
Graphics31 检查 15 Hz 缓存、可见范围、同帧切换全景、跳转和 1800 秒循环，并比较多种分辨率下的原画和高效模式。Atlas31 检查格子对齐与非透明像素。Bc7Test 比较压缩前后的 RGB 差异并报告含 mip 的理论字节数。
Continuous29 跳过 Runner.Start，统计隐藏窗口提交间隔。Pacing30 通过 D3D 时间戳记录离屏耗时，可在秒数后追加 --efficient 或 --bc7。不能从这些数据推断实际耗电、面板显示帧数或所有显卡的性能。
实际锁屏、熄屏、笔记本供电、异刷新率多屏和驱动重启仍需在对应设备上验收。

RC18 减少纯色纹理占用
  Build.cmd 在生成着色器后编译 tools\TileIndex.cs，按 Build.rsp 的清单检查 PNG，生成 obj\UniformTiles.cs。该文件只在编译时使用。替换图片后请重新运行 Build.cmd。
  仅在原生分块桌面且显卡报告标准布局时启用。相同纹理内完全透明、纯黑或纯红的第 0 层分块可共用一个物理页。共用区不会重复上传。每次读取都会检查实际像素，颜色不符时停用分块路径。普通模式保留 512 KiB 段与 2 MiB 提交阈值，原生分块改为 64 KiB 段与 256 KiB 提交阈值。
  恢复上传期间普通窗口再次出现时，暂停画面，取消在途解码并重新排队，已完成的上传可在短暂切回时保留。宽限为 1 秒，到期后在下次检查时释放。手动暂停、锁屏、切换画质、屏保接管不沿用这个宽限。完整重载仍可能累积系统句柄，保留原有保护。
  TileTest.exe --required --require-trim 另检查逐段映射、宽限到期与复用、图像颜色不符时的回退。原生池实测 11,557 页，RC17 为 12,946 页。切换分辨率后的 15,025 页包含完整缩小层级，不能用来计算同分辨率节省量。

RC17 分块显存与中断恢复
  只在原生 7680 × 2160 的硬件分块桌面上检查 matte 和 plate。确认第 0 级从第 0 页开始，页尺寸为 128 × 128，网格为 60 × 17 后，每张图前 512 行的 240 页指向独立的一页。每张只从一个位置写入该填充页，后续上传从第 512 行开始。更换尺寸前恢复全图。修改列车、岸边、天空或水面采样范围时，请重新验证边界。
  恢复时先解码，在显存池分配前复查窗口可见性。提前取消时清理队列。已经分配显存池的恢复仍可能增加句柄，原有保护条件继续生效。
  TileTest.exe --required --require-trim 要求支持上述布局，检查页数、16 次提前取消、中途取消、失败回退、缩放和恢复画面。通用设备可直接运行 TileTest.exe。

RC16 分批上传与解码回退
  NativePng.cs 只处理嵌入程序集的 8 位非交错 RGB 和 RGBA 图像。工作线程通过 Windows Imaging Component 读取 PNG，将预乘 BGRA 数据直接解码到一个独立缓冲区。源数据和 COM 对象在解码线程释放。拥有线程上传完成后释放独立缓冲区，取消时由队列清理。组件不可用或解码返回错误时，用 GDI+ 重新打开同一张图。普通模式也使用这条解码路径。高效模式下需要检查透明边缘的 6 张图集继续由 GDI+ 处理。
  大图按整行分段，每段最多 512 KiB 像素。累计上传至少 2 MiB 后调用 Flush，驱动可以异步处理已提交的工作。该阈值不限制驱动的总内存。所有行写入后才生成 mip。
  运行 qa\CheckFirstLoad.cmd 后，可执行 FirstLoad11.exe --require-wic 强制检查全部 60 张图都走新解码路径。检查包含 12 组分段复制测试、逐行像素哈希、偏移流拒绝、普通流回退、取消、重试和 WARP 对照。qa\CheckGpu.cmd --inactive 在非交互桌面运行，TileTest.exe --required 明确要求硬件分块路径。测试中的强制分块 WARP 只用于诊断。
  飞燕从姿态和翅膀几何直接绘制。移除可执行程序中的 gsky.png 和对应绑定，assets 中保留原文件，不更改图层顺序或轨迹。

RC14 自动暂停和恢复
  ParkTest 在独立窗口上检查首次自动暂停的 12 秒期限、临时切换、手动暂停延长到 30 秒、恢复后的两分钟保护和时钟冻结。对照测试中，只有分块原画桌面的普通窗口自动暂停会提前释放。设备恢复完成后，即使窗口尺寸调整引发同步暂停，也保留两分钟保护。开始计时后保护期结束不会缩短已经安排的等待时间。
  TileTest 验证原生输出的 32 张图像。列车和倒影只读取原图，树叶与田间动作保留两级，天空和山峰保留三级，水面反光使用的底图保留五级，其余范围沿用先前策略。首次上传与恢复均使用同一套采样规则，原始分辨率和美术文件不变。

RC13 暂停与登录快捷方式
  CheckCpu 中的 CoverageTest 对 4096 组模拟窗口序列分别计算完整遍历与提前退出时的暂停判定，检查首次静帧、遮挡与非应用窗口等边界。访问数量指模拟窗口数，不能换算成实际 CPU 或功耗降幅。
  StartupCheck 在隔离目录创建 Windows 快捷方式，核对只读检查不写文件、显示跨目录目标和后续版本。CheckStartup.cmd 调用 --check-startup，不启动渲染。
  实机复核时，在暂停期间切换列车及显示器，检查完整桌面恢复、屏保接管与刷新率更新。

RC14 原画桌面显存检查
  7680 × 2160 原画桌面在支持分块纹理的显卡上会为 32 张图像减少用不到的缩小层级。切到其他分辨率后恢复完整层级，本次运行中切回原尺寸也会保留完整层级，避免反复加载。预览与屏保沿用原来的画质和显存策略。
  在兼容分块纹理的硬件上，编译后运行 TileTest.exe --required。测试核对 60 张图像中的 32 张分层策略，比较普通原画路径与分块路径的首次加载、暂停恢复、打断后恢复、后台准备、切到 1920 × 540、低分辨率暂停恢复、回到 7680 × 2160 的完整帧哈希。每组取 9 个时刻。还会打印切换前后的 64 KiB 分块数。该数仅反映场景池的容量。
  预览和屏保不参与此优化。没有兼容显卡时，不带 --required 可检查普通回退路径。

RC11 首次加载与长暂停检查
  CheckFirstLoad 验证 60 张图片的尺寸及逐行像素哈希、初次加载取消、上传异常、缺失资源和失败后重试。WARP 正式路径必须使用普通纹理。另有一组强制开启分块的对照实验，只检查同一纹理路径下的新旧调度结果。软件模拟结果不能替代显卡上的 TileTest。
  分块模式下首次加载的原始像素队列不超过 96 MiB，累计约 160 MiB 的首级纹理上传后提交一次指令。指令提交量与内存队列上限独立。
  qa\CheckGpu.cmd 包含 ParkTest.exe。测试使用独立窗口、真实 Direct3D 设备和缩短的等待时间，不修改启动项。覆盖保留末帧的交换链、手动暂停、唤醒取消、切换画质、屏保交接、资源管理器重建、句柄保护及双时钟冻结。
  TileTest.exe 对照九帧完整像素、三次中断后恢复、队列像素预算、解码失败、映射失败及后续回退。支持分块的设备可加 --required 将跳过视为失败。
  原画桌面在兼容硬件上从首次加载时就尝试 D3D11 分块资源，预览和屏保沿用原路径。长暂停时，60 张纹理共用一个 64 KiB 占位池，原池释放。恢复队列最多同时处理 4 张图，原始 BGRA 像素合计上限 96 MiB，不含解码器开销和驱动缓冲。已完成的图像由渲染线程上传，全部就绪后才恢复绘制。达到保护阈值后，若待恢复画面已在队列，保留一份供下次唤醒，记录为 retained。
  实机可在托盘启用性能记录，观察连续暂停后的 parked 和恢复时的 loading。工作集和专用显存分开统计。隐藏窗口的 Present 返回值不能证明物理屏幕已显示。部分驱动反复创建资源后仍会增加进程句柄数。准备卸载时若较首次增加至少 720，停止本进程可选的卸载，保留窗口暂停。

RC7 原生屏保
  Build.cmd 同步产生 Mizube.exe 和 Mizube.scr。两者哈希相同，由入口按扩展名区分。屏保不修改桌面设置或登录项。SaverPreview.png 为本项目原画在第 7 秒的 512 × 144 渲染结果。
  /s 为全屏，/p HWND 创建随父窗口销毁的静态子窗口，/c 显示设置说明。全屏只在偏好屏渲染，其余屏幕变黑。硬件设备不可用时使用静态图。不同进程通过同一会话的命名事件交接，退出时由系统释放进程持有的句柄。
  qa\CheckCpu.cmd 检查命令行、输入、30 轮交接及异常间隔。SaverTest.exe --surface 测试真实 .scr 预览的尺寸变化与父窗销毁。全屏自动化测试只在隔离测试桌面运行，普通桌面应使用 Windows 的预览功能验收。

RC6 长时检查
  qa\CheckCpu.cmd 检查 95% 遮挡边界、WARP 限速、持续掉帧保护、休眠间隔、缺失计数器、日志轮换。
  qa\CheckGpu.cmd 会编译 Soak.exe，可另外运行以下真实时间的隐藏窗口测试。
  Soak.exe 180 120
  Soak.exe 40 120 --gap
  Soak.exe 7200 120
  固定 7680 × 2160。第二个参数是帧率上限（30、60、120）。--gap 模拟 120 Hz 上遮挡至少 95% 且留缝，隔离测试帧率调度。
  每 10 秒输出一次，P95 采用最近秩，采样数组不随总时长增加。若报告 OCCLUDED，帧数仅为尝试绘制次数。窗口测试不能证明面板实际帧率或交互延迟。
  若隔离桌面始终返回 DXGI_STATUS_OCCLUDED，可执行 qa\CheckGpu.cmd --inactive。此时由 Check.exe 测试真实遮挡拒绝接管，再模拟可见返回值，验证接管状态机。正式程序不包含此模拟接口。交互桌面仍应使用不带参数的检查。
  真实桌面通过托盘开启本次性能记录。以 UTC、PID、播放状态与画质分段，按相同状态观察私有内存、工作集、专用与共享显存、系统提交余量和句柄趋势。
  记录每 30 秒由后台线程写入，最多一个待处理任务。提交间隔 P95 以 0.25 ms 分桶，超过 249.75 ms 另标，最大间隔单独保留。休眠长间隔不参与 FPS 或 CPU 判断。

RC5 回归检查
CoverageTest 检查普通窗口与目标屏的相交、系统窗口过滤、分屏、缝隙和 4000 组随机矩形。Power31 在隔离窗口注入窗口存在状态并计数提交，覆盖暂停、首次静帧、时钟冻结和手动暂停。交互桌面应另测保留小窗口并切换焦点、跨屏拖动和 Win+D。PhaseTest 模拟 96 组半小时时钟轨迹，用于检查正负 50 ppm 漂移。它不模拟真实桌面队列和物理扫描。
ResumeTest 通过隐藏窗口和模拟消息检查睡眠、锁屏、重连、软件设备重试与暂停期间设备失效。
Transitions 检查树叶、窗帘、云层和收爪处的相邻像素变化，并检查这些区域还有运动。两种画质都要通过。
在通过 CheckGpu 后执行 Continuous29.exe --trains，可分别记录四列车经过前后的 2400 帧提交间隔。Continuous29.exe --half 可在 120 Hz 屏幕上检查 60 帧上限。completed DwmFlush 只统计调用成功，adjusted 是从相邻截止时间估算的微调次数。
LateWait 在 49–241 Hz 主屏上模拟提交前耗时超过一次刷新，分别测试主屏合成等待和指定 DXGI 输出的分频等待。在 desktop 目录执行以下命令，退出码 2 表示屏幕刷新率不适用。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Mizube.exe /platform:x64 /optimize+ qa\LateWait.cs
  LateWait.exe --native
执行 CheckGpu 后，用下列命令在同一显卡对比原画与高效模式。测试需要两个不同路径的应用，每种画质预热后交替测试四段场景。数值仅反映离屏 GPU 绘制成本。
  CompareGpu.exe "C:\Mizube-RC4\Mizube.exe" ".\Mizube.exe" 7
CheckCpu 还会执行 Bc7Alpha.exe，用独立解码器检查 BC7 模式 4 和 6。遍历六套角色图集、原版及裁剪版的完整 mip 链，若任一 RGB 分量超过透明度，或全透明像素变为非零，则失败。
RC5 为 7680 × 2160 使用一对一底图采样。高效模式保留当前及下一张天空关键帧，各有三级 mip，横向预留倒影采样余量。跳转时重算两个端点。Graphics31 固定舞台时间，检查插值、跨周回绕、跳转复现与天空误差。
预览只读取上限与均匀帧间隔，不按空闲时段降帧。cadence24assert 还会逐帧扫描 900 秒动作周期，确认甩头与起卧抖毛不被降帧。
执行 CheckGpu 后可单独指定显示器做 31 分钟时钟验证。先用不带参数的 OutputTimingTest.exe 查看当前设备名，再将下一行换成实际副屏名称。
  OutputTimingTest.exe 3 --draw --present
  OutputTimingTest.exe 1860 \\.\DISPLAY2 --draw
--draw 组合离屏绘制和真实输出垂直消隐等待。--present 追加隐藏窗口的一分频与二分频提交测试。如果驱动对隐藏窗口报告遮挡，该部分显示为跳过。它不采集物理面板，不改变桌面。普通 Pacing30 只有 GPU 时间戳，不等待指定屏幕。
下列命令可以比较分辨率和频率。第二行使用两版 EXE，各档跑 6 秒，按顺序比较 上版高效、本版原画和本版高效。
  Pacing30.exe Mizube.exe 380 6 --efficient --screen 1920 1080 60
  qa\DeltaGpu.cmd "C:\Mizube-RC3\Mizube.exe" 6
  Pacing30.exe Mizube.exe 380 24 --efficient --screen 7680 2160 120
  python qa\CompareFrames.py "C:\Mizube-RC5-rebuild\Check.exe"
最后一行用 Python 3 比较两次 Build.cmd test 产生的程序，对三种分辨率各抽取 20 个时间点。此项要求画面完全相同，适合比较同一版本的两次构建。跨版本时，改用 Transitions 检查运动边界、Graphics31 检查天空采样。OutputTimingTest 在读屏幕尺寸前启用与主程序相同的逐显示器 DPI 感知。

可选渲染模式
  Mizube.exe --preview
  Mizube.exe --preview --efficient
  Mizube.exe --preview --efficient --bc7
也可以把 --preview 改为 --desktop 应用桌面。托盘的「高效模式」使用裁剪后的六套图集和 按可见范围生成的天空缓存。缓存由天空、倒影和树叶间隙复用，软件模式或分配失败时直接计算天空。
「低显存模式」仅在支持的硬件上对 branch250、branch251、perch25、desk27type、house25down、house25east 做 BC7 mode 6 / 4 编码。压缩有损，不改磁盘原图。两种模式独立，默认均关闭。
电池限帧、省电限帧和显示器暂时缺失不覆盖偏好。使用原生 WTS 会话和显示电源通知。DXGI 报告遮挡后，暂停绘制并隔约 250 ms 用 PRESENT_TEST 查看是否恢复。
保留所有原素材。若要恢复历史贴图的嵌入，请在 Build.rsp 中显式添加。arings 为在用的水面涟漪。

当前用户登录
AutoLaunch.cs 使用 Windows Shell 的快捷方式接口。首次成功挂载后为当前用户创建 Mizube Desktop.lnk，参数 --login。
在本地应用数据目录的 Mizube Desktop 文件夹中保留 login-configured.v1，用来记住已做过选择。
RC5 对自启快捷方式的描述加入版本，新版可识别旧版。自动迁移跳过更新的版本。RC4 及以前会保留带版本的链接，回退时请先在 RC5 禁用再在目标版本启用。
用户删除快捷方式后，手动运行也不会重新启用。托盘选项或 --enable-startup 可显式重新打开。
可用以下命令在 qa 测试目录检查快捷方式的创建、移动、冲突、禁用、重复登录等行为。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /codepage:65001 /r:Mizube.exe /r:System.Windows.Forms.dll /out:StartupCheck.exe qa\StartupCheck.cs
  StartupCheck.exe

导出兔兔抬头看向镜头的同一帧
  Check.exe test-native 7680 2160 384.625
  Check.exe test-wide 15360 4320 384.625
两张 PNG 默认输出到 qa 目录。第二张直接由同一场景渲染，底图纹理仍为 7680 × 2160，眼睛和毛发在大尺寸下使用更高精度的纹理采样。

场景坐标
舞台逻辑尺寸为 15360 × 4320，主画面纹理为 7680 × 2160。
富士山顶在主画面约 (4280, 137)，朝左的山坡受光。山体纹理见 assets/fuji.png，轮廓及远景着色见 Scene.hlsl。
天空的三条循环纹理分别在 1800 秒中向右走 2870、5060、3750 个主画面像素。
水面反射由同一着色器同步采样。三位农人每人 256 个姿态，四种蝶翼各 13 个朝向、17 个翅态。
兔兔的身体和表情原画在 assets/dog.png 中。Schnauzer.cs 和 Butterflies.cs 共享蝴蝶着陆时刻及耳缘位置。
访客时钟以 900 秒为一轮，第 65、209、382、515、677、818 秒各有一次落耳。预览的列车时间条仍为五分钟。
三次依序为打哈欠、摇头、起身抖毛，Stand.cs 计算四腿关节与支撑点，尾巴和耳朵分开计算。
3.0 对第三次苏醒的肩胛、髋关节、脚掌和尾巴分开计时。胸腹沿脊柱使用不同的椭圆截面。
前后肢用连续变化的关节和体积轮廓收拢。躯干和四肢各自保持遮挡，胸毛和原画交接只调整着色。耳根和眼睑共用局部坐标。
按绝对时间采样，肩胛与后胯错时伸展、收起。抖毛时四爪的支撑点在地面上固定。
体型参考 AKC Miniature Schnauzer 品种标准，采用斜侧视角的美术表现。
https://images.akc.org/pdf/breeds/standards/MiniatureSchnauzer.pdf
小龟在 Aquatic.cs 中沿 150 秒闭合路径运动，Scene.hlsl 实时投影四肢和甲壳，区分岸上、浅水和潜泳。
二楼打字用 1295 个姿态和一帧重复端点插值。Desk27.cs 可重建这套角色纹理。
眼睑在原画虹膜上连续移动。松鼠和栖鸟分别按三维姿态烘焙，飞燕实时计算机身、翼关节和尾羽的投影。
室内人物采用骨骼动画，窗框遮挡随纹理保存。渲染时再叠加窗帘和列车。
一名常驻书桌的打字者，两条独立走动轨道分别对应二楼右窗的太太和一楼看书的儿子。
以下命令检查五分钟室内出场记录，以及十五分钟内蝴蝶和兔兔的重叠情况。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /out:HouseCheck.exe qa\HouseCheck.cs src\House.cs
  HouseCheck.exe
  python qa\bfx28\check.py live 120
像素测试对 7680 × 2160 画面中的狗和蝴蝶分别绘制透明度。忽略投影，透明度均达到 12/255 计作重叠。
指定蝴蝶进入收翅着陆、停稳、起飞这三段时才允许触及耳缘半径 32 像素内。以停稳为零点，区间为 −0.32 至 1.11 秒。
Scene.hlsl 按抬头角度、下颌开度和舌头伸出量逐帧计算哈欠。Aquatic.cs 让四肢分段划水，龟壳尺寸固定。
编译正式版本后，在命令提示符中运行以下两行可以测试六次苏醒、三种蝴蝶、间隔与首尾姿态。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /r:Mizube.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:DogCheck.exe qa\DogCheck.cs
  DogCheck.exe
大龟运动检查可独立编译。在同一命令提示符中执行
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /out:SwimCheck.exe qa\t24verify.cs src\Aquatic.cs
  SwimCheck.exe
附带的 qa\cadence24assert.cs 检查帧率上限与垂直同步，qa\cadence24step.cs 测离屏调度。
二者均使用编译 DogCheck 的方法，改成对应的文件名，加上 /r:System.Windows.Forms.dll /r:System.Drawing.dll。
运行 cadence24step.exe 720 可采集 720 帧，结果不包含桌面合成。
同样编译 qa\Quick27.cs、qa\Panel27.cs、qa\Render27.cs。Quick27.exe 验证快捷键，Panel27.exe 360 对六个场景使用隐藏的交换链测试，Render27.exe bench 240 测离屏渲染吞吐。

3.0 复测（仅开发时使用） 
在源码根目录运行 Build.cmd。以下动作取样和 GPU 时间戳检测只在内存中绘制，不接管桌面。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /unsafe+ /optimize+ /r:System.Drawing.dll /out:qa\Opacity30.exe qa\Opacity30.cs
  qa\Opacity30.exe Mizube.exe 384 405 120 qa\first
  qa\Opacity30.exe Mizube.exe 820 841 120 qa\second
  qa\Opacity30.exe Mizube.exe 384 405 120 qa\paws mix
排除地面投影，每帧将透明度不低于 12 的狗轮廓向内缩 5 像素，标记内部透明度不足 229 的位置。
四邻接连通面积和标记图可用于定位大块透底。细毛和肢体交界处可能保留零星半透明像素。
mix 模式单独检查靠近地面的前景腿与下层各贡献至少四分之一的像素。此项提示交叠风险。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /unsafe+ /optimize+ /r:System.Drawing.dll /out:qa\Pacing30.exe qa\Pacing30.cs
  qa\Pacing30.exe Mizube.exe 380 24
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /unsafe+ /optimize+ /r:System.Drawing.dll /out:qa\Foot30.exe qa\Foot30.cs
  qa\Foot30.exe Mizube.exe 384 405 120 qa\Foot
Foot30 固定检查两次全身抖毛时四个脚掌中心与趾端轮廓。Pacing30 检测 7680 × 2160 的整场离屏绘制，实际桌面帧率仍受合成器影响。

可选开发工具
  用编译 Panel27 的相同参数编译 qa\Continuous29.cs，运行 Continuous29.exe 可连续测 2400 帧。
  执行以下命令可以检查两个起卧片段中相邻帧的变化。数字为兔兔图层的像素统计，不能代表实际显示帧率。
  python qa\pose29\check.py --tag current
  python qa\pose29\check.py --tag later --start 821 --end 839
  python qa\pose29\compare.py current later
  python film30.py "C:\path\to\ffmpeg.exe" 可导出 24 秒的兔兔起卧特写。
  qa\paired30.py 是可选的双版本对照工具，需同时准备好两版从相同时刻导出的 24 秒视频。
  build.py 与 Build.cmd 等价。编译测试程序后，可用以下命令校验云速或导出预览。
  python motion22.py
  python film28.py "C:\path\to\ffmpeg.exe"
  预览调用正式版 Mizube.exe，按原速 120 帧/秒渲染六个镜头，省略中间等待。导出预览才需要 FFmpeg。
  所有素材已内置。若需重新烘焙本版新增的角色纹理，可在源码根目录运行以下命令。
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /platform:x64 /r:System.Drawing.dll RedSquirrel.cs
  RedSquirrel.exe
  python sparrow25.py
  python house25.py
  "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /platform:x64 /r:System.Drawing.dll Desk27.cs
  Desk27.exe
  若需重新生成植被、池塘、天空及列车，早期素材见 https://github.com/nisen0808-web/mizube-pond-desktop/tree/archive-legacy-v3
  使用 Python 3.12、Pillow、NumPy，先还原原始项目的 work/living_master 目录。
  python prepare.py <living_master>
  python grove.py <living_master/living2/stage> assets
  python aquatic.py <living_master>
  python skydeck.py
  python field.py
  python butterflies.py
  这些工具只在制作阶段使用。
