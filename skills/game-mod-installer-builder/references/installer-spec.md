# 安装器规格（manifest schema 2 与核心算法）

本规格是 Installer-First 的最小实现约定，可直接移植到新游戏。

## 1. 安装包 zip 结构

```
<任意名>.zip
├─ manifest.json     必须，位于根目录（不能套文件夹）
├─ payload/...       负载文件，路径与 manifest.files[].src 对应
└─ 说明.txt          可选
```

## 2. manifest.json 字段（schema = 2）

| 字段 | 必填 | 说明 |
|---|---|---|
| schema | 是 | 固定 2 |
| id | 是 | `^[a-z0-9][a-z0-9._-]{1,63}$`，全局唯一 |
| name / version / author / description | name/version 必填 | 展示与更新判断用（版本字符串不同即“可更新”） |
| kind | 是 | `runtime`（运行环境） / `mod`（功能 Mod） / `tool`（配套工具） |
| target | 是 | kind=tool 时为 `tool`，其余为 `game` |
| requires | 否 | 依赖的包 id 列表；安装前必须已装，卸载时被依赖则拦截 |
| files | 是 | `[{ "src": "payload/...", "dst": "相对目标根路径" }]` |
| directories | 否 | 顺带创建的空目录（相对目标根） |
| uninstallCleanup | 否 | 卸载时清理的运行期生成物（相对目标根，支持唯一通配 `preloader_*.log`；其余只允许 `BepInEx/...` 类白名单前缀） |
| defaultToolDir | 否 | target=tool 的默认目录，支持 `%ENV%` |
| syncSharedDir | 否 | true 时，工具装完把插件配置里的 `SharedDir` 改写为本工具目录（改前备份） |

## 3. 路径安全规则

- 所有 `src`/`dst`/`directories`/`uninstallCleanup`：禁止绝对路径、盘符、`..`、`.`、空段、非法文件名字符（清理通配项单独放行）。
- target=game 时 `dst` 必须在 GameProfile 白名单内，例如：
  - 允许目录：`BepInEx/`、`dotnet/`（或该游戏加载器对应的目录）
  - 允许根文件：`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`changelog.txt`（按游戏调整）
- 覆盖模式（游戏只允许改本体时）：把被覆盖的本体相对路径列入“允许但必须备份”的清单；卸载时从备份还原，不直接删除。

## 4. GameProfile（移植时改这些）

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

## 5. 安装器数据目录布局

```
<exe 所在目录，不可写则 %LOCALAPPDATA%\<名称>\
├─ <安装器>.exe / ...（exe 与依赖）
├─ Mod库\*.zip              可导入的安装包
├─ installer.config.json   游戏目录、工具目录
├─ installed.json          每个已装包：id/name/version/kind/target/installDir/requires/files[{rel,sha256,size,backup}]/createdDirs/uninstallCleanup
├─ 备份\<时间戳>\<id>\...   安装前已存在的不同文件
└─ 安装日志.txt
```

## 6. 核心算法

**Install(pkg, cfg)**
1. 校验包有效、目标根目录合法（存在 gameExe；进程未运行）。
2. 检查 `requires` 都已安装。
3. 把包内所有文件解到 `_staging_<guid>` 并计算 SHA256（此步失败不动目标目录）。
4. 创建 `directories` 声明的目录；逐个提交：目标已存在且哈希不同 → 先复制到 `备份\<时间戳>\<id>\<rel>` 并记入 backup；哈希相同则跳过写入。
5. 更新场景：旧版本有、新版本没有的文件，哈希一致才删除。
6. 写入 `installed.json`；若 `syncSharedDir` 则同步插件配置里的 SharedDir（先备份旧配置）。

**Uninstall(id, cfg)**
1. 若仍有其他已装包 `requires` 它 → 拒绝。
2. 进程检查。
3. 逆序处理 files：文件不存在 → 记跳过；哈希与安装时不一致 → **跳过不删并告警**；有备份 → 还原备份；否则删除。
4. 删除空的 createdDirs。
5. 若有 `uninstallCleanup` 且目标目录的插件目录已无其他插件 → 清理白名单运行期文件/目录；插件目录还有别的插件则保留并告警。
6. 从 `installed.json` 移除。

**目标冲突（file ownership）**
- 装 B 时若 `dst` 已属于已装包 A：B 的安装会备份 A 的文件并在 `installed.json` 记下 backup；卸 B 会还原 A 文件；卸 A 时若文件已被 B 改动，哈希校验会跳过并告警。扩展安装器时建议在安装前显式提示“目标文件正被包 A 占用”。

## 7. UI 最小功能

- 环境区：游戏目录（自动检测/浏览/打开）、配套工具目录（更改/打开）、状态行（游戏/运行环境/工具是否就位、数据目录、Mod库）
- 包列表：安装包、版本、类型、依赖、状态、来源文件
- 按钮：导入压缩包…、安装/更新所选、卸载所选、一键安装/更新全部、刷新、打开 Mod 库、查看日志、打开备份
- 详情区显示所选包 manifest、安装文件列表；底部规则说明

## 8. 已踩过的实现细节

- `uninstallCleanup` 中的通配项（`preloader_*.log`）必须在路径校验里单独放行，否则 `*` 会被当作非法字符导致整个 runtime 包被判无效。
- 安装包描述等文案里的文件数量要与实际一致（注意区分文件条目与附带的配置文件）。
- 单文件 exe 发布（framework-dependent）：`dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true`；在另一台机器运行需要 .NET 桌面运行时，分享给没有运行时的人时改 `--self-contained true`（体积大很多）。