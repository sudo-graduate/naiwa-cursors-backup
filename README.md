# 奶蛙指针：原套装与应用扩展备份

当前电脑在 200% 显示缩放下使用约 72 × 72 px 的光标。原有 17 种 Windows 指针保持原样，新增 18 种应用指针图案。

- `cursors/`：原有 17 个指针及七档分辨率。
- `artwork/`：原有 17 种图案的早期 1024px 归一母版、清单和处理脚本；最终安装效果以 `cursors/` 为准。
- `keeper/`：原有指针大小与「个人选择」恢复程序。
- `extension/cursors/`：新增的 18 个 Windows `.cur` 指针，每个包含 32、48、64、72、96、128、256 px 七档。
- `extension/generated/` 和 `extension/masters/`：使用内置图像生成工具得到的透明原图、按指针尺寸整理的母版。`asset-manifest.json` 记录每个图案的提示词摘要和点击落点。
- `extension/source/`：应用扩展程序源码及第三方许可；`extension/bin/` 包含对应的 Windows x64 程序。
- `extra-cursor-preview.png` 和 `creative-poses.png`：新增图案预览。
- `visual-size-preview.png` 和 `visual-size-adjustments.png`：35 种图案的同倍率检查与两处调整对照；`extension/visual-size-review.json` 保存尺寸、点击落点和校验值。
- `comparisons/`：Windows、浏览器和 Office 原指针与奶蛙图案的对照图（包括 Word 表格行高、列宽），以及对应的识别结果。

旋转图案是倒立推旋转箭头的奶蛙；抓取图案参考原套装的伸手姿势，将手握成拳头。18 个扩展图案以原有正常指针为参考统一视觉面积；握拳和向下箭头经过等比微调。忙碌与后台运行保留此前特意放大的效果。原有加载图案是静态 `.cur`。

应用扩展只在当前用户选用 `NaiwaCursors` 方案时生效，针对 Office（PowerPoint、Word、Excel、Outlook）和 Chrome、Edge 中已识别的 64 位指针工作。PowerPoint 的移动、旋转和 Chrome 的抓取、放大状态已在原电脑实际验证；Word 表格行高、列宽的专用指针通过资源级隔离测试，并映射到现有的奶蛙垂直、水平调整图案。在原电脑检测的 53 个 Office 绘图资源中，17 个资源编号可匹配奶蛙，另 36 个在当前规则下仍保持原样；Windows 旧式光盘箭头也未替换。软件更新后资源可能变化，其他程序自绘或尚未识别的指针、游戏自己的指针仍由程序控制。

## 在 Windows x64 电脑上恢复

完整下载或克隆这个备份，在此目录打开 PowerShell，运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\Restore-NaiwaCursors.ps1
```

命令会校验并恢复原有方案，安装应用扩展，并为当前用户建立两个登录任务。显示器缩放比例不同，光标的实际像素尺寸可能不同。先预览原方案的恢复可运行 `powershell -ExecutionPolicy Bypass -File .\Restore-NaiwaCursors.ps1 -WhatIf`，预览扩展安装可运行 `powershell -ExecutionPolicy Bypass -File .\Install-NaiwaExtras.ps1 -WhatIf`。

若只需重新安装应用扩展，运行 `powershell -ExecutionPolicy Bypass -File .\Install-NaiwaExtras.ps1`。停用应用扩展可运行 `powershell -ExecutionPolicy Bypass -File .\Remove-NaiwaExtras.ps1`；原有 17 个 Windows 指针与其恢复任务保留。

如果需要从扩展母版重新导出 18 个 `.cur`，可在安装 Python、Pillow 和 NumPy 后运行 `python extension/source/RebuildExtraCursors.py --verify` 校验，或用 `--output <新目录>` 导出。正常安装和恢复不需要 Python。

原套装来自 [NaiwaCursors 原项目](https://github.com/WUCEYWE/naiwa-cursors)。应用扩展识别表使用的 MIT 许可见 `extension/source/THIRD_PARTY_NOTICES.md`。
