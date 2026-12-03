# 高塔堆叠者 · TowerStacker

一款在球形棋盘上放置建筑的单人回合制计分游戏。每回合在高亮面放下三栋建筑，利用同类贴边、异类斜角和规则卡牌得分。铺满星球时达到目标分即可获胜。

## 快速开始

1. 用 Unity Hub 打开项目根目录，选择 **Unity 2022.3.62f2c1**。
2. 用 Git 获取工程时，先执行 `git lfs pull` 获取建筑模块，再在 Project 窗口打开 [ArtPrototype.unity](Assets/_Project/Scenes/ArtPrototype.unity)，按 **Play**，切到 **Game** 窗口。
3. 点击星球开始界面的「开始游戏」。开局先从三张规则卡牌中选一张，再把底部正中高亮的建筑图标拖到星球高亮区域内的空格。

| 场景 | 用途 |
| --- | --- |
| [ArtPrototype](Assets/_Project/Scenes/ArtPrototype.unity) | 美术原型。使用三色建筑、海面、大气层、发光网格和放置特效。 |
| [Whitebox](Assets/_Project/Scenes/Whitebox.unity) | 规则白盒。共用回合和计分逻辑，用彩色格子与数字 1–3 表示建筑类型。 |

项目使用 **URP 14.0.12**、Shader Graph、uGUI、TextMesh Pro 和旧版 Input Manager。编辑器内可直接 Play。Build Settings 的启动场景为 `ArtPrototype`，`Whitebox` 保留供调试，默认禁用打包。

## 操作

| 操作 | 效果 |
| --- | --- |
| 拖动底部高亮的建筑图标 | 按顺序放置建筑。目标必须是当前高亮面上的空格。 |
| 悬停或拖到可放置格上 | 高亮目标格，预览本次得分和得分来源。 |
| 在星球上按住鼠标左键拖动 | 旋转星球。回合切换时，星球会自动转向下一块区域。 |
| 在 Game 画面内滚动鼠标滚轮 | 向上拉近，向下拉远。相机有缩放范围，自动转向时保留当前距离。 |
| `R` 或点击 `REROLL` | 在本回合首栋建筑落地前，整组重掷一次。 |
| 右上角「设置」 | 暂停对局。可分别调整音乐与音效音量、继续或退出游戏。 |
| `Esc` | 关闭已打开的设置，或取消当前拖拽。 |
| 按住空格，或在结算等待时连续点击 | 加快跳分和回合等待。 |
| `F1` / `N` | 开关调试面板 / 2D 十字展开图。 |

## 游戏与计分规则

- 星球有 **6 个面，每面 3×3，共 54 个可放置格**。一轮中每个面恰好轮到一次，顺序由本局种子决定。三轮共 **18 回合**。
- 每回合由骰子决定三栋建筑的类型。三栋落地后进入下一回合。星球铺满时结算，默认目标为 **170 分**。
- 每次落地即时检查新建筑周围已占用的格子，逐个邻居计分。跨面相邻也适用。同一对格子同时满足两种邻接关系时，按边相邻处理。

| 基础条件 | 每个邻居得分 |
| --- | --- |
| 同类建筑边相邻 | **+2** |
| 异类建筑角相邻 | **+1** |
| 其他组合 | 0 |

左上 HUD 显示回合、轮次、当前面、剩余格数、放置进度、重掷次数、分数和规则说明。落地后逐条弹出得分。结算显示总分、目标及得分最高的回合，可用同一种子或新种子重开。

### 规则卡牌

每 3 回合开场三选一，标准 18 回合共选 6 次。获得的卡牌持续到本局结束，持有数量和同名卡叠加次数均无上限。加分类卡按张数累加，翻倍卡每多一张再乘 2（×2、×4、×8）。已持有的牌集中摆在屏幕上方，栏内没有标题，空栏自动隐藏。扑克牌形的牌面只显示卡名，并占满栏内大部分高度。悬停可放大牌面，查看持有张数和当前效果。三选一时，悬停可预览选中后的效果。

下表为单张卡的效果。

| 卡牌 | 效果 |
| --- | --- |
| 第三颗翻倍 | 每回合第 3 栋建筑的命中分翻倍。 |
| 斜同数 | 同类建筑角相邻也给 +1。 |
| 空手补偿 | 上一回合 0 分时，本回合首次落子 +6。 |
| 边同数 | 每个同类贴边邻居额外 +1。 |
| 连击 | 连续两次落子命中同类贴边后，下次连续命中的第一条同类贴边贡献 +2。 |
| 首栋加分 | 每回合首栋建筑命中同类贴边时额外 +2。 |

## 美术原型

