# 从专属安装器到统一管理平台：路线图

最终形态：**Installer-First Hub** —— 一个「管理安装器的平台」。
每个游戏仍有自己的轻量专属安装器（保证不碰本体、可回滚、能独立分享），上层平台负责发现、启动、汇总和健康检查。

```
┌────────────────────────────────────────────────────────────┐
│                 Installer-First Hub（管理平台）              │
│  游戏列表 ｜ 安装器健康检查 ｜ 账本总览 ｜ 一键回滚 ｜ 备份浏览    │
└───────────────┬──────────────────────────────┬─────────────┘
        ┌───────▼────────┐            ┌────────▼─────────┐
        │ 游戏 A 专属安装器 │            │ 游戏 B 专属安装器    │
        │ (同一 UI 规范)   │            │ (同一 UI 规范)      │
        └───────┬────────┘            └────────┬─────────┘
        ┌───────▼────────┐            ┌────────▼─────────┐
        │ A 的 manifest/  │            │ B 的 manifest/     │
        │ 账本/备份/包库   │            │ 账本/备份/包库      │
        └────────────────┘            └──────────────────┘
```

## v0.1 规范与理念（当前）

- [x] 理念文档、对照与致谢
- [x] manifest schema 2 规范 + JSON Schema
- [x] GameProfile JSON Schema
- [x] 安装器界面规范 v0.1
- [x] AI Skill：`game-mod-installer-builder`（含 `pack-mod.ps1` 打包校验）
- [x] 最小示例包 `examples/sample-mod`
- [x] 仓库 README 英文版 / 英文 Manifesto

## v0.2 统一模板（已完成初版）

- [x] 把《咒语旅团》C# WinForms 安装器抽成通用模板：游戏常量全部来自 `game.profile.json`（`templates/dotnet-winforms/`）
- [x] 模板自带：白名单校验、staging、备份、哈希卸载、依赖检查、SharedDir 同步、清理规则、覆盖模式还原
- [x] 模板自带沙盒测试（`tests/InstallerTemplate.Tests`，31 项）
- [ ] `pack-mod.ps1` 通用化：读取 `game.profile.json` 默认白名单，可选把目录直接打成 zip
- [x] 文档：5 分钟给新游戏套模板的教程（`templates/dotnet-winforms/README.md`）

## v0.3 模板增强 / 平台对接

- [ ] 安装器模板增加无界面模式：`--headless --check/--install-all/--uninstall-all/--health --deep/--restore-overlay --json`（契约见 `docs/PLATFORM_DESIGN.md`）
- [ ] 操作日志先行 + 中途崩溃自动回滚（参考 BestaFera 的日志设计）
- [ ] 首次改动前记录游戏目录白名单基线（`snapshots/基线.json`），用于卸载后比对
- [ ] 评估 Python / Tauri 版本，覆盖非 Windows 或不想装 .NET 的场景
- [ ] 统一 `installed.json` 跨实现兼容

## v0.4 管理平台（Hub，设计见 `docs/PLATFORM_DESIGN.md`）

- [ ] Hub 扫描 `%LOCALAPPDATA%\InstallerFirst\games\<id>\`（或 exe 同目录实例），显示安装器版本、已装包数量、账本完整性、备份数量
- [ ] 启动编排：Hub → 调起专属安装器检查/更新 → 启动游戏；游戏退出后可选还原覆盖模式文件
- [ ] 一键操作：重新校验文件完整性 / 一键更新全部 / 依赖逆序卸载全部并还原 / 卸载后与基线比对 / 移除安装器（保留退路）
- [ ] 游戏更新检测：核对账本哈希，提示哪些文件被游戏更新覆盖、需要重新应用
- [ ] 外部管理器适配器（MO2 / r2modman / Gale / GMM / Vortex）：发现、启动、调用 purge，不复制其复杂逻辑
- [ ] 平台自身更新与安装器模板更新提示

## v0.5 生态与分享

- [ ] 发现游戏并自动生成 `game.profile.json` 草案（Steam/GOG/Epic/手动）
- [ ] 安装包索引（可选远程库）：按游戏列出可安装包、哈希、作者
- [ ] 导出/导入安装清单（换电脑一键还原某游戏的全部 Mod）
- [ ] 与既有管理器（GMM / r2modman / MO2）的格式互操作或迁移说明
- [ ] 社区规范：新游戏适配提交模板、审核清单

## 设计约束（不随版本变化）

1. 每个游戏的专属安装器必须能脱离 Hub 独立工作、独立分享。
2. Hub 不替游戏运行注入、不改游戏目录；它只管理安装器和账本。
3. 任何写入仍必须满足白名单、备份、SHA-256、可还原四件套。
4. 不支持的场景（反作弊/强联机校验/不可还原）在 Hub 里显示“仅评估，不修改”。
