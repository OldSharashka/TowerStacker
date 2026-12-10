# TowerStacker 协作接手指南

TowerStacker 是单人球面建筑放置游戏。玩家每回合在指定面依次放三栋建筑，用边、角邻接和规则卡牌得分。正式体验从 `ArtPrototype` 开始，整局为 18 回合、54 个放置格，默认目标 170 分。

## 第一次接手

1. 克隆仓库，执行 `git lfs install` 和 `git lfs pull`。通过 `git lfs ls-files` 确认 `Base_Module.fbx` 参与 LFS，工作区中的 FBX 应为实际模型文件。
2. 用 Unity Hub 打开仓库根目录，选择 `ProjectSettings/ProjectVersion.txt` 中的 **Unity 2022.3.62f2c1**。等待导入和编译完成。
3. 打开 [ArtPrototype](../Assets/_Project/Scenes/ArtPrototype.unity)，按 Play 后切到 Game。开始页可观察飞鸟和间歇水纹。进入游戏后，将底部可用建筑拖到当前玻璃面，再试一次手动转球、滚轮缩放和重掷。
4. 需要复现玩法时，用 F1 面板记录本局种子。修改计分或卡牌后运行 EditMode，并在 Game 中核对一次实际落地和预览。调试填盘适合检查满铺、接缝和结算，输入时序仍要通过实际拖拽确认。

## 文档分工

| 文档 | 适用任务 |
| --- | --- |
| [项目 README](../README.md) | 安装、操作、当前功能概览、构建入口。 |
| [设计文档](设计文档.md) | 确认游戏流程、基础计分、卡池、等级和储备卡状态。 |
| [开发文档](开发文档.md) | 找代码、场景引用和渲染入口，按功能选择验证方法。 |
| [美术文档](美术文档.md) | 找建筑、星球、UI 和特效资产，核对视觉目标与验收标准。 |
| [音效需求清单](音效需求清单.md) | 按事件试听、替换音频，核对当前用稿、保留素材和音量分组。 |
| [项目清理清单](项目清理清单.md) | 查阅清理历史、缓存重建和资源搬移注意事项。执行前重新核对当前引用。 |
| [最小白盒开发文档](高塔堆叠者-最小白盒开发文档.md) | 回看早期白盒目标、设计推演和数值实验。现行玩法和工程路径以本表前五份文档及项目源码为准。 |

## 从现象找到入口

| 任务 | 第一处检查 | 跑通后核对 |
| --- | --- | --- |
| 卡牌分数、升级、候选池 | `TowerRun`、`CardCatalog`、`CardEffects`、`ScoringPipeline` | 同名升级及唯一牌、强化后的显示与实得分、首轮第 3 回合后出现选牌。 |
| 拾取、旋转、换面或停稳后弹牌 | `GameLoop`、`PlanetSpin`、`PlanetArtPresentation.Pick` | 空格和占用格、跨面边界、近远镜头、飘分与转场结束的先后顺序。 |
| 建筑角缝、颜色、拖拽供分光晕 | `PlanetBuildingSurface`、`BuildingTypes.asset`、`BuildingScoreOutlineFeature` | 长条合并、跨棱及三面角、放置前后的海面亮度。 |
| 开始页、网格可见性、海面波纹与飞鸟 | `GameLoop.Start/NewRun`、`PlanetArtPresentation`、`PlanetPlacementEffects`、`RippleEffectURP` | 开始页无网格，点击开始后清掉菜单特效、恢复网格与当前面玻璃，首栋仍触发对局特效。 |
| 菜单、卡栏、托盘和音量 | `GameMenuView`、`CardBarView`、`RuleCardView`、`TowerAudio` | Game 窗口适配、UI 拦截、两个滑杆与持久化、实际事件和试听。 |

交接时记下涉及的场景与入口、复现步骤或种子、修改过的资产引用、跑过的测试和对应提交号。桌面包体和本地素材草稿由各自的发布或素材流程分发，运行时资源从 `Assets` 内读取。
