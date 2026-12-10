# TowerStacker 编码代理指南

本文件适用于整个仓库。TowerStacker 是 Unity/C# 单人球面放置游戏。运行入口是 `ArtPrototype`，规则隔离场景是 `Whitebox`。先检查当前改动，再从对应场景、代码和测试定位任务。

## 环境与命令

- Unity 版本以 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 为准，当前为 **2022.3.62f2c1**。URP 14.0.12，使用旧版 Input Manager、uGUI 和 TextMesh Pro。依赖清单在 `Packages/manifest.json`。
- 从仓库根目录执行以下命令。首次导入前确认 `git lfs ls-files` 中的 `Base_Module.fbx` 已还原为模型。使用实际安装的同版本 Unity 可执行文件路径。

```sh
git status --short
git lfs install
git lfs pull
git lfs ls-files

UNITY_EDITOR="/absolute/path/to/Unity"
mkdir -p Logs
"$UNITY_EDITOR" -batchmode -projectPath "$PWD" \
  -runTests -testPlatform EditMode \
  -testResults "$PWD/Logs/editmode.xml" -logFile "$PWD/Logs/editmode.log"
git diff --check
```

- 已打开同一项目时，在 Unity 的 Test Runner 运行 EditMode，或在独立副本执行批处理，避免项目锁。批处理结束后读 XML 的总数与失败项。测试在 `Assets/_Project/Tests/EditMode`，程序集为 `Game.Tests.EditMode`。
- Play 验收打开 [ArtPrototype](Assets/_Project/Scenes/ArtPrototype.unity) 并切到 Game。打包核对 [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset) 中的启动场景，macOS 选 Universal，Windows 选 x86_64。详细步骤见[开发文档](Designer/开发文档.md#双端打包)。

## 按任务定位

| 要改什么 | 先查哪里 | 重点验收 |
| --- | --- | --- |
| 棋盘、跨面、回合、计分 | `Scripts/Core` 下的 `BoardTopology`、`TowerRun`、`ScoringPipeline` | 用 `TopologyTests`、`FlowTests`、`ScoringTests` 检查格数、邻接、回合及预览和实得分。 |
| 卡池、等级、卡牌 UI | `CardCatalog`、`CardEffects`、`TowerRun`、`CardChoiceView`、`CardBarView` | 用 `CardTests` 和 Play 核对唯一牌、升级、强化、回响、选后等级和实际得分。 |
| 输入、换面及时序 | `GameLoop`、`PlanetSpin`、`PlanetArtPresentation.Pick` | 实际拖拽、滚轮、跨面拾取、取消与松手。第三栋落地后等弹分播完再换面，停稳后再显示待选卡。 |
| 建筑、玻璃、供分光晕 | `PlanetBuildingSurface`、`BuildingTypes.asset`、`PlacementFaceGlass`、`BuildingScoreOutlineFeature` | 同面拼接、跨棱、三面交点、远侧遮挡和拖拽期间的海面亮度。 |
| 开始页、放置特效、音频 | `GameLoop.Start/NewRun`、`PlanetPlacementEffects`、`RippleEffectURP`、`TowerAudio` | 开始页无网格，进局时清除菜单特效并恢复棋盘。抽查落地波纹、水花、首栋飞鸟和音量分组。 |

上表的脚本都在 [Assets/_Project/Scripts](Assets/_Project/Scripts) 下。规则和资源细节分别见[设计文档](Designer/设计文档.md)、[开发文档](Designer/开发文档.md)、[美术文档](Designer/美术文档.md)和[音效清单](Designer/音效需求清单.md)。最小白盒文档用于查历史方案。

## 实现约束与代码风格

- `Game.Core` 保持纯 C#。由 `TowerRun` 校验和写入棋盘及得分，Unity 侧通过事件刷新表现。以 `TowerRun.PreviewPlacement` 和 `Place` 为例，预览与实放共用计分管线，预览只读。供分建筑和触发牌提示复用该结果。
- 固定玩法规模为六面各 3×3，共 54 格。每面 9×9 仅用于建筑表现。试玩规则未变时，保留跨面邻接、种子随机调用顺序和既有回合节奏。默认首轮开局无选卡，首次在第 3 回合完成后出现。
- 保持邻近 C# 文件的命名和布局。私有字段沿用所在类的命名方式，序列化字段优先保留名称，确需改名时处理已有场景和预制体的迁移。扩展卡牌先复用现有效果和事件，选牌预览及持有栏沿用生效等级入口。
- 移动已被引用的 Unity 资源时保留 `.meta` 与 GUID，检查场景、预制体、材质和 Shader 的引用。改音效枚举时保留既有序列化数值。切换动画、拖拽结束或失焦时检查高亮与输入锁有没有残留。

## 操作边界与交付

- 先检查 `git status`，保留用户的未提交改动。涉及项目 Unity 版本、URP、包依赖、场景启动顺序或跨项目资产迁移时，按任务明确的范围执行。扩大范围前先向用户说明涉及的配置和原因。
- 提交只包含对应源码、场景、资产、`.meta` 和文档。排除本机凭据、绝对安装路径、缓存、临时验证脚本和包体。仅在用户要求时提交或推送。
- 按改动类型验证。规则改动运行 EditMode，表现和交互在 Play 实际触发。涉及整局流程时核对 54 次放置、5 次选牌和最终结算，F1 填盘用于检查满铺及接缝，鼠标交互另行实测。
- 改变玩法、视觉或音频行为时同步相应的 [项目文档](README.md#项目文档)。交付时记录场景、复现步骤或种子、验证结果及未验证的项目。
