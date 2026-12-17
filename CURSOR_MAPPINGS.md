# 奶蛙指针软件映射全表

本文档记录本项目中**每一个软件的哪一个指针**被替换为了**哪一个奶蛙指针文件**，以及识别方式与视觉大小统一说明。结构化数据见 `comparisons/app-cursor-mappings.json`。

## 视觉大小一致性原则（按奶蛙主体综合维度）

- 全部 38 个光标（17 系统 + 21 扩展）均含 7 档分辨率（`32 / 48 / 64 / 72 / 96 / 128 / 256 px`），在 200% 缩放下实测使用 `72 × 72 px` 帧。
- `working_in_background.cur`（后台运行）与 `busy.cur`（忙碌）蓝圈内部的白色背景与底部灰影已彻底抠为透明。
- 视觉大小统一不再按「整个光标总像素数」，而是按**每个光标中奶蛙主体的综合维度**（60% 奶蛙主体凸包等效直径 + 40% 主体包围盒几何均值）等比归一至目标 **`40.0 px`**（35 个不受画布满高限制的光标严格落在 **`39.80 ～ 40.14 px`**；垂直调整、候选选择、显示页面空白 3 个纵向长箭头贴合 70 px 画布满高以防裁切，详细逐项数据见 `extension/visual-size-review.json` 与 `visual-size-preview.png`）。

## 生效范围（已挂钩的 64 位进程）

- **Microsoft Office**：`WINWORD.EXE`（Word）、`POWERPNT.EXE`（PowerPoint）、`EXCEL.EXE`（Excel）、`OUTLOOK.EXE`（Outlook）
- **微信**：`Weixin.exe`（微信 4.x Qt 6 主进程）、`WeChat.exe`、`WeChatAppEx.exe`（小程序与内置网页）
- **浏览器**：`chrome.exe`（Google Chrome）、`msedge.exe`（Microsoft Edge）

---

## 1. Windows 常用系统指针（17 种，全局生效）

| 系统角色 | 中文名称 | Win32 ID | 奶蛙指针文件 |
|---|---|---|---|
| `Arrow` | 正常选择 | `32512` | `cursors/normal_select.cur` |
| `Help` | 帮助选择 | `32651` | `cursors/help_select.cur` |
| `AppStarting` | 后台运行 | `32650` | `cursors/working_in_background.cur` |
| `Wait` | 忙碌 | `32514` | `cursors/busy.cur` |
| `Crosshair` | 精确选择 | `32515` | `cursors/precision_select.cur` |
| `IBeam` | 文本选择 | `32513` | `cursors/text_select.cur` |
| `NWPen` | 手写 | `32631` | `cursors/handwriting.cur` |
| `No` | 不可用 | `32648` | `cursors/unavailable.cur` |
| `SizeNS` | 垂直调整 | `32645` | `cursors/vertical_resize.cur` |
| `SizeWE` | 水平调整 | `32644` | `cursors/horizontal_resize.cur` |
| `SizeNWSE` | 对角调整 ↘ | `32642` | `cursors/diagonal_resize_nwse.cur` |
| `SizeNESW` | 对角调整 ↗ | `32643` | `cursors/diagonal_resize_nesw.cur` |
| `SizeAll` | 移动 | `32646` | `cursors/move.cur` |
| `UpArrow` | 候选选择 | `32516` | `cursors/alternate_select.cur` |
| `Hand` | 链接选择 | `32649` | `cursors/link_select.cur` |
| `Pin` | 位置选择 | `32671` | `cursors/location_select.cur` |
| `Person` | 个人选择 | `32672` | `cursors/person_select.cur` |

## 2. 微信（`Weixin.exe` / `WeChat.exe` / `WeChatAppEx.exe`）

微信 4.x 基于 Qt 6，主界面分割条、抓手、拖放光标由 Qt 6 内置 PNG 通过 `CreateIconIndirect` 创建；扩展通过 32 位颜色位图指纹（`GetColorBitmapFingerprint`）精确匹配 `32 / 48 / 64 px` 三档尺寸。小程序与内置浏览器（`WeChatAppEx.exe`）同时享受下方第 6 节的 Chromium 指针替换。

