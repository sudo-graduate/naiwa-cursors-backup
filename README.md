# 奶蛙指针：原套装与应用扩展

在 200% 显示缩放下使用约 72 × 72 px 的光标。保留原有 17 种 Windows 系统指针，并新增 **21 种**应用扩展指针图案（共 **38 种**），覆盖 Windows、Microsoft Office（Word / PowerPoint / Excel / Outlook）、微信（Weixin / WeChat / WeChatAppEx）与 Chrome / Edge 浏览器。

完整「软件原指针 → 奶蛙指针」对照表请见 **[CURSOR_MAPPINGS.md](./CURSOR_MAPPINGS.md)**（结构化清单见 `comparisons/app-cursor-mappings.json`）。

- `cursors/`：原有 17 个 Windows 系统指针及七档分辨率（32、48、64、72、96、128、256 px）。
- `artwork/`：原有 17 种图案的早期 1024 px 归一母版、清单和处理脚本；最终安装效果以 `cursors/` 为准。
- `keeper/`：原有指针大小与「个人选择」恢复程序。
- `extension/cursors/`：新增的 21 个 Windows `.cur` 指针，均含七档分辨率。
- `extension/generated/` 和 `extension/masters/`：透明原图与按统一视觉面积整理的 1024 px 母版。`asset-manifest.json` 记录每个图案的提示词摘要、缩放比例、72 px 面积和点击落点。
- `extension/source/`：应用扩展程序源码及第三方许可；`extension/bin/` 包含对应的 Windows x64 程序。
- `extra-cursor-preview.png` 和 `creative-poses.png`：21 个新增图案预览。
- `visual-size-preview.png` 和 `visual-size-adjustments.png`：全部 38 种图案的 72 px 同倍率视觉大小检查；`extension/visual-size-review.json` 保存尺寸、点击落点和校验值。
- `comparisons/`：Windows、浏览器、Office（`oart.dll`）、Word（`wwlib.dll`）与微信（Qt 6）原指针与奶蛙图案的对照图，以及完整映射清单。
- `CURSOR_MAPPINGS.md`：按软件分类的完整指针替换记录。

21 个扩展图案均以原有「正常选择」指针为基准统一视觉面积（72 px 可见不透明面积严格落在 1159～1160 px²）；忙碌与后台运行保留此前特意放大的效果。

应用扩展只在当前用户选用 `NaiwaCursors` 方案时生效，针对 Microsoft Office（`WINWORD.EXE`、`POWERPNT.EXE`、`EXCEL.EXE`、`OUTLOOK.EXE`）、微信（`Weixin.exe`、`WeChat.exe`、`WeChatAppEx.exe`）与浏览器（`chrome.exe`、`msedge.exe`）中已识别的 64 位指针工作。软件更新后资源可能变化，其他程序自绘或尚未识别的指针、游戏自己的指针仍由程序控制。

## 在 Windows x64 电脑上安装 / 恢复

完整下载或克隆本仓库，在此目录打开 PowerShell，运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\Restore-NaiwaCursors.ps1
```

命令会校验并恢复 17 个系统指针方案，安装 21 个应用扩展指针，并为当前用户建立两个登录任务。先预览恢复可加 `-WhatIf` 参数。

若只需重新安装应用扩展，运行 `powershell -ExecutionPolicy Bypass -File .\Install-NaiwaExtras.ps1`。停用应用扩展可运行 `powershell -ExecutionPolicy Bypass -File .\Remove-NaiwaExtras.ps1`；原有 17 个 Windows 指针与其恢复任务保留。

如果需要从扩展母版重新导出 21 个 `.cur`，可在安装 Python、Pillow 和 NumPy 后运行 `python extension/source/RebuildExtraCursors.py --verify` 校验，或用 `--output <新目录>` 导出。正常安装和恢复不需要 Python。

原套装来自 [NaiwaCursors 原项目](https://github.com/WUCEYWE/naiwa-cursors)。应用扩展识别表使用的 MIT 许可见 `extension/source/THIRD_PARTY_NOTICES.md`。
