# 0.3 LAB 验证记录

本轮未达到远控首发条件。G0–G5 各有独立实验，均为 PARTIAL。G6 未启动。主分支未合并。所有方向的真实设备控制、显示延迟与 8 小时运行均未运行，见 capability_matrix.csv、latency.csv。未测值为 null。

## 本地与 CI 证据

|阶段|已观测|未完成或阻塞|
|---|---|---|
|P0|rerun.txt 复跑 131072 组合。固定版 libdatachannel 在 WSL 和 Ubuntu CI 构建，独立探针使用 libjuice。Windows 激活 3 个硬件 H.264 编码 MFT、0 个解码 MFT。|未证实硬编输出、硬解、Android MediaCodec 真机能力。无物理断 WAN、完整在线流量归因或发行依赖闭包。|
|P1|临时双向 TLS 1.3 回环解码合成 640×360 30 帧。未知证书被拒，错误角色、过期、重放、拒绝和发送前撤权均零视频字节。owner 测试 10000 轮，ASan/UBSan 见 sanitizers.txt。|尚无实际 LAN 配对、系统密钥管理、跨传输绑定、外部候选过滤、重连及在途撤权验证。实验信任边界见 docs/threat-model/LAB.md。|
|P2|Windows MFPlay 内置样片媒体时钟前进，见 playback.txt。Android Compose/JNI/MediaCodec 应用已构建。|无 WGC、MediaProjection、真实编解码传输和输入适配器。无 Android 真机或四向测试台。不能用媒体位置代替显示证据。|
|P3|steps.csv 为 750 个 500 ms 模拟窗口，按 2→5→20→5→2 Mbps 输入已知容量上限，固定列 1000 kbps。队列模拟取上一档超出容量的比例。|未在真实接收反馈上运行。无 pacer、跨流竞争、真实 NAT、路径迁移及重连证据。外部协助和中继为 BLOCKED_OPTIONAL，无供应方，未使用公共连接服务。|
|P4|Windows、WSL 本地文件各 10 例，含拒绝、中途撤销、提交前撤销、拥塞、超额、摘要不符、截断、超大块、正常和覆盖拒绝。|未集成到应用，无 SAF、音频、剪贴板、精细触控、多屏或并行负载证据。|
|P5|本机 EXE 未签名，APK debug v2 验签成功，arm64 单 ABI，zipalign -P 16 与 JNI LOAD 0x4000 通过。包体见 resources.csv。|正式签名、Android 4/16 KiB 运行、安装升级卸载、空闲 30 分钟、端到端延迟、基准对照和持续稳定性均未验收。|

## 连接实验

