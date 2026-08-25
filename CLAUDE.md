# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 项目概况

《戴森球计划》(Dyson Sphere Program) 的 BepInEx mod，fork 自 ProfessorCat305/MultipleDelivery-MOD 1.0.0。上游把物流配送器从单物品扩展为最多 6 种物品；本增强版在此之上增加每台配送器独立的"单次货运数量"设置（0 = 跟随原版科技值）。插件 GUID `org.ProfessorCat305.MultipleDelivery` 与上游相同，两个 DLL 不能共存。

## 构建

只能在 Windows 上构建（需要游戏本体的 Managed DLL 和 Thunderstore profile 里的依赖 DLL），本机 Ubuntu 无法编译。没有任何自动化测试；验证只能进游戏看。

```powershell
.\build.ps1 -DSPGameDir '<游戏目录>' -DSPProfileDir '<Thunderstore profile 目录>'
# 或设环境变量 DSP_GAME_DIR / DSP_PROFILE_DIR
```

office-4070（`ssh office4070`）具备全部构建条件，可远程编译验证：

- 仓库克隆在 `D:\Study\MultipleDeliveryEnchanced`（用户指定；只 git fetch/checkout 同步源码，不在里面改文件）
- 游戏目录 `D:\SteamLibrary\steamapps\common\Dyson Sphere Program`
- profile 目录 `%APPDATA%\Thunderstore Mod Manager\DataFolder\DysonSphereProgram\profiles\Default`
- 构建后直接部署：把 `bin\Release\MultipleDelivery-MOD.dll` 复制到 profile 的 `BepInEx\plugins\ProfessorCat-MultipleDelivery\` 覆盖（先备份原 DLL），用户开游戏即可验收

注意 cmd 单行命令里 `set P=...& %P%` 不生效（变量在 set 执行前已展开），远程命令直接写完整路径。

`build.ps1` 与 `.csproj` 各自维护一份源文件清单——新增 .cs 文件两处都要加。

**要看游戏侧逻辑（补 patch 前的必修课）**：从 office4070 拉 `Assembly-CSharp.dll`（仅 7.8MB，`scp "office4070:D:/SteamLibrary/steamapps/common/Dyson Sphere Program/DSPGAME_Data/Managed/Assembly-CSharp.dll" <本地路径>`，SFTP 字面路径、不要加内层引号），本机用 ilspycmd 反编译：`export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$HOME/.dotnet/tools:$PATH DOTNET_ROLL_FORWARD=Major`（SDK 装在用户目录，ilspycmd 8.2 目标 net6 需 roll-forward）。`ilspycmd -t <类名> xx.dll` 出 C#；`-il` 会倒出**整个程序集**的 IL（80MB+，落盘后 grep）。写 transpiler 前必须先看真实 IL 序列确认模式唯一。

## 架构

6 个源文件全在 `src/`，命名空间必须是 `MultipleDelivery_MOD.src`：入口 `MultipleDelivery.Awake()` 靠反射扫描该命名空间逐类 PatchAll，**放错命名空间的 patch 类会静默不生效**。

- `MultipleDelivery.cs` — 插件入口（BaseUnityPlugin + DSPModSave 的 IModCanSave，`LoadOrder.Preload`），Export/Import/IntoOtherSave 直接转发给 DispenserMutiFilterManager。
- `DispenserMutiFilterManager.cs` — 全局数据中枢：4 个 `static Dictionary`（planetId → dispenserId → 值），存 5 个扩展过滤格、两组 ordered 计数、单次货运数量；配送器建/删/Import 的生命周期钩子；存档二进制序列化。
- `DispenserPatch.cs` — 核心玩法（占全 mod 一半）：`PlanetTransport.RefreshDispenserTraffic`、`DispenserComponent.InternalTick`、`DispenserComponent.OnRematchPairs` 三个方法 Prefix + `return false` **整体替换**（fork 了原版方法体，游戏更新改这三处必须重新同步；与其他改同样方法的 mod 天然不兼容）。源码里 `//__instance.xxx` 形式的注释是与原版的差异路标，别删。
- `UIPatch.cs` — 配送器主窗口：克隆原版 filter-empty/filter-icon 各 5 份；定义共享槽位控件类 `UIFilter`（被 UIControlPanelPatch 复用）。
- `UIControlPanelPatch.cs` — 总控面板：左侧条目单行 6 图标（只读），右侧详情 6 个可编辑槽 + 设置区整体下移。
- `CourierCapacityUIPatch.cs` — 配送器窗口内"单次货运数量"输入框。

