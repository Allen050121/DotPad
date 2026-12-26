# DotPad · 点阵数位板

把支持主动笔的 Android 平板用作 Windows USB 数位板。看电脑屏幕，在平板上画。平板只显示全屏黑底白点，不传输电脑画面。

## 功能

- USB 直读笔尖坐标、落笔、抬笔和压力，悬停时显示黑白定位环。
- Android 应用失去焦点后停止向电脑发送笔输入。从左边缘或右边缘向内滑动，顶部滑入「再次滑动响应」提示，约 2 秒后淡出。提示消失前再次返回才退出。系统底部的主页手势由 Android 管理。
- Android 应用不申请联网或存储权限。Windows 端通过 ADB 转发本地套接字，接收前台状态和旋转方向。
- 数位屏串流属于独立软件 DisplayMaster，不是本仓库依赖。

## 适用范围

开发原型在 Pad2、Pencil 2、Android 15 和 Windows 上测试过。这里是移除本机路径和设备绑定后的源码版，使用独立包名和签名。已验证两端编译与开发设备的笔节点识别，未覆盖其他机型。

Android 11 及以上只是安装条件。还需要允许 ADB 读取独立的 Linux 手写笔事件节点，使用 64 位、24 字节 input_event 格式，支持 ABS_X、ABS_Y、ABS_PRESSURE、ABS_DISTANCE 和 BTN_TOUCH。默认坐标原点为 0，距离 1 表示悬停。1.2 版根据重力传感器自动旋转，Windows 端同步映射 0°、90°、180° 和 270° 到主屏。旋转时会结束当前笔画，请抬笔后再继续。安卓端和电脑端需配套更新。厂商限制传感器、旋转或节点读取时可能需要适配。

## 构建与运行

在 Windows 上安装 .NET 8 SDK、JDK 21、Android SDK Platform 36、Build Tools 35.0.0 和 Platform Tools。将 adb、java、javac、jar、keytool、dotnet 加入 PATH。构建脚本默认从当前用户的 LocalAppData 下的 Android SDK 目录读取工具。推荐 PowerShell 7。

1. 在平板启用 USB 调试，用数据线连接一台平板，只授权你信任的电脑。
2. 在项目根目录执行下列命令。首次安装需要在平板上确认。

~~~powershell
adb devices
.\android\build.ps1
adb install -r .\android\DotPad.apk
.\Start.ps1
~~~

3. 在电脑绘画软件中启用 Windows Ink。保持平板应用位于前台，笔尖靠近屏幕定位，然后下笔。
4. 平板连续返回两次退出。电脑端用 Ctrl+C 停止。再次使用只需连接平板并执行 Start.ps1。

构建时会生成本地签名密钥和由 Windows 用户凭据保护的密码文件。请妥善保管，更新 APK 需要相同的签名。不要把密钥提交到仓库。

## 排查

运行 adb shell getevent -pl 查看节点能力。如果找到多个符合条件的笔节点，可执行 .\Start.ps1 -Event eventN，将 eventN 替换为实际笔节点。节点没有读取权限时无法使用此直读模式。若横屏方向或坐标映射不符，先在空白画布验证，避免误点。

Windows 日志中的 down 只统计电脑收到事件后提交给 Windows 的处理时间，不包含笔硬件、USB 传输、绘画软件或屏幕显示耗时。
