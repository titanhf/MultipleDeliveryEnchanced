# MultipleDelivery Enhanced 1.1.7

基于 [ProfessorCat305/MultipleDelivery-MOD](https://github.com/ProfessorCat305/MultipleDelivery-MOD) 1.0.0 制作的增强版本。

## 新功能

- 每个物流配送器可直接设置单次运货数量，范围为 `1–1,000,000`。
- 输入 `0` 时恢复使用当前游戏科技决定的原版运载量。
- 设置保存在本 Mod 的独立存档数据中，不修改全局科技数值。
- 总控面板左侧配送器条目以紧凑的单行列表显示全部六种货物。
- 总控面板右侧将六个物品槽与配送模式设置分成上下两行；本地星球的额外槽位也可直接修改。
- 普通配送器窗口的单次运货数量位于“最大充能功率”下方。

## 安装

1. 备份存档。
2. 在 Thunderstore Mod Manager 中安装原版 `ProfessorCat-MultipleDelivery` 及其依赖。
3. 用本项目编译生成的 `MultipleDelivery-MOD.dll` 替换：
   `BepInEx/plugins/ProfessorCat-MultipleDelivery/MultipleDelivery-MOD.dll`
4. 启动游戏后打开物流配送器窗口，在“单次货运数量（0=原版）”中输入整数。

不要同时保留原版和增强版的两个 DLL；它们使用相同的插件 GUID。

## 兼容性

- 可以读取 1.0.0 的 Mod 存档数据；新增的运货数量默认为 `0`（原版科技值）。
- 从 1.1.x 降回 1.0.0 前应先备份存档。1.0.0 不认识新增的数据块。
- 当前只完成单机逻辑验证；Nebula 联机同步未实现。

## 构建

需要安装 Visual Studio 或 Visual Studio Build Tools，并准备《戴森球计划》及 Thunderstore 配置目录。

```powershell
.\build.ps1 `
  -DSPGameDir 'D:\SteamLibrary\steamapps\common\Dyson Sphere Program' `
  -DSPProfileDir 'C:\path\to\Thunderstore\DysonSphereProgram\profiles\Default'
```

也可以设置环境变量 `DSP_GAME_DIR` 和 `DSP_PROFILE_DIR` 后直接运行 `build.ps1`。

## 来源与许可

本项目派生自 ProfessorCat305 的 MultipleDelivery-MOD，并保留其提交历史。上游仓库未提供许可证文件；除非相关权利人另行授权，公开源码不表示授予复制、修改或再分发许可。
