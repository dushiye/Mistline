# Mistline · 雾岭峠

**[下载 Windows x64 版](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-1.0.0-Windows-x64.zip)　·　[下载 macOS 通用版](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-1.0.0-macOS-Universal.zip)　·　[45 秒实机短片](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-Trailer.mp4)**

沿水库边的公路爬升 264 米。山雨里，护栏外的红色吊桥会慢慢隐入雾中。听见瀑布的声音时，准备入弯。

![从山雨中的镜湖公路远眺吊桥，Unity 游戏实机画面](Guide/scenery-633-vista.jpg)

**5.903 公里**　·　**45 处弯道**　·　**9 个发夹弯**　·　[查看赛道路书](Guide/roadbook.png)

### 下载与启动

| 平台 | 游戏包 | 解压后打开 |
| --- | --- | --- |
| Windows 10 或 11，64 位，Direct3D 11 | [Windows x64 · 263 MiB](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-1.0.0-Windows-x64.zip) | `Mistline.exe` |
| macOS 12 及以上，Metal，支持 Apple 芯片和 Intel | [macOS Universal · 272 MiB](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-1.0.0-macOS-Universal.zip) | `Mistline.app` |

完整解压下载包，保留同一目录下的所有文件。游戏可以离线运行，无需安装 Unity 或 Blender。GitHub 的 **Code → Download ZIP** 提供的是开发工程，玩家请用上表的下载链接。

macOS 版使用本地签名，未经 Apple 公证。Windows 版没有发行者签名。首次打开时系统可能提示验证开发者。请确认来源并核对 [SHA-256 校验值](https://github.com/dushiye/Mistline/releases/download/v1.0.0/SHA256SUMS.txt)。Mac 用户可参考 [Apple 的打开 App 指南](https://support.apple.com/zh-cn/102445)。

### 从第一道弯开始

- **想试手感**　按 **Enter** 单人计时。第一处发夹弯在 820 米附近，先在直线上刹到约 35 km/h，车头对准出口后再给油。
- **想和对手争线**　按 **X** 进入双车赛，左右键选择三档 AI 难度，按 **Enter** 起跑。先过终点者胜。
- **想看风景**　按 **F** 自动跟拍。按 **T** 接管方向盘，或按 **Tab** 从主菜单进入观景模式。选好位置再按 **Enter** 就能单独练习那段路。

| 落水岩 · 2.09 km | 松林中的双车对决 |
| --- | --- |
| ![驾驶舱前的雨刷、路牌和瀑布](Guide/cabin-falls.jpg) | ![橙色与蓝银赛车并排驶向山路](Guide/duel-03-road.jpg) |
| **风雨廊 · 3.76 km** | **空中俯瞰连续折返** |
| ![廊灯在湿路上的倒影](Guide/scenery-3757-chase.jpg) | ![林间的发夹弯](Guide/scenery-1500-aerial.jpg) |

以上图片均来自游戏内摄影。短片采用游戏画面，声音由游戏音库和车辆行驶数据混合。

### 键盘操作 · Keyboard

| 按键 | 功能 | Action |
| --- | --- | --- |
| Enter / X | 单人计时 / AI 对决 | Time trial / AI duel |
| W A S D 或方向键 | 加速、转向、刹车，停稳后按住 S 倒车 | Drive, steer, brake, hold S to reverse |
| Space / R | 手刹 / 复位，单人计时加罚 3 秒 | Handbrake / recover |
| C / I / 按住 V | 切换机位 / 座舱 / 后视 | Cycle camera / cockpit / look back |
| Q / N | 画质 / 山雨、薄雾、干地 | Quality / weather |
| F / T / Tab | 电影跟拍 / 自动驾驶与接管 / 观景练习 | Cinema / autopilot / practice |
| P / K / H | 自由摄影 / 无界面截图 / 隐藏仪表 | Photo mode / capture / toggle HUD |
| B / Y | 在主菜单回放上次驾驶 / 个人最佳 | Last run / best run from the menu |
| Esc / Backspace / F1 | 暂停 / 重来 / 帮助 | Pause / restart / help |

单人手动从起点完赛才会刷新纪录。双车赛、分段练习、自动驾驶、接管和中途更改天气都不计入个人最佳。

### English quick start

Mistline is an offline mountain sprint with one point-to-point course, rain, mist and dry conditions. Race a personal ghost or challenge an AI driver. The interface is in Chinese. A bilingual quick guide is included in each ZIP.

[Windows x64](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-1.0.0-Windows-x64.zip) · [macOS for Apple silicon and Intel](https://github.com/dushiye/Mistline/releases/download/v1.0.0/Mistline-1.0.0-macOS-Universal.zip) · [All release files](https://github.com/dushiye/Mistline/releases/tag/v1.0.0)

Extract the entire archive, keep the folder intact and open **Mistline.exe** or **Mistline.app**. Start with **Enter** to drive, **X** for a duel or **F** for the cinematic route. The Mac app is locally signed but not notarized. The Windows build is unsigned.

### 开发与署名

仓库包含可构建的 Unity 工程、游戏脚本、着色器、模型数据与音频。使用 Unity **6000.3.30f1** 打开项目，在 `Mistline → Open Rain Pass` 打开场景后按 Play。山路、森林与车辆在运行时加载。按目标平台安装对应的 Mono 构建模块，再使用 `Mistline → Build Windows Game (x64)` 或 `Mistline → Build macOS Game`。输出位于 `Builds/`。

车辆改编自 Eric Chadwick 的 [Car Concept](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept)，© 2024 Darmstadt Graphics Group GmbH，采用 [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)。环境包含 Poly Haven 的 CC0 素材。详见[完整署名与字体许可](Assets/StreamingAssets/Credits.txt)。第三方素材保留各自的授权条款。