connections.csv 记录本机 WSL 独立 namespace。ci_connections.csv 记录 [74166a7 云端实验](https://github.com/chenyifan030206-png/clearlink/actions/runs/50430490115)。两组均为同进程实际 ICE/DTLS/SCTP 消息。每组 v4、v6、dual 各 30/30 送达，blocked 30/30 在 5 秒等待后返回 2。正例串行，负例并发 5。blocked 丢弃命名空间回环全部包，信令在内存完成。没有外部 STUN/TURN。物理链路与 overlay 均未知。进程时长不能代表 ICE、媒体延迟或授权至首帧。

本地 90 次送达中 27 次 host/host、63 次 host/prflx。云端同组 26 次 host/host、64 次 host/prflx。双栈本地 29 次 IPv6、1 次 IPv4，云端 30 次 IPv6。未把 prflx 重标为 host。另一次云端普通 runner 网络 30 次中 9 次 host/host、21 次 host/prflx。缺少双机和接口白名单验证，不能据此宣称严格 LAN 合格。

## 构建与依赖

[首次 CI](https://github.com/chenyifan030206-png/clearlink/actions/runs/50429186787) Linux 失败，原探针无候选诊断，上游注册未构建的测试。后续仅运行已构建的 ClearLink 目标，并将消息送达与候选类型分列。[应用构建](https://github.com/chenyifan030206-png/clearlink/actions/runs/50429990556) 暴露 MSBuild 大小写冲突，已分离内部目标名。[下一次构建](https://github.com/chenyifan030206-png/clearlink/actions/runs/50430259496) 受 Maven 429 影响。74166a7 的三项作业通过，分别上传 MSVC EXE 和调试 APK。云端包与本地包分开核对，详见 build_manifest.json。本地 APK 编译于 5428d3c，EXE 更新于 22b288b。WSL 初始完整递归拉取在 json 历史下载阶段停掉，改用相同主提交及实际编译所需四个固定子模块，云端使用递归拉取。

OSV 对 6 个上游提交及 90 个 Gradle 坐标的查询未返回匹配。查询可能缺少生态或提交覆盖，不能证明无漏洞。android.cdx.json 为 debugRuntimeClasspath 组件表，含元数据。android_runtime.csv 记录缓存制品摘要和 POM 声明，listenablefuture 1.0 待人工核实。未完成最终二进制映射、Windows 静态运行库通知、专利及分发审查。参考实现仅沿用 R0 记录，未导入 GPL/AGPL 项目源码。FFmpeg/x264 仅用于生成样片和实验，并未打包为应用库。
## 签名绑定追加实验

[a84928d CI](https://github.com/chenyifan030206-png/clearlink/actions/runs/50431058934) 的 Windows、Android、Ubuntu 作业全部成功。签名版同进程探针在调用 setRemoteDescription 之前验证两端临时 Ed25519 签名，强制篡改 SDP、错误密钥、错误角色、不同挑战、过期、重复提交全部拒绝，任一不符合即失败。签名输入与局限见 docs/threat-model/LAB.md。ci_binding.csv 为该版独立实验。IPv4、IPv6、双栈各 30 次送达，共 9 次 host/host、81 次 host/prflx。全丢包 30 次等待失败，返回 2。只传送探针消息，不含屏幕数据。没有将 TLS 合成视频计入 WebRTC 媒体。

修复播放前的历史云端构建物分别为 [MSVC x64](https://github.com/chenyifan030206-png/clearlink/actions/runs/50431058934/artifacts/17286376146) 和 [Android arm64](https://github.com/chenyifan030206-png/clearlink/actions/runs/50431058934/artifacts/17286341632)。Actions 产物受保留期与登录要求限制。

## 出站归因和播放器回归

[21dc9c9 CI](https://github.com/chenyifan030206-png/clearlink/actions/runs/50431691964) 在联网 Ubuntu runner 对签名探针做 30 轮同进程 strace，命令为 python3 docs/test/trace.py rtc/peer_probe。trace.jsonl 共 30 个成功退出，829 次可解析带地址发送均指向本机接口，120 次连接系统调用目标为未指定地址。只归类 connect、sendto、sendmsg、sendmmsg 携带的 IPv4/IPv6 地址，不含已连接套接字 write、内核后台流量及其他进程。WSL 重新拉取时网络中断，未在本机重复本轮追踪。不能推出整个应用无外发。

下载并核对 a84928d 两个云端 ZIP 的 GitHub SHA256 后，本机复验云 APK 签名和对齐，见 ci_apk.txt。旧 MSVC EXE 激活编码器 3 个、解码器 0 个，首次播放时钟没有前进，见 ci_playback.txt。随后两种旧包各重复 5 次，本地旧包 1 次无进度，见 repeat.txt。旧包仅供定位。

22b288b 改为等待 MFPlay 加载媒体项后再启动播放，并将检测阈值提高至 100 ms。windows_repeat.txt 为本地 MinGW EXE 连续 30 次结果。全部达到阈值。媒体位置单位为 100 ns，不能作为延迟使用。尚无画面外观、完整帧数或长时间运行证据。

[最终代码构建 e034ee5](https://github.com/chenyifan030206-png/clearlink/actions/runs/50432098680) 的 MSVC 产物下载后核对 GitHub ZIP 摘要，再在本机运行 30 次 --play-test，全部达到 100 ms 进度阈值，见 msvc_repeat.txt。解压后的 ClearLink.exe SHA256 为 3ef8dd7cdc662d9d2ed1936598f82b2ee7778b24b51a16d5f8c6528878b79170。本地压缩包仍采用独立 MinGW 构建，哈希见清单。