| Qt 光标状态 | Qt 内置资源（32 / 48 / 64 px） | 场景说明 | 替换为奶蛙指针 |
|---|---|---|---|
| `Qt::SplitVCursor` | `splitvcursor_32.png`, `splitvcursor_48.png`, `splitvcursor_64.png` | 聊天区上下分割调整 | `cursors/vertical_resize.cur` |
| `Qt::SplitHCursor` | `splithcursor_32.png`, `splithcursor_48.png`, `splithcursor_64.png` | 会话列表左右分割调整 | `cursors/horizontal_resize.cur` |
| `Qt::OpenHandCursor` | `openhandcursor_32.png`, `openhandcursor_48.png`, `openhandcursor_64.png` | 张手抓取 | `cursors/move.cur` |
| `Qt::ClosedHandCursor` | `closedhandcursor_32.png`, `closedhandcursor_48.png`, `closedhandcursor_64.png` | 握拳拖动 | `extension/cursors/grabbing.cur` |
| `Qt::DragCopyCursor` | `dragcopycursor_32.png`, `dragcopycursor_48.png`, `dragcopycursor_64.png` | 拖放复制 | `extension/cursors/copy.cur` |
| `Qt::DragLinkCursor` | `draglinkcursor_32.png`, `draglinkcursor_48.png`, `draglinkcursor_64.png` | 拖放创建快捷方式 | `extension/cursors/alias-link.cur` |
| `Qt::DragMoveCursor` | `dragmovecursor_32.png`, `dragmovecursor_48.png`, `dragmovecursor_64.png` | 拖放移动 | `extension/cursors/office-move.cur` |

## 3. Microsoft Word 专用指针（`wwlib.dll`，共 28 个资源 ID）

Word 许多表格、页间距、对象编辑指针独立存放在 `wwlib.dll` 中，扩展在 `WINWORD.EXE` 中按资源 ID + 像素指纹双重校验后替换为对应奶蛙指针：

| `wwlib.dll` 资源 ID | 原指针场景 | 替换为奶蛙指针 | 72 px 点击落点 |
|---|---|---|---|
| `1010` | 表格选择列（实心下箭头） | `extension/cursors/column-select.cur` | `(30, 66)` |
| `1020` | 复制拖动 | `extension/cursors/copy.cur` | `(17, 14)` |
| `1030`, `1340`, `1427`, `1428` | 移动图片 / 浮动对象 | `extension/cursors/office-move.cur` | `(31, 30)` |
| `1140`, `1423` | 左侧选行 / 绘图选择箭头 | `cursors/normal_select.cur` | `(15, 15)` |
| `1150` | 表格行高调整 | `cursors/vertical_resize.cur` | `(36, 36)` |
| `1151` | 表格列宽调整 | `cursors/horizontal_resize.cur` | `(36, 36)` |
| `1190` | 链接手指 | `cursors/link_select.cur` | `(14, 21)` |
| `1200`, `1210`, `1220`, `1225`, `1380`, `1440` | 格式刷 | `extension/cursors/format-painter.cur` | `(18, 14)` |
| `1270` | 放大 | `extension/cursors/zoom-in.cur` | `(25, 19)` |
| `1310` | 缩小 | `extension/cursors/zoom-out.cur` | `(25, 20)` |
| `1370` | 竖排文字 | `extension/cursors/vertical-text.cur` | `(36, 48)` |
| `1424`, `1425`, `1426` | 旋转对象 | `extension/cursors/office-rotate.cur` | `(60, 22)` |
| `1449` | 橡皮擦 | `extension/cursors/eraser.cur` | `(23, 54)` |
| `1460` | 表格选择单元格（右上小黑箭头） | `extension/cursors/cell-select.cur` | `(62, 8)` |
| `1461` | 显示页面空白（页间距向外双箭头） | `extension/cursors/word-show-whitespace.cur` | `(27, 36)` |
| `1462` | 隐藏页面空白（页间距向内双箭头） | `extension/cursors/word-hide-whitespace.cur` | `(25, 36)` |
| `1464` | 张手抓取 | `cursors/move.cur` | `(36, 36)` |
| `1465` | 握拳抓取 | `extension/cursors/grabbing.cur` | `(23, 26)` |
| `1471` | 吸管 | `extension/cursors/eyedropper.cur` | `(16, 15)` |

## 4. Microsoft Office 通用绘图指针（`oart.dll`，共 17 个资源 ID）

适用于 PowerPoint、Word、Excel、Outlook 中的 Office 共享绘图与对象操作：

