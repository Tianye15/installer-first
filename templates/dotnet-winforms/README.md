# 通用 WinForms 安装器模板（.NET 10）

把 `game.profile.json` 改成一个游戏的常量，就能得到一个符合 Installer-First 规范的专属安装器：
白名单写入、staging 预校验、覆盖前备份、SHA-256 卸载校验、依赖检查、覆盖模式还原、卸载清理、共享目录同步、沙盒测试。

## 5 分钟套到新游戏

1. 复制本目录 `templates/dotnet-winforms` 到你的游戏工作目录。
2. 复制 `game.profile.example.json` 为 `game.profile.json`，按下面字段表填写。
3. 用 `skills/game-mod-installer-builder/scripts/pack-mod.ps1` 把 Mod 打成 zip，放进 `Mod库\`。
4. 构建（会先跑核心沙盒测试，再发布单文件 exe）：

```powershell
pwsh build.ps1 -Profile game.profile.json -OutDir dist -Version 1.0.0
```

输出 `dist\<适配档案里的 installerName>.exe`、`dist\game.profile.json`、`dist\Mod库\`。
双击 exe 即可运行（需要 .NET 10 桌面运行时；加 `-SelfContained` 打自带运行时版本，体积更大）。

## game.profile.json 字段

| 字段 | 必填 | 说明 |
|---|---|---|
| `installerName` | 是 | 安装器显示名称，也用作 exe 名（可在 build.ps1 用 `-InstallerName` 覆盖） |
| `gameName` | 是 | 游戏名（自动检测兜底、提示文案用） |
| `gameExe` | 是 | 游戏根目录下的启动 exe 名，用于校验目录是否正确 |
| `gameProcess` | 否 | 进程名（不带 .exe）；安装/卸载前若在运行会拒绝 |
| `steamAppId` | 否 | Steam AppID；用于读 `appmanifest_<id>.acf` 里的 `installdir` |
| `steamInstallDir` | 否 | `steamapps\common` 下的文件夹名（无 AppID 时兜底） |
| `toolName` / `toolExe` / `toolProcess` | 否 | 配套工具显示名、exe 名、进程名 |
| `allowedDirs` | 是 | 允许写入游戏目录的相对目录（以 `/` 结尾），如 `BepInEx/`、`dotnet/` |
| `allowedFiles` | 否 | 允许写入游戏根目录的文件名，如 `winhttp.dll` |
| `overlayFiles` | 否 | 覆盖模式：允许修改本体但必须备份并在卸载时还原的相对路径 |
| `cleanupPrefixes` | 否 | 卸载清理允许的目录前缀（如 `BepInEx/`） |
| `cleanupRootPatterns` | 否 | 卸载清理允许的根目录通配（如 `preloader_*.log`） |
| `pluginsDirRel` | 否 | 插件目录；卸载运行环境时若里面还有其它插件就保留运行期生成物 |
| `pluginCfgRel` | 否 | 插件配置相对路径（可选）；安装 `syncSharedDir` 的 tool 包时同步 `SharedDir` |
| `runtimeLabel` | 否 | 状态行里“运行环境”的显示名 |
| `runtimeMarkerRel` | 否 | 判断运行环境已装的标记文件（相对游戏目录） |
| `defaultToolDir` | 否 | 配套工具默认目录，支持 `%ENV%` |
| `installerDataFallback` | 否 | 安装器目录不可写时 `%LOCALAPPDATA%` 下的回退目录名 |
| `steamLaunchUri` | 否 | 预留：如 `steam://rungameid/2904000`，供平台壳启动游戏用 |

## 目录结构

```
templates/dotnet-winforms/
├─ game.profile.example.json    适配档案示例
├─ build.ps1                    测试 + 单文件发布 + 组装输出目录
├─ src/
│  ├─ InstallerTemplate.Core/   核心逻辑（无界面）：GameProfile/Models/InstallerCore
│  └─ InstallerTemplate.App/    WinForms 界面：Program/MainForm（符合 docs/UI_STANDARD.md）
└─ tests/InstallerTemplate.Tests/  控制台沙盒测试（假游戏目录）
```

## 测试覆盖

`tests/InstallerTemplate.Tests` 在临时目录造“假游戏目录 + 假工具目录 + 安装器数据目录”，验证：

- manifest 路径安全与白名单（拒绝 `..`、拒绝写 `Game.exe`、拒绝清理白名单外文件、允许覆盖模式）；
- 扫描排序（运行环境 → Mod → 配套工具）；
- 缺前置拒绝、安装运行环境/Mod/配套工具、SharedDir 同步；
- 被依赖时拒绝卸载、正常卸载、文件被改动后跳过不删并告警；
- 更新时删除旧版本残留文件；
- 覆盖模式文件卸载后还原原内容；
- 卸载运行环境清理 `BepInEx/` 运行期目录与 `preloader_*.log`；
- 全程游戏本体 exe 哈希不变。

## 注意

- 本模板是 v0.2 的 GUI 形态；命令行/平台对接参数（`--check --json`、`--uninstall-all` 等）在平台设计文档 `docs/PLATFORM_DESIGN.md` 中定义，后续版本实现。
- 不要为了省事把 `overlayFiles` 当万能钥匙：能外挂加载器（A 类）就不要覆盖本体（B 类）。
- 参考实现来源：《咒语旅团》Mod 安装器 v1.0.0，已抽离全部游戏专有常量。
