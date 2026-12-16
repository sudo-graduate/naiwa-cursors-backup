# NaiwaCursors 私有备份

2026-12-16 从当前 Windows 账户导出的奶蛙指针设置。已直接读取 Windows 确认 17 种指针均在使用，当前会话实测光标画布为 72 × 72 px。

- `cursors/` 保存 17 个正在使用的 `.cur`，每个包含 32、48、64、72、96、128、256 px 七档。相比面积统一版，后台运行图案等比放大 18%，忙碌图案等比放大 10%。
- `settings.json` 保存 Windows 指针大小、各状态对应的文件和 SHA-256。当前电脑以 200% 显示缩放使用 72 px 图案。
- `keeper/` 保存正在使用的指针大小自动恢复程序及源码。任务随当前账户登录启动，在奶蛙方案启用时按系统默认光标尺寸的 1.125 倍恢复 17 种状态，并修复「个人选择」。其他显示缩放比例下的像素大小会相应变化。
- `cursor-comparison.png` 是 64 px 与 72 px 图案的同倍率对照图。

## 恢复

在 Windows x64 上完整解压或克隆此备份，在该目录的 PowerShell 中运行以下命令。这会校验光标和修复程序，再为当前账户恢复 `NaiwaCursors` 方案及尺寸恢复任务。

```powershell
.\Restore-NaiwaCursors.ps1
```

如需先校验文件和确认恢复目标，可运行 `.\Restore-NaiwaCursors.ps1 -WhatIf`。

光标图案来自 [NaiwaCursors 原项目](https://github.com/WUCEYWE/naiwa-cursors)。