- **球面环境**采用从 Planet 迁移的海面、天空、灯光和后处理。水面有波纹与高光，大气球壳提供青蓝色边缘透光，后处理含 Bloom 和暗角。
- **建筑类型**使用岩灰、青玉、赤陶三套材质和对应图标。底部托盘与拖拽预览使用建筑图标，落地后用屋顶配色辨认类型。建筑模块包含屋顶、墙面和窗灯等细节。
- **建筑拼接**在内部用每面 9×9 的美术细网格。一格玩家交互格驱动其中 3×3 个子格，整球仍只有 54 格可放置和计分。系统根据邻居选取和变形模块，并处理贴合的跨面边缘和角部。
- **放置反馈**包括球面的交互网格、本回合的金色发光边框、悬停高亮和拖拽预览。建筑落地触发水面波纹与水花，每个面的首次落地会生成飞鸟。
- **放置节奏**采用约 0.42 秒的波纹，与默认得分飘字同长。水花加快播放并快速收尾。默认相机距离已拉远，滚轮可继续推拉。
- **界面适配**采用 Canvas 缩放和屏幕安全区。美术场景进入 Play 时会自动修正导致画面裁切的 Game 窗口预览比例。

## 音乐与音效

- 开始界面与对局使用两首循环音乐，海浪环境声持续播放，胜负结算使用独立乐句。
- 音乐音量控制背景音乐与结算乐句。音效音量控制海浪、游戏反馈和 UI 声音。两个音量值会保存。
- 放下建筑会立即播放软弹的「啵」声和轻水泡，即使本次得 0 分也会播放。得分音跟随飘字起音，选到新卡或强化同名卡时播放获得音。[音效清单与试听](Designer/音效需求清单.md)

## 调试与测试

- **F1 调试面板**显示种子，可以强制当前建筑类型、自动填完当前回合、自动打满全盘、调节转场和跳分速度、重开或换种子。
- **2D 展开图**用十字图查看六个面的占用和当前区域，可通过 `N` 或调试面板打开。
- **单局 CSV**通过调试面板导出到 `Application.persistentDataPath/TowerRuns/`，包含已完成回合的区域、骰子、落点、规则命中数、回合分和累计分。实际文件路径会输出到 Console。
- **批量模拟**可在 `Tower` 菜单选择 200 或 800 局。随机和贪心策略各跑对应局数，统计均值、标准差、P5、P95 和最高分，写入 `Logs/batch_sim_*.csv`。模拟使用基础计分，关闭卡牌和重掷。
- **EditMode 测试**可在 `Window > General > Test Runner` 运行。最近一次核对通过 **65/65** 项，涵盖棋盘拓扑、随机数、计分、回合流程和卡牌。

## 项目结构

| 路径 | 内容 |
| --- | --- |
| [Assets/_Project/Scenes](Assets/_Project/Scenes) | 美术原型与规则白盒。 |
| [Assets/_Project/Scripts/Core](Assets/_Project/Scripts/Core) | 纯 C# 游戏逻辑。包含棋盘、跨面拓扑、种子随机、回合、计分和卡牌。 |
| [Assets/_Project/Scripts/Unity/Board](Assets/_Project/Scripts/Unity/Board) | 一局流程与输入、球面网格、摄像机缩放和星球旋转。 |
| [Assets/_Project/Scripts/Unity/Presentation](Assets/_Project/Scripts/Unity/Presentation) | 建筑拼接、星球环境显示、高亮和放置特效。 |
| [Assets/_Project/Scripts/Unity/UI](Assets/_Project/Scripts/Unity/UI) | HUD、底部托盘、拖拽预览、卡牌、结算、调试面板和 CSV 导出。 |
| [Assets/_Project/Art/Buildings](Assets/_Project/Art/Buildings) | 模块预制体、纹理、材质和图标。类型映射集中在 [BuildingTypes.asset](Assets/_Project/Art/Buildings/Profiles/BuildingTypes.asset)。 |
| [Assets/_Project/Art/Planet](Assets/_Project/Art/Planet) | 海面、大气、灯光、URP 资产和 Shader。 |
| [Assets/_Project/Art/VFX](Assets/_Project/Art/VFX) | 波纹 Shader、水花与飞鸟预制体。 |
| [Assets/_Project/Editor](Assets/_Project/Editor) / [Tests/EditMode](Assets/_Project/Tests/EditMode) | 编辑器工具与规则测试。 |
| [Assets/_Project/Art/Audio](Assets/_Project/Art/Audio) | Unity 使用的音频。逐条试听见 [音效需求清单](Designer/音效需求清单.md)。 |
| [Designer](Designer) | [设计文档](Designer/设计文档.md)、[美术文档](Designer/美术文档.md)、[开发文档](Designer/开发文档.md)、[音效清单](Designer/音效需求清单.md)及历史白盒记录。 |
| [Packages/MCPForUnity](Packages/MCPForUnity) | 内嵌的 MCP for Unity 编辑器桥接工具，版本 10.3.1-beta.11。 |

## 第三方资源与许可

第三方美术资源位于 `Assets/BOXOPHOBIC`、`Assets/TetraArts` 和 `Assets/ThirdParty` 等目录，按原作者许可使用。MCP for Unity 采用 MIT 许可，声明见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。项目游戏代码暂未指定开源许可证。
