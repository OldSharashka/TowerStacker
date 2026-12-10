# TowerStacker 协作入口

先读 [Designer 接手指南](Designer/README.md)，再根据任务打开对应的现行文档。它们汇总了玩法口径、代码入口、资产引用和验证步骤。

- 使用 `ProjectSettings/ProjectVersion.txt` 指定的 Unity 2022.3.62f2c1。克隆后执行 `git lfs pull`，确认建筑模块已经还原。
- 在 `Assets/_Project/Scenes/ArtPrototype.unity` 的 Game / Play 模式验收完整体验。用 `Whitebox.unity` 隔离玩法和计分问题。
- 棋盘与计分从 `Assets/_Project/Scripts/Core` 查起。每面 3×3 是玩法格，9×9 是建筑表现。修改拖拽提示或得分时，核对共用计分管线与跨面邻接。
- 修改 Unity 资产时保留 `.meta` 和场景、材质、预制体引用。修改可见行为后同步对应的 Designer 文档，并记录实际运行过的验证。
