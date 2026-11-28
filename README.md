# 便签 · StickyBoard

贴在屏幕上的 Windows 待办便签。无边框、可置顶、单文件、纯本地。

![截图](screenshot.png)

## 功能

- **单文件 exe**，27 KB，不需要安装任何运行时
- **悬浮窗口**：无边框圆角，可拖动、可四边缩放、透明度可调、可始终置顶
- **不随「显示桌面」消失**：注册为工具窗口，Win+D 和任务栏右下角都最小化不掉它
- **待办清单**：勾选后变灰划线，每次操作立即写盘
- **全局快捷键** `Ctrl + Alt + N` 显示 / 隐藏
- **托盘常驻**：关闭只是收进托盘，不退出进程
- **记住状态**：窗口位置、大小、透明度、置顶状态重启后恢复
- **数据是纯文本**：存在 `%APPDATA%\StickyBoard`，可手改、可备份
- **不联网**：没有网络请求，不收集数据，不监听端口

## 使用

下载 `StickyBoard.exe` 双击运行，首次出现在屏幕右侧。

| 操作 | 说明 |
|---|---|
| 拖动顶部空白处 | 移动窗口 |
| 拖动窗口四边 | 调整大小 |
| 底部输入框按回车 | 添加一条待办 |
| 点左边方框 | 勾选 / 取消 |
| 选中一行按 Delete | 删除这一行 |
| `Ctrl + Alt + N` | 全局显示 / 隐藏 |
| 点标题栏图钉 | 开关「始终置顶」 |
| 点齿轮 | 置顶 / 透明度 / 开机启动 / 数据文件夹 |
| 点 `—` 或 `✕` | 收进托盘 |
| 托盘右键 → 退出 | 真正退出 |

## 数据

```
%APPDATA%\StickyBoard\tasks.txt       一行一条，0<Tab>内容 / 1<Tab>内容
%APPDATA%\StickyBoard\settings.ini    窗口位置、大小、透明度、置顶
```

程序和数据分开存，exe 可以随便挪。

## 编译

不需要 Visual Studio 或 .NET SDK，用 Windows 自带的 .NET Framework 编译器：

```powershell
.\build.ps1
```

产物在 `dist\StickyBoard.exe`。手动编译：

```powershell
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe `
  /target:winexe /codepage:65001 /optimize+ `
  /out:dist\StickyBoard.exe /win32icon:app.ico StickyBoard.cs
```

`/codepage:65001` 不能省，源码是 UTF-8。

## 许可

[MIT](LICENSE)