| `oart.dll` 资源 ID | 原指针场景 | 替换为奶蛙指针 |
|---|---|---|
| `2014` | 普通选择 | `cursors/normal_select.cur` |
| `2025` | 复制拖动 | `extension/cursors/copy.cur` |
| `2026` | 不可用 | `cursors/unavailable.cur` |
| `2027`, `2028`, `2029` | 格式刷 | `extension/cursors/format-painter.cur` |
| `2030`, `2031`, `2032` | 旋转对象 | `extension/cursors/office-rotate.cur` |
| `2041`, `2055` | 橡皮擦 | `extension/cursors/eraser.cur` |
| `2048`, `2049`, `2050` | 移动对象 | `extension/cursors/office-move.cur` |
| `2053` | 列宽调整 | `cursors/horizontal_resize.cur` |
| `2054` | 行高调整 | `cursors/vertical_resize.cur` |
| `2066` | 吸管 | `extension/cursors/eyedropper.cur` |

## 5. Windows 额外自动滚动指针（11 种，已挂钩程序中生效）

| Win32 ID | 原指针名称 | 替换为奶蛙指针 |
|---|---|---|
| `32652` | 上下滚动 | `cursors/vertical_resize.cur` |
| `32653` | 左右滚动 | `cursors/horizontal_resize.cur` |
| `32654` | 四向滚动 | `extension/cursors/office-move.cur` |
| `32655` | 向上滚动 | `cursors/alternate_select.cur` |
| `32656` | 向下滚动 | `extension/cursors/column-select.cur` |
| `32657` | 向左滚动 | `extension/cursors/scroll-left.cur` |
| `32658` | 向右滚动 | `extension/cursors/row-select.cur` |
| `32659` | 向左上滚动 | `extension/cursors/scroll-northwest.cur` |
| `32660` | 向右上滚动 | `extension/cursors/scroll-northeast.cur` |
| `32661` | 向左下滚动 | `extension/cursors/scroll-southwest.cur` |
| `32662` | 向右下滚动 | `extension/cursors/scroll-southeast.cur` |

## 6. 浏览器与通用位图指纹指针（Chrome / Edge / WeChatAppEx 等）

| 识别角色 | 原指针场景 | 替换为奶蛙指针 | 适用程序 |
|---|---|---|---|
| `Grab` | 可以抓取（grab） | `cursors/move.cur` | Chrome / Edge / WeChatAppEx |
| `Grabbing` | 正在抓取（grabbing） | `extension/cursors/grabbing.cur` | Chrome / Edge / WeChatAppEx |
| `ZoomIn` | 放大（zoom-in） | `extension/cursors/zoom-in.cur` | Chrome / Edge / WeChatAppEx |
| `ZoomOut` | 缩小（zoom-out） | `extension/cursors/zoom-out.cur` | Chrome / Edge / WeChatAppEx |
| `Copy` | 复制拖动（copy） | `extension/cursors/copy.cur` | Chrome / Edge / WeChatAppEx |
| `Alias` | 创建快捷方式（alias） | `extension/cursors/alias-link.cur` | Chrome / Edge / WeChatAppEx |
| `Cell` | 单元格选择（cell） | `cursors/precision_select.cur` | Chrome / Edge / WeChatAppEx |
| `ColResize` | 列宽调整（col-resize） | `cursors/horizontal_resize.cur` | Chrome / Edge / WeChatAppEx |
| `RowResize` | 行高调整（row-resize） | `cursors/vertical_resize.cur` | Chrome / Edge / WeChatAppEx |
| `VerticalText` | 竖排文字（vertical-text） | `extension/cursors/vertical-text.cur` | Chrome / Edge / WeChatAppEx |
| `SelectionBar` | 左侧选行箭头 | `cursors/normal_select.cur` | Office / 常见应用 |
| `RowSelect` | 选择行（右箭头） | `extension/cursors/row-select.cur` | Office / 常见应用 |
| `ColSelect` | 选择列（下箭头） | `extension/cursors/column-select.cur` | Office / 常见应用 |

## 对照图索引

- `visual-size-preview.png`：全部 38 个奶蛙指针的 72 px 同倍率视觉大小总览
- `extra-cursor-preview.png`：21 个扩展奶蛙指针预览
- `comparisons/word-wechat-new-cursors.png`：微信 Qt 6 与 Word `wwlib.dll` 替换对照图
- `comparisons/office-original-vs-naiwa.png`：Office `oart.dll` 53 个绘图资源对照图
- `comparisons/windows-original-vs-naiwa.png`：Windows 系统指针与浏览器指针对照图
- `comparisons/word-table-resize.png`：Word 表格行高/列宽调整专项对照图
