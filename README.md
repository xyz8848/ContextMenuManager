**[简体中文](README.zh-CN.md)** | **English**

# ContextMenuManager

![](Logo/Logo.png)

> 🖱️ A pure Windows right-click context menu manager

This project is built on .NET 10 (WPF, Fluent UI).

## Download

* [GitHub Releases](https://github.com/xyz8848/ContextMenuManager/releases)
> Requirements: Windows 10 / 11, with the matching [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) installed

## Build from source

* Self-contained publish: `dotnet publish ContextMenuManager.UI\ContextMenuManager.UI.csproj -c Release -r win-x64 --self-contained true`
* Build from source: with the .NET 10 SDK installed, run `dotnet build ContextMenuManager.sln -c Release`

## Key features

* Enable or disable context menu items for files, folders, "New", "Send to", "Open with", custom file types, Internet Explorer, Win+X, and more
* Rename context menu items, change their icons, jump to registry or file locations, permanently delete them, and more
* Add custom menu items and commands for the above scenarios
* Windows 11 menu settings: switch between the Windows 11 new context menu and the classic context menu, and enable or disable items registered by apps in the new menu

## Compatibility

* Windows 10, 11
* 32-bit and 64-bit operating systems
* High DPI support, optimal at 150% display scaling
* Localization support

## Screenshots

![](Screenshot/Screenshot.png)

## Third-party resources

* Main program icon from [EasyIcon](https://www.easyicon.net/1208132-mouse_icon.html)<br>![Program icon](ContextMenuManager/Properties/AppIcon.ico)
* [Program button icons](ContextMenuManager/Properties/Resources/Images) mainly from [Alibaba Iconfont](https://www.iconfont.cn)<br>![](Screenshot/AppImage.png)
* License: GPL-3.0, see [LICENSE](LICENSE)

## Notices

* This program performs read, write, and delete operations on a large number of registry entries and files. These operations are sensitive and may be falsely flagged as a virus by Windows Defender or similar software; if this happens, add the program to the whitelist yourself.
* Some special menu items may be affected by other factors and may not show up directly in the context menu, but they will still appear as enabled in this program according to the general rules it uses. This is normal.
* Different context menu managers may use different methods to disable menu items, so using multiple managers at the same time is not recommended. Most programs use a simple backup-and-delete method, while this program hides items using system-provided registry values whenever possible; for menu items disabled by other programs, restore them with the corresponding program first, otherwise they may not be visible in this program.
* This program is not intended to clean up leftovers from uninstalled programs, but it can help you locate the registry entries and files related to menu items. If you are not familiar with these operations, it is recommended to only use the enable/disable feature.

## Feedback

Bug reports and suggestions are welcome at [GitHub Issues](https://github.com/xyz8848/ContextMenuManager/issues).

## Credits

* This project was originally created and maintained by [蓝点lilac](https://github.com/BluePointLilac); original repository: [BluePointLilac/ContextMenuManager](https://github.com/BluePointLilac/ContextMenuManager). Thanks to the original author and all contributors.
* This repository continues maintenance after migrating the project to .NET 10, follows the [GPL-3.0](LICENSE) license, and preserves the original author's attribution.
