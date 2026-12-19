# Installer-First · 安装器先行

> 现在的大型游戏越来越多，可改游戏的方式却越来越分散：有人不用现成安装器，有人装了一堆却记不清装过什么，也没人提醒你动手前先留条退路。AI 时代又让修改游戏变得前所未有地容易，常常一改就停不下来。既然如此，不如做一个「Mod 管理器的管理平台」把这一切统一管起来——动手之前，先做好防护、留足后路。
>
> **Do not touch a game until there is a way back.**

一个游戏改动安全规范 + 可复用 AI Skill + 安装器界面与包格式标准，目标是把「先留后路，再动手改游戏」变成默认习惯，并逐步汇聚成一个统一的 Mod 管理平台。

[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Spec](https://img.shields.io/badge/manifest-schema%202-blue.svg)](schema/manifest.schema.json)
[![Skill](https://img.shields.io/badge/AI%20Skill-ready-purple.svg)](skills/game-mod-installer-builder/SKILL.md)

[English README](README.en.md)

---

## 这个项目解决什么问题

Mod 圈常见的流程是：看到教程 → 手动往游戏目录拷文件、改配置 → 玩了两周忘了改过什么 → 游戏更新或崩了 → 没法还原，只能删了重装几十 GB。

**Installer-First 的答案是：动手之前，先为该游戏做一个安装器。**

- 每一次写入都有清单（manifest）和白名单，不碰游戏本体；
- 每个被覆盖的文件都有 SHA256 账本和备份，卸载时逐个校验、原样还原；
- 先只读摸底，游戏有反作弊/强联机校验/无法还原的可能，就**不动手**；
- 安装器要能分享、能长期维护，换游戏时套同一套规范和界面。

## 两件事

### 1. 散播理念（现在就在做）

- [docs/MANIFESTO.md](docs/MANIFESTO.md)（[English](docs/MANIFESTO.en.md)）：为什么是「安装器先行」，以及它的边界（不做什么）。
- [docs/COMPARISON.md](docs/COMPARISON.md)：和 Mod Organizer 2、BestaFera、Gloss Mod Manager、r2modman 等项目的对照与致谢。
- 一份可直接装进 AI Agent 的 Skill：[skills/game-mod-installer-builder](skills/game-mod-installer-builder/SKILL.md)，保证每次「给某游戏做 Mod / 修改器 / 汉化 / 私服补丁」都走同一套安全流程。

### 2. 规范化界面，逐步汇成一个管理平台（路线图）

- [docs/UI_STANDARD.md](docs/UI_STANDARD.md)：安装器界面规范 v0.1（环境区 / 包列表 / 动作按钮 / 详情 / 状态 / 文案与错误提示）。
- [docs/PLATFORM_DESIGN.md](docs/PLATFORM_DESIGN.md)：主流 Mod 管理器功能横评 + Installer-First Hub（「管理器的管理器」）设计：平台 → 专属安装器 → 游戏，以及一键安全卸载与基线比对。
- [docs/PLATFORM_ROADMAP.md](docs/PLATFORM_ROADMAP.md)：从「每个游戏一个安装器」到「一个平台管理所有游戏安装器」的分阶段计划。
- [schema/manifest.schema.json](schema/manifest.schema.json)：安装包清单 JSON Schema（schema 2）。
- [schema/game-profile.schema.json](schema/game-profile.schema.json)：游戏适配档案（GameProfile）JSON Schema。
- [templates/dotnet-winforms](templates/dotnet-winforms/README.md)：**通用 WinForms 安装器模板**（.NET 10）：改一个 `game.profile.json` 就能生成专属安装器，自带 31 项沙盒测试与一键构建脚本。

## 当前阶段已有内容

```
.
├─ README.md
├─ LICENSE
├─ docs/
│  ├─ MANIFESTO.md / MANIFESTO.en.md
│  ├─ COMPARISON.md
│  ├─ UI_STANDARD.md
│  ├─ PLATFORM_DESIGN.md
│  ├─ PLATFORM_ROADMAP.md
│  └─ MANIFEST_SPEC.md
├─ schema/
│  ├─ manifest.schema.json
│  └─ game-profile.schema.json
├─ skills/
│  └─ game-mod-installer-builder/     可直接安装的 AI Skill（含打包校验脚本）
├─ templates/
│  └─ dotnet-winforms/                通用安装器模板（C# WinForms + 31 项沙盒测试）
├─ examples/
│  └─ sample-mod/                     最小示例安装包源文件
└─ .github/ISSUE_TEMPLATE/            想法 / 游戏适配 / 规范问题模板
```

> 说明：v0.2 通用模板已可用（`templates/dotnet-winforms/`）；平台壳（Hub）设计与统一 CLI 契约见 [docs/PLATFORM_DESIGN.md](docs/PLATFORM_DESIGN.md)。

## 快速上手

1. 读 [docs/MANIFESTO.md](docs/MANIFESTO.md) 了解规则：白名单、账本、备份、哈希卸载、不支持就拒绝。
2. 按 [docs/MANIFEST_SPEC.md](docs/MANIFEST_SPEC.md) 准备你的 Mod 目录（`manifest.json` + `payload/`）。
3. 用 Skill 自带脚本校验并打包：

```powershell
pwsh skills/game-mod-installer-builder/scripts/pack-mod.ps1 `
  -SourceDir examples/sample-mod -OutDir out `
  -AllowedDirs 'BepInEx/','dotnet/' `
  -AllowedFiles 'winhttp.dll','doorstop_config.ini','.doorstop_version','changelog.txt'
```

4. 让 AI Agent 使用 Skill 为新游戏生成专属安装器与安装包：
   > “我要给《某游戏》做 Mod，先按 installer-first 的流程做只读摸底和安装器方案。”

## 五条硬规则

1. **先只读摸底，再方案，用户确认后才写入。**
2. **凡是写入，必先有账本**：SHA256 基线 + 游戏目录外的备份。
3. **白名单写入**：游戏本体文件默认禁止覆盖；非改本体不可时走「覆盖模式」，逐文件声明并必须可还原。
4. **状态与备份不进游戏目录**：安装记录、备份、日志都放在安装器自己的数据目录。
5. **不可逆的改动不做**；游戏不支持时只给只读结论和整目录快照方案。

## 与同类项目的关系

我们不是要重造一个「XX 游戏专用 Mod 管理器」，而是给所有 Mod 化管理器补上缺失的那一层：**先有后路，再动手；并且用统一规范让 AI Agent 每次都能自动做到。**

详见 [docs/COMPARISON.md](docs/COMPARISON.md)。

## English summary

**Installer-First** is a safety-first practice, spec and AI skill for game modding:

- Do not modify a game until a dedicated installer exists that can cleanly uninstall and restore every change.
- Every write is declared in a `manifest.json` (schema 2), restricted to a whitelist, backed up outside the game folder, and verified by SHA-256 on uninstall.
- If a game cannot support safe rollback (kernel anti-cheat, mandatory online integrity checks, unrecoverable edits), do not modify it.
- The long-term goal is a unified manager for per-game installers with a consistent UI and package format.

Start with [docs/MANIFESTO.md](docs/MANIFESTO.md) (Chinese) and the skill at [skills/game-mod-installer-builder/SKILL.md](skills/game-mod-installer-builder/SKILL.md).

## 许可

代码与文档采用 [MIT License](LICENSE)。文中提及的第三方项目保留其各自许可。