## 关键约定与坑

- **索引约定：0 = 原版槽（`DispenserComponent.filter`），1..5 = mod 扩展槽**（字典里下标 0..4）。`SupplyDemandPair.supplyIndex/demandIndex` 被 mod 重定义为过滤格下标，但**仅限配送器↔配送器配对**（`supplyId > 0`）；玩家配对分支里仍是原版的 grid 下标语义。
- **存档序列化顺序即协议**：Export 四块固定为 Filter → PlayerOrder → StorageOrder → CourierCarries，没有版本号字段。兼容旧存档全靠 Import 外层吞 `EndOfStreamException`——所以**新数据块只能追加到最末尾，绝不能改动或重排既有块**。
- **过滤器去重逻辑分散在三处**（Manager 的 SetDispenserFilter、UIFilter.OnItemPickerReturn、PlanetTransport_SetDispenserFilter_Patch 的 Prefix 拦截），改任意一处要同看另外两处。
- **UIFilter 靠子物体索引硬绑定**（`GetChild(2/3/4/5)`、`Find("current-count-text")` 等），同一套假设要同时被配送器窗口 filter-icon 和总控面板 itemButton 的 prefab 满足。
- **UI 定位一律基于渲染矩形**（`GetWorldCorners` + `InverseTransformPoint` 换算父容器坐标，或 localPosition 相对同级参照物），**不要拿别的控件的 `anchoredPosition` 加固定偏移推算**——该值依赖对方 anchor/pivot 设置，此前已两次把控件甩出窗口。也不要跨父容器混用坐标（新控件必须与参照控件同父）。
- UI 初始化在 `VFPreload.InvokeOnLoadWorkEnded` postfix，`HarmonyPriority` 排序：UIPatch(0) 先扩窗口，CourierCapacityUIPatch(-100) 后建控件。窗口尺寸用 `Mathf.Max` 而非直接赋值（不覆盖其他 mod 设的更大值）。
- **配送器窗口高度由 `UIDispenserWindow.ValueToUI` 每帧重算重写**（基础 328 + 滞留 70/回收 20/警告 37/仓储 16），预加载或开窗时改一次高度都活不过下一帧（1.1.5–1.1.8 连续踩坑）；且设置区（含 max-charging-power 行）锚定在窗口**底部**，只增高不抬设置区的话整块跟着底边下沉、行照样被裁。正确做法是 postfix ValueToUI 每帧追加高度并同步上抬底锚容器，见 CourierCapacityUIPatch 的 `AfterValueToUI`。首次运行日志里有完整锚定层级 dump（findstr "Courier capacity hierarchy"）。
- 部分字典读取无 ContainsKey 保护（DispenserPatch 的 CheckItemId/GetItem*Ordered、UIFilter.OnUpdate 等），排查 KeyNotFound/NRE 先怀疑某台配送器没被生命周期钩子补上条目。
- `DispenserMutiFilterManager.SetDispenserFilter` 里用 `LogError` 打正常流程日志是遗留调试代码，控制台刷红字不代表出错。

## 发版

版本号要同步改三处：`src/MultipleDelivery.cs` 的 `VERSION`、`Properties/AssemblyInfo.cs` 的两行、`README.md` 标题，并在 `CHANGELOG.md` 加条目。Nebula 联机同步未实现，只保证单机逻辑。
