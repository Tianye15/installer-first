# 安装包与游戏档案规范（manifest schema 2）

本规范定义 Installer-First 兼容安装器必须理解的安装包结构、字段、路径安全规则与卸载语义。任何语言实现（C# WinForms、Python、Rust、PowerShell…）只要满足本规范，即可视为兼容安装器。

## 1. 安装包 zip 结构

```
<任意名>.zip
├─ manifest.json     必须，位于压缩包根目录（不能套文件夹）
├─ payload/...       负载文件，路径与 manifest.files[].src 对应
└─ 说明.txt          可选，给人看的说明
```

## 2. manifest.json 字段（schema = 2）

| 字段 | 必填 | 说明 |
|---|---|---|
| `schema` | 是 | 固定 `2` |
| `id` | 是 | 包唯一标识，`^[a-z0-9][a-z0-9._-]{1,63}$` |
| `name` | 是 | 显示名称 |
| `version` | 是 | 版本字符串；与已装版本不同即视为“可更新” |
| `author` / `description` | 否 | 作者与说明 |
| `kind` | 是 | `runtime`（前置运行环境）/ `mod`（功能 Mod）/ `tool`（独立配套工具） |
| `target` | 是 | `tool` 或 `game`；`kind=tool` 时必须是 `tool`，否则 `game` |
| `requires` | 否 | 依赖包 `id` 数组；安装前必须已安装，被依赖时拒绝卸载 |
| `files` | 是 | `[{ "src": "payload/...", "dst": "相对目标根路径" }]`，dst 不可重复 |
| `directories` | 否 | 顺带创建的空目录（相对目标根） |
| `uninstallCleanup` | 否 | 卸载时清理的运行期生成物（只允许 `BepInEx/` 前缀或 `preloader_*.log` 通配） |
| `defaultToolDir` | 否 | target=tool 的默认目录，支持 `%ENV%` |
| `syncSharedDir` | 否 | true 时工具装完把插件配置中的 `SharedDir` 改写为本工具目录（改前备份） |

机器可读版本：[schema/manifest.schema.json](../schema/manifest.schema.json)。

## 3. 路径安全规则

- `src`、`dst`、`directories`、`uninstallCleanup`：禁止绝对路径、盘符、`..`、`.`、空段与非法文件名字符（`preloader_*.log` 清理通配单独放行）。
- `target=game` 时 `dst` 必须命中该游戏的 GameProfile 白名单：
  - 允许目录（示例）：`BepInEx/`、`dotnet/`
  - 允许根文件（示例）：`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`changelog.txt`
  - 覆盖模式额外允许的本体文件：列入 `overlayFiles`，安装时必须备份、卸载时必须还原。
- `target=tool` 只写配套工具目录。

## 4. GameProfile（游戏适配档案）

游戏相关常量独立成档案（JSON Schema 见 [schema/game-profile.schema.json](../schema/game-profile.schema.json)）：

```json
{
  "gameName": "Example Game",
  "gameExe": "ExampleGame.exe",
  "gameProcess": "ExampleGame",
  "toolProcess": "Trainer",
  "steamAppId": "123456",
  "allowedDirs": ["BepInEx/", "dotnet/"],
  "allowedFiles": ["winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt"],
  "overlayFiles": [],
  "pluginCfgRel": "BepInEx\\config\\example.mod.cfg",
  "defaultToolDir": "%LOCALAPPDATA%\\ExampleTrainer",
  "installerDataFallback": "%LOCALAPPDATA%\\ExampleModInstaller"
}
```

## 5. 安装器数据目录布局（建议）

```
<exe 所在目录，不可写则回退 %LOCALAPPDATA%\<安装器名>\
├─ 安装器.exe / 依赖
├─ Mod库\*.zip              安装包库
├─ installer.config.json    游戏目录、工具目录
├─ installed.json           已装包记录
├─ 备份\<时间戳>\<id>\...    安装前原文件备份
└─ 安装日志.txt
```

`installed.json` 中每个已装包至少记录：`id / name / version / kind / target / installDir / requires / files[{rel, sha256, size, backup}] / createdDirs / uninstallCleanup`。

## 6. 核心算法

### Install(pkg, cfg)

1. 校验包有效（manifest、zip 内文件齐全）、目标目录合法（存在 `gameExe`）、游戏/工具进程未运行。
2. 检查 `requires` 均已安装。
3. 解包到 `_staging_<guid>` 并计算 SHA-256；此步失败不得改动目标目录。
4. 创建 `directories`；逐个提交文件：目标已存在且哈希不同 → 先备份到 `备份\<时间戳>\<id>\<rel>`；哈希相同则跳过写入。
5. 更新场景：旧版本有、新版本没有的文件，哈希一致才删除。
6. 写 `installed.json`；`syncSharedDir` 时同步插件配置（改前备份旧配置）。

### Uninstall(id, cfg)

1. 仍有其他已装包 `requires` 它 → 拒绝。
2. 进程检查。
3. 逆序处理 files：不存在 → 跳过；哈希与安装时不一致 → **跳过不删并告警**；有备份 → 还原备份；否则删除。
4. 删除空的 `createdDirs`。
5. 有 `uninstallCleanup` 且插件目录已无其他插件 → 清理白名单运行期文件/目录；否则保留并告警。
6. 从 `installed.json` 移除。

### 中途失败回滚（推荐实现）

先写操作日志再动文件；安装器启动时若发现未完成日志，自动按日志回滚。复制使用临时文件 + 原子替换（同目录 `.installing` → `File.Move(..., overwrite: true)`）。

## 7. 目标冲突

- 装 B 时若 `dst` 已属于已装包 A：B 备份 A 的文件并在记录里保存 backup；卸 B 还原 A 文件；卸 A 时若文件已被 B 改动，哈希校验跳过并告警。
- 后续版本应在安装前显式提示“目标文件正被包 X 占用”。

## 8. 验证清单

- [ ] 假游戏目录沙盒测试：正常安装、缺前置拦截、被依赖拦截、备份/还原、篡改跳过、清理运行期生成物、原本体哈希不变
- [ ] 真机安装：关闭游戏后安装，界面状态“已安装、文件完整”
- [ ] 启动游戏一次，日志无报错
- [ ] 卸载演练：还原原文件 / 文件消失