# 参与贡献

这个项目还在 v0.1，欢迎从以下方向参与：

1. **提出理念/规范问题**：用 Issue 模板「想法与讨论」或「规范或文档问题」。
2. **提交游戏适配记录**：按安装器先行流程做完只读摸底后，用「游戏适配记录」分享 A/B/C 判定和白名单。
3. **贡献模板或实现**：任何语言都可以，只要满足 `docs/MANIFEST_SPEC.md` 与 `docs/UI_STANDARD.md`。
4. **翻译**：README、MANIFESTO 的英文版本；其他语言欢迎。

## 提交前自检

- [ ] 没有暴露个人路径、账号、密钥、游戏盗版资源
- [ ] 改动涉及 manifest 字段时，同步更新 `schema/` 与 `docs/MANIFEST_SPEC.md`
- [ ] 改动涉及界面时，对照 `docs/UI_STANDARD.md` 检查按钮顺序和状态文案
- [ ] 安装包示例能通过 `skills/game-mod-installer-builder/scripts/pack-mod.ps1` 校验

## 安全底线

任何示例/模板/安装器都不应绕过白名单直接写游戏本体；涉及覆盖模式必须带备份与还原路径。