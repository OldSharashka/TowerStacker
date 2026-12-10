# 高塔堆叠者 · TowerStacker

一款在球形棋盘上放置建筑的单人回合制计分游戏。玩家利用同类贴边、异类斜角和规则卡牌得分，铺满星球时达到目标分即可获胜。

## 在 Unity 中运行

1. 克隆仓库后，在项目根目录执行 `git lfs install` 和 `git lfs pull`，下载建筑模型。可用 `git lfs ls-files` 确认 `Base_Module.fbx` 由 LFS 跟踪，并检查工作区中的文件已还原为实际模型。
2. 用 Unity Hub 打开项目根目录，选择 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 指定的 **Unity 2022.3.62f2c1**，等待导入和编译完成。项目使用 URP 14.0.12、uGUI、TextMesh Pro 和旧版 Input Manager。
3. 打开 [ArtPrototype.unity](Assets/_Project/Scenes/ArtPrototype.unity)，按 Play，在 Game 窗口点击「开始游戏」。[Whitebox.unity](Assets/_Project/Scenes/Whitebox.unity) 提供共用规则的白盒场景，便于单独验证回合与计分。

## 试玩

- 一局共 18 回合。星球有六个面，每面 3×3，共 **54 个放置格**。每回合把底部高亮的建筑图标依次拖到当前玻璃面的空格。首栋落地前可按 `R` 或点重掷按钮整组重掷一次。
- 按住鼠标左键拖动星球，用滚轮调整镜头距离。放完三栋后星球自动换面。设置可暂停游戏并分别调整音乐与音效音量。
- 同类边邻每栋 **+2**，异类角邻每栋 **+1**，跨面也计分。悬停可预览分数，拖拽时供分建筑出现光晕，触发的卡牌会高亮。默认目标为 **170 分**。
- 第 3、6、9、12、15 回合完成后，等下一面转稳再选牌。同名可升级牌增加等级，已获得的卡可在顶部悬停查看效果。完整卡池和等级效果见[设计文档](Designer/设计文档.md)。
- 开始页有飞鸟和间歇水纹。对局中显示网格和当前面玻璃，建筑落地触发波纹和水花，每个面的首次放置还有飞鸟。

## 开发与调试

| 位置 | 内容 |
| --- | --- |
| [Scripts/Core](Assets/_Project/Scripts/Core) | 纯 C# 棋盘、跨面拓扑、回合、计分和卡牌。 |
| [Scripts/Unity](Assets/_Project/Scripts/Unity) | 游戏流程、输入、摄像机、星球与建筑表现、UI 和音频。 |
| [Art](Assets/_Project/Art) | 星球、建筑、特效和运行时音频资源。 |
| [Tests/EditMode](Assets/_Project/Tests/EditMode) | 规则测试。通过 `Window > General > Test Runner > EditMode` 运行。 |

Play 中按 `F1` 查看种子、填盘或导出回合 CSV，按 `N` 打开 2D 棋盘展开图。Unity 的 `Tower` 菜单提供 200 局和 800 局基础规则模拟。复现对局问题时记录种子。填盘适合检查建筑拼接和结算，拾取、拖拽与转场在 Game 中实际操作验证。详细步骤见[开发文档](Designer/开发文档.md)。

## 桌面构建

在 Unity 的 Build Settings 确认启用 `ArtPrototype`。macOS 选择 Universal，Windows 选择 x86_64。应用同一提交构建双端，Windows 包需保留可执行文件及同目录播放器文件。构建模块及包体验证见[双端打包](Designer/开发文档.md#双端打包)。

## 项目文档

| 文档 | 内容 |
| --- | --- |
| [设计文档](Designer/设计文档.md) | 游戏流程、基础计分、卡池和等级效果。 |
| [开发文档](Designer/开发文档.md) | 代码入口、场景绑定、故障排查、验证和打包。 |
| [美术文档](Designer/美术文档.md) | 建筑、星球、UI 和特效资产，以及视觉验收标准。 |
| [音效需求清单](Designer/音效需求清单.md) | 音效触发时机、现用与保留素材、试听链接。 |
| [项目清理清单](Designer/项目清理清单.md) | 资源整理记录、缓存重建与迁移检查。 |
| [最小白盒开发文档](Designer/高塔堆叠者-最小白盒开发文档.md) | 早期方案、数值实验和开发记录。现行规则见设计文档。 |

第三方资产及许可见[第三方声明](THIRD-PARTY-NOTICES.md)。
