# 结构地图 / Structure Map

本仓库包含两个独立的市场结构辅助指标：

- **ATAS 版**：C# 主图指标，显示 BOS、CHOCH、订单块（OB）、公平价值缺口（FVG）、EQH/EQL、强弱高低点、高估/折价区、Swing 成交量分布（VP/POC）和状态面板。
- **MT5 版**：MetaTrader 5 的 Smart Money Concepts 主图指标。

它们都只用于图表分析和复盘，不自动下单，也不提供确定性交易建议。

## 项目结构

```text
StructureMap/
├─ StructureMapAtasIndicator.cs              # ATAS 源码（已包含性能优化）
├─ StructureMapAtasIndicator.csproj          # ATAS 工程
├─ SwingVolumeProfile.cs                   # Swing 逐价成交量与 POC 计算
├─ release/
│  └─ StructureMapAtasIndicator.dll           # 已编译的 ATAS 发布文件
├─ MT5/
│  ├─ SmartMoneyConcepts/
│  │  └─ Smart_Money_Concepts_MT5.mq5         # MT5 源码
│  └─ release/
│     └─ Smart_Money_Concepts_MT5.ex5         # 已编译的 MT5 发布文件
├─ 结构地图_使用说明.md
└─ 结构地图_代码逻辑说明.md
```

目前未在本机 `D:\code` 中找到同系列的 MT4（`.mq4` / `.ex4`）版本，因此仓库暂不包含 MT4 指标。

## ATAS：编译与导入

### 编译

本机需要安装 ATAS，并确保其程序集位于默认目录 `C:\Program Files (x86)\ATAS Platform`。在仓库根目录运行：

```powershell
dotnet restore .\StructureMapAtasIndicator.csproj
dotnet build .\StructureMapAtasIndicator.csproj -c Release --no-restore
```

构建输出为：

```text
bin\Release\net10.0-windows\StructureMapAtasIndicator.dll
```

发布前，将该 DLL 复制到 `release\StructureMapAtasIndicator.dll`；仓库当前 `release` 目录中的文件已经按性能优化后的源码重新生成。

### 导入 ATAS

1. 完全退出 ATAS。
2. 复制 [StructureMapAtasIndicator.dll](release/StructureMapAtasIndicator.dll) 到 `%APPDATA%\ATAS\Indicators`。
3. 重新启动 ATAS，打开任意图表。
4. 在指标列表中搜索 `StructureMapAtasIndicator`，添加到主图。
5. 首次加载较长历史数据时请等待指标完成计算；默认参数已启用对象数量与刷新频率限制，以降低图表卡顿风险。

## MT5：导入、编译与加载

MT5 文件位于：

- 源码：[Smart_Money_Concepts_MT5.mq5](MT5/SmartMoneyConcepts/Smart_Money_Concepts_MT5.mq5)
- 已编译文件：[Smart_Money_Concepts_MT5.ex5](MT5/release/Smart_Money_Concepts_MT5.ex5)

选择以下一种方式安装即可；若同时复制 `.mq5` 与 `.ex5`，请以编译后的 `.ex5` 为实际加载版本。

### 方式一：使用已编译的 EX5（最快）

1. 在 MT5 中选择 **文件 → 打开数据文件夹**。
2. 进入 `MQL5\Indicators`；可新建 `StructureMap` 子目录以便整理。
3. 将 `MT5\release\Smart_Money_Concepts_MT5.ex5` 复制到该目录。
4. 重启 MT5，或在“导航器 → 指标”处右键选择“刷新”。
5. 在“导航器 → 指标 → StructureMap”（若使用了子目录）中找到 `Smart_Money_Concepts_MT5`，拖到图表即可。

### 方式二：使用 MQ5 源码自行编译

1. 在 MT5 中选择 **文件 → 打开数据文件夹**，进入 `MQL5\Indicators`。
2. 复制 `MT5\SmartMoneyConcepts\Smart_Money_Concepts_MT5.mq5` 到该目录或其 `StructureMap` 子目录。
3. 在 MT5 中按 **F4** 打开 MetaEditor，打开刚复制的 `.mq5` 文件。
4. 按 **F7** 编译；确认工具箱显示 `0 errors, 0 warnings`。
5. 回到 MT5，在“导航器 → 指标”中右键刷新，再将指标拖到目标图表。

如果修改了 MQ5 源码，重复方式二即可生成新的 EX5。安装或更新时先从图表移除旧指标实例，再添加新版本，便于确认图表对象已按新版逻辑重建。

## 进一步说明

- [ATAS 使用说明](结构地图_使用说明.md)
- [ATAS 代码逻辑说明](结构地图_代码逻辑说明.md)
- MT5 与 ATAS 是独立平台实现，参数名称和显示细节不保证完全一一对应。
