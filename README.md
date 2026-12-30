**简体中文** | **[English](README-en.md)**
# ContextMenuManager
![](Logo/Logo.png)
------
> 🖱️ 一个纯粹的Windows右键菜单管理程序

## 程序下载
* [最新版本][Latest]<br>
  [GitHub Releases][GitHub Releases]<br>
  [Gitee Releases][Gitee Releases]<br>
* 下载说明：在Assets文件列表里面下载zip（建议）或者直接下载exe
* 运行环境：项目已重构为 .NET 10（Windows Forms），需要 Windows 10 / 11，并安装对应架构的 [.NET 10 Desktop Runtime][.NET Desktop Runtime]<br>
  也可以自行发布为自包含程序：`dotnet publish ContextMenuManager\ContextMenuManager.csproj -c Release -r win-x64 --self-contained true`
* 源码构建：安装 .NET 10 SDK 后执行 `dotnet build ContextMenuManager.sln -c Release`

## 主要功能
* 启用或禁用文件、文件夹、新建、发送到、打开方式、自定义文件格式、IE浏览器、WinX等右键菜单项目
* 对上述场景右键菜单项目进行修改名称、修改图标、导航注册表位置、导航文件位置、永久删除等操作
* 对上述场景右键菜单自定义添加项目，自定义菜单命令
* 支持 Windows 11 菜单设置：可切换 Windows 11 新式右键菜单与经典样式右键菜单，并可启用/禁用新菜单中由应用注册的项目

## 兼容性能
* 适用于 Windows 10、11
* 适用于 64bit、32bit CPU 操作系统
* 适用于高分屏，最佳显示缩放比为150%
* 程序支持国际化多语言显示，欢迎为此程序制作语言字典

## 运行截图
![](Screenshot/Screenshot.png)

## 资源引用
* 程序主图标来自 [EasyIcon][EasyIcon]<br>
![][AppIcon]
* [程序按钮图标][AppImage] 主要来自于 [阿里巴巴矢量图标资源库][IconFont]<br>
![](Screenshot/AppImage.png)

## 温馨提示
* 程序需要对大量的注册表项和文件进行读写删改操作，这些行为比较敏感，<br>
可能会被 Windows Defender 等误报为病毒，如发生此情况请自行添加进白名单。

* 一些特殊菜单项可能会受到其他因素影响导致不会直接显示在右键菜单中，<br>但是按照程序使用的通用规则在此程序中仍会显示为启用，这是正常的现象。

* 每个右键管理程序禁用菜单方法可能不同，建议不要同时使用多个右键菜单管理程序，<br>
大部分程序使用简单暴力的备份删除法，此程序尽可能使用了系统提供的键值进行隐藏，<br>
通过其他程序禁用的菜单项目。请先使用对应程序还原，不然可能无法在此程序中看到它。

* 此程序不用于清理未卸载干净的程序，但是可以帮助你快速定位菜单项相关注册表位置和文件位置，<br>你可以根据相关内容进行你的操作。如果你是一个电脑小白，建议只使用启用\禁用功能。

## 联系作者
* 程序由我个人独立开发，当然也要感谢 [萌研社][PcMoe] 站长 @坑晨 平时的答疑解惑。<br>
能力有限，难免出现一些Bug，欢迎大家积极反馈Bug和提出优化建议。
* 个人B站：[蓝点lilac][Bilibili]（欢迎大家关注我！）
* 个人邮箱：1617859183@qq.com

## 捐赠作者
此程序完全免费，如果你觉得这个程序对你有所帮助，可以通过扫面下方二维码（微信、支付宝、QQ）<br>
进行捐赠，金额请随意，谢谢你的理解和支持！更加期待你为此项目点亮Star（这对我很重要！）<br>
[捐赠名单](Donate.md)<br>![][Donate]

## 项目收藏
[![Stargazers over time](https://starchart.cc/BluePointLilac/ContextMenuManager.svg)](https://starchart.cc/BluePointLilac/ContextMenuManager)

  [Latest]: https://github.com/BluePointLilac/ContextMenuManager/releases/latest
  [GitHub Releases]: https://github.com/BluePointLilac/ContextMenuManager/releases
  [Gitee Releases]: https://gitee.com/BluePointLilac/ContextMenuManager/releases
  [.NET Desktop Runtime]: https://dotnet.microsoft.com/download/dotnet/10.0
  [EasyIcon]: https://www.easyicon.net/1208132-mouse_icon.html
  [AppIcon]: ContextMenuManager/Properties/AppIcon.ico
  [AppImage]: ContextMenuManager/Properties/Resources/Images
  [IconFont]: https://www.iconfont.cn
  [PcMoe]: http://www.pcmoe.net
  [Bilibili]: https://space.bilibili.com/34492771
  [Donate]: ContextMenuManager/Properties/Resources/Images/Donate.png
