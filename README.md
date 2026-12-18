# Floor Timer / 楼层计时器

Slay the Spire 2 模组（游戏版本 `v0.111.1`，依赖 BaseLib `v3.4.10`）。

## 功能

- 游戏内 HUD 同时显示当前层用时与本局总用时，精度到百分秒（`0.01` 秒，两位小数）。
- 暂停菜单期间计时冻结，与游戏原生单人暂停行为一致。
- 每局历史记录中按楼层类型显示最长、最短、平均楼层用时及样本数：
  - 普通战斗（`Monster`）
  - 精英战斗（`Elite`）
  - 首领战斗（`Boss`）
- 事件、商店、休息处、宝箱等非战斗楼层不计入历史统计；事件中触发的战斗仍按事件楼层排除。
- 楼层时间从进入该楼层节点开始，到选择下一个节点或本局结束时结算，包含战斗、奖励和选牌阶段。
- 模组配置中可分别开关或调整 HUD、精度、位置、缩放、不透明度及历史统计展示。

## 安装

需要先安装 [BaseLib 3.4.10](https://github.com/Alchyr/BaseLib-StS2/releases) 到游戏 `mods/BaseLib/`。

将本模组构建产物复制到 `Slay the Spire 2/mods/timertest/`：

```text
mods/
├─ BaseLib/
│  ├─ BaseLib.dll
│  ├─ BaseLib.pck
│  └─ BaseLib.json
└─ timertest/
   ├─ timertest.dll
   ├─ timertest.pck
   └─ timertest.json
```

本模组会使用游戏原生的 modded 存档档案；首次加载前建议备份存档。

## 配置

在游戏主菜单打开「模组配置」→「楼层计时器」：

| 分组 | 配置项 | 默认值 |
|---|---|---|
| 计时器显示 | 启用计时器 HUD | 开 |
| 计时器显示 | 显示当前层用时 | 开 |
| 计时器显示 | 显示本局总用时 | 开 |
| 计时器显示 | 非战斗楼层也显示当前层用时 | 开 |
| 计时器显示 | HUD 显示两位小数（0.01 秒） | 开 |
| 计时器显示 | HUD 位置 | 左上 |
| 计时器显示 | HUD 缩放（0.75–1.75） | 1.00 |
| 计时器显示 | HUD 不透明度（0.30–1.00） | 0.90 |
| 历史统计 | 记录并在历史记录中显示楼层用时 | 开 |
| 历史统计 | 历史统计显示两位小数（0.01 秒） | 开 |
| 历史统计 | 显示普通战斗楼层 | 开 |
| 历史统计 | 显示精英战斗楼层 | 开 |
| 历史统计 | 显示首领战斗楼层 | 开 |

配置保存在游戏的 `mod_configs/timertest.cfg`，修改后即时生效。

## 历史记录

已完成的对局会在原版历史记录界面顶部显示「楼层用时」表格。定位方式为「主菜单」→「百科大全」→「历史记录」。

本模组不修改原版 `.run` 历史文件，而是按存档档案写入本机侧载文件：

```text
<user data>/steam/<steam id>/modded/profile<N>/timertest/history/<StartTime>.json
```

- 旧对局或未启用历史统计时记录的局没有侧载数据，显示「本局没有记录楼层计时数据」。
- 侧载历史仅保存在本机，不随 Steam 云同步。
- 联机对局不启用本模组的计时与统计。

## 已知行为

- 本模组不替换游戏原生计时器。原版设置中的「显示对局计时器」若也开启，会与本模组的总用时同时显示，可按需在原版设置中关闭。
- 进行中对局的高精度计时通过 BaseLib 扩展字段保存在原生存档中。游戏的「保存并退出」沿用原生检查点行为，退回到最近一次检查点（通常是当前或上一层入口）时，计时也恢复到该检查点的值。
- `0.01` 秒为显示与统计精度，底层使用单调时钟按微秒累计；60 FPS 下最后两位每帧会前进约 1–2 个百分秒，属于正常跳数。

## 构建与测试

本地构建前需在 `Directory.Build.props` 配置 `GodotPath` 和 `Sts2Path`。

```powershell
dotnet build timertest.sln
dotnet run --project tests/TimerCoreTests/TimerCoreTests.csproj
dotnet publish timertest.csproj -c Release
```

`dotnet publish` 会导出 `timertest.pck` 并连同 `.dll`、`.json` 复制到游戏 `mods/timertest/`。测试工程不参与模组打包（`tests/` 已从 csproj 与 PCK 导出中排除）。
