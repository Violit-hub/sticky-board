# 便签 · StickyBoard

贴在屏幕上的 Windows 待办便签。无边框、可置顶、单文件、纯本地。

![截图](screenshot.png)

## 特性

- **单文件 exe**，约 27 KB，不打包运行时，也不需要 .NET SDK
- **无边框圆角窗口**：拖动移动、拖四边缩放、透明度可调、可始终置顶
- **待办清单**：勾选后变灰划线，每次操作立即写盘，断电不丢
- **全局快捷键** `Ctrl + Alt + N` 显示 / 隐藏
- **托盘常驻**：关闭只是收进托盘，不退出进程
- **记住状态**：窗口位置、大小、透明度、置顶状态重启后原样恢复
- **数据是纯文本**：存在 `%APPDATA%\StickyBoard`，可以手改、备份、迁移
- **不联网**：没有网络请求，不收集数据，不监听端口

## 下载

到 [Releases](../../releases) 下载最新的 `StickyBoard-*-win-x64.zip`，解压后双击 `StickyBoard.exe`。

系统要求：Windows 10 / 11，自带 .NET Framework 4.8。

## 使用

| 操作 | 说明 |
|---|---|
| 拖动顶部空白处 | 移动窗口 |
| 拖动窗口四边 | 调整大小 |
| 底部输入框按回车 | 添加一条待办 |
| 点左边方框 / 按空格 | 勾选或取消（也可以双击整行） |
| 选中一行按 Delete | 删除这一行 |
| `Ctrl + Alt + N` | 全局显示 / 隐藏 |
| 点击标题栏图钉 | 开关「始终置顶」 |
| 点击齿轮 | 设置菜单（置顶、透明度、开机启动、数据文件夹） |
| 点击 `—` / `✕` | 收进托盘（不退出） |
| 双击托盘图标 | 显示 / 隐藏 |
| 托盘右键 → 退出 | 真正退出 |

## 数据

```
%APPDATA%\StickyBoard\tasks.txt       一行一条，0<Tab>内容 / 1<Tab>内容
%APPDATA%\StickyBoard\settings.ini    窗口位置、大小、透明度、置顶
```

程序和数据分开存，exe 可以随便挪。托盘菜单 →「打开数据文件夹」可以直接跳转。

## 自行编译

不依赖 Visual Studio 或 .NET SDK，直接用 Windows 自带的 .NET Framework 编译器：

```powershell
.\build.ps1
```

产物在 `dist\StickyBoard.exe`。

手动编译等价于：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe `
  /target:winexe /codepage:65001 /optimize+ `
  /out:dist\StickyBoard.exe /win32icon:app.ico StickyBoard.cs
```

`/codepage:65001` 不能省，源码是 UTF-8，否则中文字符串会乱码。

## 实现说明

全部代码在 `StickyBoard.cs` 一个文件里，只用了 `System.Windows.Forms`：

- 窗口圆角用 `Region` + `GraphicsPath` 裁剪，边框自绘
- 拖动靠 `WM_NCLBUTTONDOWN` + `HTCAPTION` 模拟标题栏
- 四边缩放靠 `WM_NCHITTEST` 返回 `HTLEFT` / `HTBOTTOMRIGHT` 等
- 列表是 `ListBox` + `OwnerDrawFixed`，复选框自己画，完成态加删除线
- 全局热键 `RegisterHotKey`，托盘 `NotifyIcon`
- 设置存 ini 风格纯文本，任务存 TSV

## 已知限制

- 没有单实例保护，重复双击会开多个窗口
- 不支持编辑已有条目（只能删了重加）
- 只有待办，没有日历 / 提醒 / 归档

## 许可

[MIT](LICENSE)
