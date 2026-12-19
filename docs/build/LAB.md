# 安装、验证与移除 0.3 LAB

请在自己有权使用的设备上离线测试。包内只有 3 秒 1280×720、30 fps 合成图案。测试程序不需要屏幕录制、辅助功能、管理员或网络权限。若看到相关请求，请停止并核对包的来源。

## Windows x64

1. 在 PowerShell 执行 `Get-FileHash .\ClearLink.exe -Algorithm SHA256`，核对本地清单。MinGW 本地构建未签名。系统策略拒绝时请停止，不要关闭系统保护。
2. 在带 Media Foundation 的 Windows 11 普通桌面双击 EXE。点击 Play sample，确认出现运动图案。播放中点击 Stop 应结束本次播放。点击 Exit 退出。硬件计数为激活对象数，-1 表示枚举失败。
3. 自动检查用 `.\ClearLink.exe --probe | Out-Host` 和 `.\ClearLink.exe --play-test | Out-Host`。后者只测媒体位置前进。绿色或黑色画面、卡顿、停止后仍运动需另记为失败。
4. 便携版关闭后删除 EXE 即可移除。云端 MSVC 构建与本地包哈希不同，可能需要系统已安装 VC 运行库。

## Android

1. Android 10+ arm64 设备上核对 ClearLink-arm64.apk 的 SHA256，在系统文件管理器中打开 APK，按系统许可安装。应用包名 org.clearlink.lab。仅限调试签名测试。安装被策略拒绝时不绕过。
2. 启动「清联 LAB」，确认本机授权自检，通过后点「允许本次测试播放」。记录解码器名称和提交到 Surface 的帧数，完整样片为 90 帧。该计数不证明实际屏幕呈现。
3. 播放中点停止，另一次播放时切到后台。返回后应等待重新授权。分别记录横竖屏、黑屏、异常退出。到系统设置的应用列表卸载。CI 与本机 debug 证书可能不同，同包名不同证书不能覆盖安装，不能据此验证正式升级。

## 复现

Windows 应用源码取 22b288b，Android 应用取 5428d3c，最新实验探针用分支当前版本。Windows 下 Android 工程请复制到纯英文短路径，保持 apps、platform、tests、core、根 CMakeLists.txt 相对位置。

- Windows 本地包在 WSL Ubuntu 24.04 用 g++-mingw-w64-x86-64-posix 执行 `bash tools/windows.sh`。云端用 windows-2022、CMake 和 MSVC Release。资源内嵌，无需复制 MP4。
- Android 用 JDK 17、Gradle 8.11.1、AGP 8.9.2、Kotlin 2.1.21、SDK 36、Build Tools 35.0.0、NDK 28.2.13676358、CMake 3.22.1。设置 ANDROID_HOME，在根目录执行 `gradle -p apps/android assembleDebug`。缓存齐全可加 --offline。产物在 apps/android/build/outputs/apk/debug。验包命令见 .github/workflows/lab.yml。该 AGP 对 SDK 36 的支持警告被抑制，发行前须重新核定工具与目标 API。
- 依赖审阅用 `gradle -p apps/android dependencies --configuration debugRuntimeClasspath > runtime.txt`，然后 `python tools/inventory.py runtime.txt`。POM、AAR 和 JAR 来自本机 Gradle 默认缓存。OSV 查询用 `python tools/osv_scan.py`，仅向 OSV 提交公开依赖坐标和上游提交号。编译时间、工具版本和调试签名影响二进制哈希。
- 已提交合成输入。要重新生成可用 `bash tools/pattern.sh`，不同 FFmpeg/x264 版本可能生成不同字节。勿用私人录像替换。

## 独立实验

Linux 需 GCC、Python 3、Git、OpenSSL 3 开发包、带 libx264 的 FFmpeg、CMake 3.21+。执行以下命令。网络实验只在隔离的自有环境中运行。最后一条需要创建临时网络命名空间的权限、iproute2、util-linux 和 netem，探针在 nobody 身份下运行，工作目录与程序须可读可执行。

```sh
bash tools/check.sh
python3 tools/file_lab.py
cmake -S . -B build -DCL_RTC=ON
cmake --build build --parallel 4
ctest --test-dir build -R '^(policy|owner|steps|rtc)$' --output-on-failure
sudo bash tools/lab_network.sh "$PWD/build/peer_probe"
```

上游 libsrtp 注册了未随默认构建生成的测试，以上命令仅测 ClearLink 目标。RTC 实验只在进程内交换自行生成的 SDP，不接受用户地址。网络脚本输出进程耗时，含启动与关闭，不应用于评估首帧。负例将命名空间回环设备上的包全部丢弃，未覆盖仅阻断 UDP 而 TCP 信令仍通的场景。
