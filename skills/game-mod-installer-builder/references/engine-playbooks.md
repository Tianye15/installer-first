# 引擎与平台摸底手册

按游戏类型选择路线；每一步都先只读确认。

## Unity 游戏

- **判定 Mono 还是 IL2CPP**：看游戏目录有没有 `GameAssembly.dll` + `*_Data\il2cpp_data`（IL2CPP）；只有 `*_Data\Managed\Assembly-CSharp.dll` 是 Mono。
- **首选加载器**：IL2CPP → BepInEx 6（Unity.IL2CPP 包，自带 `dotnet/`、`winhttp.dll`、`doorstop_config.ini`、`.doorstop_version`、`changelog.txt`）；Mono → BepInEx 5。备选 MelonLoader。
- **包布局**：`runtime` 包 = 加载器原包全部文件 + 调好的 `BepInEx\config\BepInEx.cfg`；`mod` 包 = `BepInEx\plugins\<插件>.dll`；`tool` 包放独立目录。
- **BepInEx 配置要点**：首次生成 interop 后 `UpdateInteropAssemblies = false` 加快启动；`[Logging.Console] Enabled = false` 不弹黑框；插件首次运行会自动生成 `BepInEx\config\<GUID>.cfg`。
- **坑**：BepInEx 递归加载 `plugins` 子目录（备份不能放里面）；插件启动拉起外部工具要用 `--autoclose` 之类参数并处理工具不存在的情况；卸载 runtime 时清理 `interop/cache/config/unity-libs/LogOutput.log/preloader_*.log`。
- **Steam 游戏**：自动检测读 `HKCU\Software\Valve\Steam\SteamPath` + `steamapps\libraryfolders.vdf`，启动用 `steam://rungameid/<appid>`（直接跑 exe 可能起不来）。

## 独立客户端 / 私服客户端（如寻仙类）

- **特点**：无官方 Mod 接口、热更新会覆盖文件、直接改客户端资源/脚本才能生效。
- **判定**：先查有没有官方补丁目录、资源覆盖目录（如 `patch/`、`data/` 可放散文件）、是否校验文件哈希。
- **路线**：优先找“不改原文件只新增/覆盖数据目录”的路径；只能覆盖原文件时启用**覆盖模式**：
  1. 改动前对游戏目录做一次完整基线（文件列表 + SHA256），备份将被覆盖的文件到游戏目录外；
  2. manifest 的 `overlayFiles` 明确列出允许覆盖的本体相对路径，未列出的本体文件照旧禁止；
  3. 卸载时按备份还原而不是删除；更新游戏后哈希变化 → 卸载跳过并提示先重新装/恢复备份；
  4. 给出“整目录快照 + 一键还原”脚本作为最后兜底（用户原话：不通过安装器也能还原）。
- **不建议做**：有反作弊、联机强制校验、内核保护的客户端。此时只输出只读结论，不写任何文件。

## Unreal / 其他引擎

- 外挂式加载器（unreal mod loader 等）或官方 Mod 目录：只写对应 Mod 目录，套用同一 manifest 白名单模型。
- 只能替换 pak/资源包的：按覆盖模式处理，pak 改动前必备份与哈希账本。

## 通用检查表

- [ ] 游戏目录、exe、进程名、启动方式
- [ ] 引擎/加载器/是否联机/反作弊
- [ ] 本次改动写哪些文件（相对路径清单）
- [ ] 白名单（允许目录 + 允许根文件 + 覆盖模式文件）
- [ ] 运行时依赖（.NET / 运行时 / 管理员）
- [ ] 备份位置（游戏目录之外）与卸载还原步骤
- [ ] 沙盒测试 + 真机测试 + 启动一次 + 卸载演练