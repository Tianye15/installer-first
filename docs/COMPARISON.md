# 与同类项目的对照与致谢

截至 2026-12-19 在 GitHub 上检索的结果。我们尊重并感谢这些先行者。

| 项目 | 定位 | 已有 | 与本项目的关系 |
|---|---|---|---|
| [BestaFera-ModManager](https://github.com/NegativoPai/BestaFera-ModManager) | Windows 游戏 safety-first Mod 管理器（Python，GPL-3.0-or-later，2026-12 新建） | 逐文件预览、备份、SHA-256 校验、可撤销；先写日志再原子复制、崩溃后下次启动回滚；恢复原文件只在哈希匹配时；按引擎声明可写目录，越界整包拒绝；查 zip 炸弹等 | **理念最接近的同路人**：把「安全第一」做进了导入/安装/回滚。差别：按引擎内置支持游戏，不是「任意游戏先出专属安装器 + AI Skill」 |
| [Mod Organizer 2](https://github.com/ModOrganizer2/modorganizer) | 老牌 PC 游戏 Mod 管理器（C++/Qt） | 虚拟文件系统、配置档、拖拽排序、冲突检测、隔离不脏游戏目录 | 借鉴「隔离/不直接污染游戏目录」与「排序冲突」思路；不直接整合 |
| [Wabbajack](https://github.com/wabbajack-tools/wabbajack) | 自动 Modlist 安装器（C#） | 可复现的整套 Mod 列表安装 | 可复现安装的思路；偏 Bethesda 系整套安装 |
| [Gloss Mod Manager](https://github.com/GlossMod/Gloss-Mod-Manager) | 中文综合 Mod 管理器（Electron/TS） | 安装卸载、Mod 排序、冲突处理、存档与游戏文件备份、自定义游戏、V2 带 AI/MCP/Skills | 可作为「统一管理平台」长期形态的参照或集成候选 |
| [r2modmanPlus](https://github.com/ebkr/r2modmanPlus) / [Gale](https://github.com/Kesomannen/gale) | Thunderstore 生态 Mod 管理器 | 依赖解析、配置档、更新 | 生态内体验标杆；绑定 Thunderstore |
| [Rai Pal](https://github.com/Raicuparta/rai-pal) | 通用多游戏 Mod 管理器（Rust/Tauri，GPL-3.0） | 自动发现 Steam/GOG/Epic 等游戏、识别引擎、provider 安装/卸载/更新、深链协议 | 「多游戏发现 + provider」架构参考 |
| [BannerlordSettlementPatcher](https://github.com/KesslerMan/BannerlordSettlementPatcher) | 单个 Mod 的补丁实现（C#） | 改文件前备份、游戏结束还原、崩溃重启还原、游戏更新后自动适应 | 证明单 Mod 也可贯彻「改前备份、结束还原」原则 |
| [RimSort](https://github.com/RimSort/RimSort) | RimWorld 排序管理器 | 依赖拓扑排序、加载顺序、冲突提示 | 排序算法参考 |

## 我们的差异点

1. **事前预防的通用规范**：先给游戏做「只读摸底 → 判定 A/B/C → 安装器 → 再动手」，而不是装 Mod 之后才管。
2. **做成 AI Skill**：流程不靠人自觉，AI Agent 每次动手前自动加载同一套检查清单与交付标准。
3. **覆盖没有 Mod 生态的游戏**：私服客户端、老客户端、单机汉化覆盖这类场景，现有管理器几乎不覆盖，我们要求「基线备份 + 覆盖白名单 + 还原」。
4. **统一的界面与清单标准**：不同游戏的安装器长相一致、包格式一致，才能被上层平台统一管理。

## 致谢

BestaFera 与 BannerlordSettlementPatcher 证明「哈希账本 + 可回滚」在真实游戏里可行；MO2 与 Gloss Mod Manager 展示了成熟管理器的交互与生态形态。本项目只借鉴设计思想，不复制代码；若未来引用任何第三方代码，将按原许可署名。