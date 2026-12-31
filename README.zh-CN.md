**简体中文** | **[English](README.md)**

# ContextMenuManager

![](Logo/Logo.png)

> 🖱️ 一个纯粹的 Windows 右键菜单管理程序

本项目基于 .NET 10（WPF，Fluent 风格界面）构建。

## 程序下载

* [GitHub Releases](https://github.com/xyz8848/ContextMenuManager/releases)
> 运行环境：Windows 10 / 11，需要安装对应架构的 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)

## 从源码构建

* 自包含发布：`dotnet publish ContextMenuManager.UI\ContextMenuManager.UI.csproj -c Release -r win-x64 --self-contained true`
* 源码构建：安装 .NET 10 SDK 后执行 `dotnet build ContextMenuManager.sln -c Release`

## 主要功能

* 启用或禁用文件、文件夹、新建、发送到、打开方式、自定义文件格式、IE 浏览器、WinX 等右键菜单项目
* 对上述场景的右键菜单项目进行修改名称、修改图标、导航注册表位置、导航文件位置、永久删除等操作
* 对上述场景的右键菜单自定义添加项目、自定义菜单命令
* Windows 11 菜单设置：可切换 Windows 11 新式右键菜单与经典右键菜单样式，并可启用或禁用新菜单中由应用注册的项目

## 兼容性能

* 适用于 Windows 10、11
* 适用于 64bit、32bit CPU 操作系统
* 适用于高分屏，最佳显示缩放比为 150%
* 支持国际化多语言显示

## 运行截图

![](Screenshot/Screenshot.zh-CN.png)

## 第三方资源

* 程序主图标来自 [EasyIcon](https://www.easyicon.net/1208132-mouse_icon.html)<br>![程序图标](ContextMenuManager/Properties/AppIcon.ico)
* [程序按钮图标](ContextMenuManager/Properties/Resources/Images) 主要来自 [阿里巴巴矢量图标资源库](https://www.iconfont.cn)<br>![](Screenshot/AppImage.png)
* 开源协议：GPL-3.0，详见 [LICENSE](LICENSE)

## 温馨提示

* 程序需要对大量注册表项和文件进行读写删改操作，这些行为比较敏感，可能会被 Windows Defender 等误报为病毒，如发生此情况请自行添加进白名单。
* 一些特殊菜单项可能会受到其他因素影响，导致不会直接显示在右键菜单中，但按照程序使用的通用规则在此程序中仍会显示为启用状态，这是正常现象。
* 每个右键管理程序禁用菜单的方法可能不同，建议不要同时使用多个右键菜单管理程序。大部分程序使用简单暴力的备份删除法，此程序尽可能使用系统提供的键值进行隐藏；通过其他程序禁用的菜单项目，请先使用对应程序还原，否则可能无法在此程序中看到它。
* 此程序不用于清理未卸载干净的程序，但可以帮助你定位菜单项相关的注册表和文件位置。如果你不熟悉相关操作，建议只使用启用/禁用功能。

## 问题反馈

欢迎在 [GitHub Issues](https://github.com/xyz8848/ContextMenuManager/issues) 提交 Bug 反馈和使用建议。

## 致谢

* 本项目最初由 [蓝点lilac](https://github.com/BluePointLilac) 创建并维护，原仓库：[BluePointLilac/ContextMenuManager](https://github.com/BluePointLilac/ContextMenuManager)。感谢原作者及所有贡献者。
* 本仓库在原项目基础上迁移至 .NET 10 并继续维护，继续遵循 [GPL-3.0](LICENSE) 开源协议，并保留原作者署名。
