# Mistline · 雾岭峠

**v1.5.0　[下载 Windows x64 版](https://github.com/dushiye/Mistline/releases/download/v1.5.0/Mistline-1.5.0-Windows-x64.zip)　·　[下载 macOS 通用版](https://github.com/dushiye/Mistline/releases/download/v1.5.0/Mistline-1.5.0-macOS-Universal.zip)　·　[发布说明](https://github.com/dushiye/Mistline/releases/tag/v1.5.0)**

**按 Z 开车库，左右选车，Enter 确认。** 选好车后，按 **Enter** 挑战个人最佳影车，按 **X** 双车对决，或按 **8** 参加八车竞速。两条原创山路均可离线游玩。

![巴音布鲁克，四车车库正在展示 Ridge R4 与各项性能读数](Guide/garage-ridge.png)

### 下载与启动

| 平台 | 游戏包 | 解压后打开 |
| --- | --- | --- |
| Windows 10 或 11，64 位，Direct3D 11 | [Windows x64 · 296.9 MiB](https://github.com/dushiye/Mistline/releases/download/v1.5.0/Mistline-1.5.0-Windows-x64.zip) | `Mistline.exe` |
| macOS 12 及以上，Metal，支持 Apple 芯片和 Intel | [macOS Universal · 305.6 MiB](https://github.com/dushiye/Mistline/releases/download/v1.5.0/Mistline-1.5.0-macOS-Universal.zip) | `Mistline.app` |

完整解压下载包，保留同一目录下的所有文件。游戏可以离线运行，无需安装 Unity 或 Blender。GitHub 的 **Code → Download ZIP** 提供的是开发工程，玩家请用上表的下载链接。

macOS 版使用本地签名，未经 Apple 公证。Windows 版没有发行者签名。首次打开时系统可能提示验证开发者。请确认来源并核对 [SHA-256 校验值](https://github.com/dushiye/Mistline/releases/download/v1.5.0/SHA256SUMS.txt)。Mac 用户可参考 [Apple 的打开 App 指南](https://support.apple.com/zh-cn/102445)。

旧版下载　[v1.4.0 · 八车双难度与个人最佳影车](https://github.com/dushiye/Mistline/releases/tag/v1.4.0)　·　[v1.2.0 · 八车竞速](https://github.com/dushiye/Mistline/releases/tag/v1.2.0)　·　[v1.1.0 · 巴音布鲁克](https://github.com/dushiye/Mistline/releases/tag/v1.1.0)　·　[v1.0.0 · 雾岭峠](https://github.com/dushiye/Mistline/releases/tag/v1.0.0)

### 四款车，怎么选？

主菜单按 **Z** 或点右下角「车库」。用 **← →** 或 **A / D** 预览，**C** 切换三种角度，**J** 试色。按 **Enter** 选用并返回主菜单，**Esc** 取消。每辆车分别记住车漆。下表为游戏内实测，加速在干燥柏油路上进行，刹停从 100 km/h 开始。

| 车型 | 动力与驱动 | 0–100 km/h | 100–160 km/h | 湿砂石刹停 | 适合怎样开 |
| --- | --- | ---: | ---: | ---: | --- |
| Aster GT-07 | 264 kW · 四驱 | 3.91 s | 4.22 s | 56.8 m | 原版手感，继续追自己的旧纪录 |
| Finch S | 166 kW · 前驱 | 5.65 s | 5.63 s | 61.2 m | 短轴距，适合雾岭峠的发夹弯 |
| Ridge R4 | 246 kW · 四驱 | 3.66 s | 4.60 s | 46.6 m | 短齿比，擅长巴音布鲁克的湿砂石 |
| Velox V8 | 396 kW · 后驱 | 4.22 s | 2.93 s | 66.9 m | 七速、低风阻。雨天出弯先回正再给大油 |

四款车共用基础模型和座舱，各有车身轮廓、灯组与外观配件。车辆的质量、轴距、动力输出、前后轴扭矩分配、转向响应、轮胎抓地力和空气阻力都会影响驾驶。车库还会显示入弯响应和风阻面积，方便选车。

| Finch S · 雾岭峠山雨 | Velox V8 · 巴音布鲁克干地 |
| --- | --- |
| ![黄色 Finch S 的竖式尾灯和短车尾](Guide/garage-finch.png) | ![绿色 Velox V8 的尾翼、圆形尾灯与双排气](Guide/garage-velox.png) |

### 八车竞速

![巴音布鲁克山雨发车，07 号车从第八位追赶七名对手，右侧展开即时排名](Guide/field-start.png)

1. **选难度与阵容**　主菜单按数字 **8**。发车页按 **Tab** 或点选普通或困难，游戏会记住上次的选择。普通沿用 v1.2.0 配速。困难组七名对手全部提速，发车更紧凑。你驾驶 07 号车，从第 8 位出发。七位电脑车手有不同的车号、涂装、刹车习惯和过弯速度。按 **← →** 轮换七组发车顺序，**N** 选山雨、薄雾或干地。
2. **起跑**　按 **Enter** 驾驶，或按 **T** 看自动试跑。按 **Tab** 展开实时排名。侧面箭头提示盲区里的车辆，按 **I** 进入带后视镜的座舱。
3. **留在赛道上**　八车赛全程禁用手动和自动救援。**任何一辆车坠崖都会立即退赛**。在巴音布鲁克，右侧红旗标出临崖路缘。
4. **查看结果**　你冲线或退赛后，游戏会加速模拟剩余赛程。完赛车手按过线时间排序，退赛车手按已行驶的里程排在其后。按 **Enter** 换一组阵容再赛，**8** 回阵容页，**B** 回主菜单。

| 雾岭峠 · 七名对手与发车顺序 | 巴音布鲁克 · 完赛时间与差距 |
| --- | --- |
| ![在雾岭峠起点切换普通和困难](Guide/field-hard-grid.png) | ![八辆车冲线后的名次，07 号车从第八位追至第三](Guide/field-results.png) |

### 实时最佳影车

![同一计时时刻，青蓝色 PB 在前方 14.3 米，经过这里时快 1.40 秒](Guide/pace-bayan.png)

主菜单按 **Enter**，从起点手动完赛。再次选择同一车型、赛道和天气时，青蓝色 PB 影车会重现最快那趟的走线和刹车。选回 **Aster GT-07** 即可沿用旧版回放。车库右上角显示所选车辆在当前赛道和天气下的个人最佳。影车不参与碰撞，接近重叠时会淡出。刷新纪录后再出发，影车会换成新成绩。

- **看位置**　小地图用青色菱形标出附近的影车。按住 **V** 可向后看，按 **G** 开关影车与实时差距。
- **读差距**　米数是同一时刻相隔的赛道里程。秒数是你到达当前位置时比个人最佳多花的时间，负数更快，正数更慢。距离很远或影车已冲线时仍会显示差距。单人救援的 3 秒罚时计入比较。

### 两条赛道

![巴音布鲁克，右侧临崖砂石路与河谷，Unity 游戏实机画面](Guide/bayanbulak.jpg)

| 赛道 | 长度 | 净爬升 | 弯道 | 特点 |
| --- | --- | --- | --- | --- |
| 巴音布鲁克 · Bayanbulak | 10.031 km | 243 m | 51 处，含 9 个发夹弯 | 高山草场、砂石路、连续 4.6 km 右侧无护栏 |
| 雾岭峠 · Wuling Pass | 5.903 km | 264 m | 45 处，含 9 个发夹弯 | 杉林、水库、瀑布和风雨廊 · [路书](Guide/roadbook.png) |

两条原创路线共用一套驾驶和天气系统。主菜单按 **← →** 或 **A / D** 换图。想保留旧版，可以把各版本解压到不同的文件夹。

[巴音布鲁克断崖实录 · 25.5 秒](https://github.com/dushiye/Mistline/releases/download/v1.1.0/Mistline-1.1.0-Bayanbulak.mp4)　·　[雾岭峠雨景短片](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-Trailer.mp4)

### 单人练习和双车对决

- **直接练悬崖**　主菜单选巴音布鲁克，按 **Tab** 打开「天山断崖」，再按 **Enter** 从 3.230 km 开始练习。新图默认为干地，按一次 **N** 切到山雨。
- **练习和双车救援**　2.750 至 7.350 km 的右侧没有护栏。在单人和双车模式中按 **R** 可立即救援，或等车自动回到出事点后方。单人计时额外加罚 3 秒，双车赛中对手会继续跑。
- **想试手感**　按 **Enter** 单人计时。两张图的首个发夹弯都在 0.8 km 左右，先在直线上刹到约 35 km/h，车头对准出口后再给油。
- **想和对手争线**　按 **X** 进入双车赛，左右键选择三档 AI 难度，按 **Enter** 起跑。先过终点者胜。
- **想看风景**　按 **F** 自动跟拍。按 **T** 接管方向盘，或按 **Tab** 从主菜单进入观景模式。选好位置再按 **Enter** 就能单独练习那段路。

![从雾岭峠山雨中的镜湖公路远眺吊桥](Guide/scenery-633-vista.jpg)

| 落水岩 · 2.09 km | 松林中的双车对决 |
| --- | --- |
| ![驾驶舱前的雨刷、路牌和瀑布](Guide/cabin-falls.jpg) | ![橙色与蓝银赛车并排驶向山路](Guide/duel-03-road.jpg) |
| **风雨廊 · 3.76 km** | **空中俯瞰连续折返** |
| ![廊灯在湿路上的倒影](Guide/scenery-3757-chase.jpg) | ![林间的发夹弯](Guide/scenery-1500-aerial.jpg) |

以上图片均来自游戏内摄影。短片采用游戏画面，声音由游戏音库和车辆行驶数据混合。

### 键盘操作 · Keyboard

| 按键 | 功能 | Action |
| --- | --- | --- |
| Z | 车库选车，C 换角度，J 试色，Esc 取消 | Garage, Left / Right to select, C for view, J for paint, Enter to confirm |
| ← → 或 A / D | 主菜单切换赛道 | Select course from the main menu |
| 8 → Tab → Enter | 八车赛，发车前 Tab 换难度，左右换阵容 | Eight-car grid, Tab selects Normal or Hard, Left / Right shuffles the grid |
| Tab | 八车比赛中展开或收起排名，主菜单进入观景 | Live standings in a race, scenic practice from the menu |
| Enter / X | 单人计时 / AI 对决 | Time trial / AI duel |
| W A S D 或方向键 | 加速、转向、刹车，停稳后按住 S 倒车 | Drive, steer, brake, hold S to reverse |
| Space / R | 手刹 / 复位，单人计时加罚 3 秒，八车赛无救援 | Handbrake / recover except in eight-car races |
| C / I / 按住 V | 切换机位 / 座舱 / 后视 | Cycle camera / cockpit / look back |
| Q / N | 画质 / 山雨、薄雾、干地 | Quality / weather |
| F / T | 电影跟拍 / 自动驾驶与接管 | Cinema / autopilot or take control |
| P / K / H | 自由摄影 / 无界面截图 / 隐藏仪表 | Photo mode / capture / toggle HUD |
| G | 开关个人最佳影车和实时差距 | Toggle the personal best ghost and live gaps |
| B / Y | 在主菜单回放上次驾驶 / 个人最佳 | Last run / best run from the menu |
| Esc / Backspace / F1 | 暂停 / 重来 / 帮助 | Pause / restart / help |

键盘保留了 v1.1.0 的转向调校，松开再按和反向修正时响应更快，湿地仍会侧滑。每个车型、赛道和天气组合单独保存最佳成绩及上次回放。车漆不影响纪录。单人手动从起点完赛才会刷新纪录。八车赛、双车赛、分段练习、自动驾驶、接管和中途更改天气都不计入个人最佳。

### English quick start

[Download for Windows x64](https://github.com/dushiye/Mistline/releases/download/v1.5.0/Mistline-1.5.0-Windows-x64.zip) · [Download for Mac, Apple silicon and Intel](https://github.com/dushiye/Mistline/releases/download/v1.5.0/Mistline-1.5.0-macOS-Universal.zip) · [Release notes and checksums](https://github.com/dushiye/Mistline/releases/tag/v1.5.0)

Extract the entire ZIP to a new folder, keep all files together and launch **Mistline.exe** or **Mistline.app**. Play offline on Windows 10/11 x64 with Direct3D 11 or macOS 12+ with Metal. The interface is in Chinese. Both downloads include a bilingual guide. The Mac app is locally signed but has no Apple notarization. The Windows build is unsigned.

Press **Z** to open the garage. Use **Left / Right** to preview the cars, **C** for another angle and **J** for paint. **Enter** confirms your choice and **Esc** cancels. Pick the original **Aster GT-07** for your previous records, the nimble front-wheel-drive **Finch S** for hairpins, the all-wheel-drive **Ridge R4** for wet gravel or the seven-speed rear-wheel-drive **Velox V8** for fast straights.

Choose the 10.031 km Bayanbulak gravel stage or the 5.903 km Wuling forest road with **Left / Right**. Press **8** to race seven AI drivers. Press **Tab** before the start to select Normal or Hard. Hard packs all seven faster rivals closer together. Switch grids with **Left / Right**, select weather with **N**, then press **Enter** to start from eighth. **Tab** shows the standings. Going over the cliff ends that driver's race. The remaining cars finish in accelerated simulation. Results show all eight drivers, including any retirements.

From the main menu press **Enter** for a time trial, **X** for an AI duel or **F** for a cinematic drive. Select Bayanbulak and press **Tab → Enter** to practise the cliff section. **R** recovers your car in practice, time trials and duels. Eight-car races leave your solo records and replays intact.

Complete a manual time trial from the line. Your quickest run for the same car, stage and weather returns as a cyan ghost. **G** toggles the ghost and the live gaps. Metres show distance along the road at the same moment. Seconds compare arrival times at your current position. Negative means faster. The ghost cannot hit you and fades as you overlap. Hold **V** to look back.

### 开发与署名

仓库包含可构建的 Unity 工程、游戏脚本、着色器、模型数据与音频。使用 Unity **6000.3.30f1** 打开项目，在 `Mistline → Open Rain Pass` 打开场景后按 Play。赛道、地形、植被与车辆在运行时加载。按目标平台安装对应的 Mono 构建模块，再使用 `Mistline → Build Windows Game (x64)` 或 `Mistline → Build macOS Game`。输出位于 `Builds/`。

车辆改编自 Eric Chadwick 的 [Car Concept](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept)，© 2024 Darmstadt Graphics Group GmbH，采用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。环境包含 Poly Haven 的 CC0 素材，远山使用经重塑的 [Mapzen Terrain Tiles](https://registry.opendata.aws/terrain-tiles/) 高程数据。详见[完整署名与字体许可](Assets/StreamingAssets/Credits.txt)。第三方素材保留各自的授权条款。

