# ClearLink V0.3 技术研发执行规范（正式任务）
日期 2026-12-18。用户已授权在本仓库独立研发分支连续执行 P0–P5，直至交付，P6 仅为后续原生鸿蒙路线。当前 G0 PARTIAL，其他 Gate 未完成。V0.2 是历史方案；R0.md 是原始评审；V03.md 是 33 项修订及验收对照，文末“R0 已结束”属于历史文本。本执行文件具有优先级，V03 的具体安全/验证修订仍有效。不重复 R0，不擅自重新设计路线，不等待每个 Gate 的人工审批。遇到真实硬依赖阻塞时独立完成其余可验证工作，记明确阻塞，不绕过必要安全门槛。不合并 main、不上架、不购买服务器、不部署公共服务。
  
## 0. 产品边界
Windows 11 x64、Android 10+ arm64（API29+，发行目标 SDK 随官方要求锁定）；四向 Windows→Windows、Android→Windows、Windows→Android、Android→Android。第一目标是 Android→Windows；第二目标 Windows→Android。用户拥有/获许可的设备之间可视、显式同意的远控。局域网断 WAN 可用、无账号/无外部服务为默认。跨网络可达时提供直连，严格 NAT、双端无公网可达地址或 UDP 封锁可能失败。禁止隐蔽启动、静默投屏、无授权输入、任意命令执行、ADB/Root/Shizuku、权限绕过、远程摄像头、密钥上传。Windows 普通交互桌面；Android 单应用、Windows 单窗口在不能隔离输入时始终只读；整屏控制需单独本地同意、可见状态和急停。Android 无人值守不是首发目标。长期访问仅 Windows 已登录交互用户主动配置的后续可选项，默认关闭。

## 1. 固定架构和接口
C++20 核心 + C ABI、Windows Win32 原生界面（D3D11/MF/WGC，整屏 DXGI 合规回退）、Android Kotlin/Compose/JNI/NDK（MediaProjection/MediaCodec/SurfaceView，公开 AccessibilityService 限定用户同意能力）、libdatachannel/ICE/libjuice/SRTP/DTLS/SCTP、Opus 后续。生产 P0 首选 libdatachannel，冻结评审 commit d4c176b25052284f119263f095492410ed29d3d9 及其递归依赖；先验证其实际构建与漏洞，再评估稳定发布版的 ADR；iroh commit 395220b7901c9457534049d3f16dc75652155199 仅 P0 独立连接对照，不编入生产。遵守上游许可，GPL/AGPL 仅参考行为，不直接引入；若实测选型不成立，记录证据与必要修改，不自行起第二个完整协议栈。
目录保持现有 core、tests、tools、docs、reports；新增 core/include/clearlink、core/src/{session,identity,permission,discovery,signaling,transport,media,input,files,diagnostics}；platform/windows、platform/android（jni）；apps/windows、apps/android，third_party/manifest；docs/{adr,protocol,threat-model,build,test}。不存在的目录按阶段新增，不建空壳占位。现有 core/policy 是测试单所有者策略的原型，整合并升级为实际会话，不把测试夹具的信任布尔量直接暴露给网络。
统一 C ABI opaque context/session、结构 version/size、错误码、内存所有权、队列与 callback 结束栅栏。API 包括 create/destroy, discover, pair/confirm/revoke, open/accept/reject/close, capture/render attach（平台句柄由本地适配器拥有）, input, media, stats, cancel；所有副作用明确 session_id + epoch + capability，真实授权由本地 UI 和系统回调决定。线程模型：UI、本地授权/session owner、采集/编码、网络、解码/渲染；只允许会话 owner 串行改变权限，停机先取消授权再停止采集/输入/发送队列，驱动资源在所属线程释放，严防回调 UAF。

## 2. 连接、认证及数据合同
STRICT_DIRECT 默认，NSD/mDNS 本地短期标识与手动地址，按用户选定接口和本地目标验证，信令采用 TLS 与可信配对身份绑定，候选和媒体可达单列。无外部地址查询、STUN/TURN、遥测、端口映射与隐藏回退。许可的已知公网地址作为显式模式，记录防火墙范围和 IPv6 scope。MANUAL_P2P 完整候选收集后带外交换，已配对设备双方确认，分别记录人工耗时和实际 ICE 耗时；ASSISTED_P2P 仅定义适配器、可用自有隔离实验协调器验证，无已获授权的供应方记录 BLOCKED_OPTIONAL；OPTIONAL_RELAY 仅用户明确配置，libjuice 的 TURN/UDP 与 ICE-TCP 独立，不承诺 TURN/TCP、TURN/TLS 或双端 UDP 封闭可达。不硬编码别人的公共服务。Tailscale 等外部私网为用户独立配置的路由，不宣称下层物理直连。
连接状态 Idle→Discovering→Pair/Trust→Signaling→ICEChecking→TransportAuthenticated→PermissionPending→Active→Suspended/Reconnect→Closed；取消幂等、超时有界、重连新 epoch 重验证，网络迁移失败不静默扩权。记录 mode、IP family、实际 selected candidate pair（host/srflx/prflx/relay/unknown）、overlay/unknown、证据来源；严格区分观察与推断。仅信令成功不能标记媒体成功。
设备密钥采用系统安全存储（Windows CNG/DPAPI，Android Keystore），双端验证设备身份，首次现场扫码或核验真实指纹；临时 TLS/DTLS 证书指纹、双方角色、session_id、nonce、expiry、版本、SDP 与候选顺序都绑定到已信任身份；外部信令如获准使用成熟标准库（签名与接收加密键用途分离），不可自造密码算法或禁用证书校验。每次本次授权才开始采集/输入，每次新投屏系统授权按 OS 要求。撤权区分控制暂停、停止观看、断开；停止后不再调度新的媒体/副作用，已在途数据如实记录。候选验证在触发连接前，限定已选择网络与目标、大小/数目/时间/并发上限。拒绝未经认证/重放/旧代/越权/不规范消息。
可靠控制通道包含版本化 Capability、Consent、InputDown/Up、Cancel、Geometry、MediaConfig、Heartbeat、Close 等；不可靠移动通道有 seq/epoch/watermark，过期丢弃，配按键状态与 watchdog，本地抢占时暂停。按实际系统支持能力报告 tap/scroll/text/navigation 等，受保护画面、UAC、锁屏禁止绕开。文件/剪贴板 P4 才实现，限额/用户选择/哈希/取消、禁止路径逃逸与自动执行。
  
## 3. 媒体、算法及性能
P2 H.264 SDR 8bit 4:2:0，按双方硬件支持的 profile/packetization mode；系统编码输出 Annex B/AVCC 统一并验证 CSD/SPS/PPS、IDR、stride/visible rect、色彩、旋转与 epoch。RTP/SRTP，独立音频与控制，初期 720p30、1080p60 实测配置，HEVC/AV1/ROI/HDR 延后。D3D11 同适配器及 Surface 优先避免 CPU readback，记真实 copy/回退。捕获和控制范围不变才允许回退；手机旋转和重配使用有效投屏 session；OS stop 即清理，禁止重复消费失效 token。实际编码降级不等于硬编通过。
采集队列 1–2 帧，过期帧编码前丢，解码后旧显示帧跳过，引用帧丢失等待/请求关键帧，不随意丢 P 帧。应用级接收反馈协议：每 500ms，session/epoch/序号/时间窗、接收字节、包序差、丢失、jitter、有效 RTT 来源、解码和渲染队列，发送端真实发送队列时间。每项缺失/过期记无效；不使用默认 RR jitter=0 伪装真实数据。保守 1Mbps 起步，测量上限和 pacer，总预算含控制/音频/RTX/文件；无反馈不升档，队列≥80ms 紧急 0.6 降档，连续两窗 loss>3%/excess RTT>25ms/queue>30ms 降 0.8，连续 10 个低拥塞有效窗升 1.08，上下限依 profile、吞吐与队列测量。阈值实验初值，先与固定码率基线作同条件对照。文件在拥塞时暂停，不把 SCTP 独立通道等同硬 QoS。NACK 仅在截止时间足够时使用；参考损坏触发 PLI/IDR，报告冻结恢复时延；分层内存限额与包长预算明确含 RTP/SRTP/UDP/IP 等开销。不以 RTT 代替显示端延迟。
  
## 4. 产品界面与功能验收
主页：我的设备、附近设备、添加设备、连接记录；设备卡显示实际在线路径或未知，连接后被控端显示对端名称和权限、暂停/退出。首配扫码或指纹核验。控制端远程视图，手机横屏全屏、竖屏精确触控板、右键与滚轮、快捷键、缩放、重新连接。桌面采用轻量清晰原生布局，不照搬第三方 UI，不增加假入口。设置含画质档位、网络模式说明、对应的实际连接状态、隐私与可信设备。诊断导出脱敏，用户主动选择；不收集屏幕内容或密钥。P4 音频、指定文件互传、剪贴板、显示器切换逐项实现和授权，不能支持时禁用并说明原因。P5 签名及安装卸载，测试签名适度明确，无合法签名不宣称正式发行。无实际外部服务不阻止 LAN 交付。

## 5. 执行顺序、验收门槛和可并行工作
工作分支从本规划提交派生 feature/clearlink-v0.3-implementation，若已存在则保留现有进展，创建独立 Draft PR。不合并。默认可并行的工作流由执行代理统筹，不需等待每个阶段批准；依赖接口先冻结，安全门槛前只能在本地授权范围内做独立实验。主执行者统一集成并审查。不要批量创建重复任务或用模拟报告冒充实际数据。
- P0/G0：保留并复跑 tools/check.sh，核对 33 项 R0；配置 Linux/Windows CI、Android CMake/NDK；固定编译依赖、许可证、SBOM、源与二进制一致性；实测 libdatachannel peer_probe / host candidate、strict 在线/断 WAN 出站归因、双栈、UDP 封闭负例，iroh 仅必要对照；验证 MF 与 MediaCodec 的最小实际能力。GitHub Actions 按工作分支 PR 或 push 设置触发，不靠 workflow_dispatch 作为唯一入口；需要 runner、工具链或签名时记录实际阻塞。必要依赖未证实不得将 G0 标 PASS。允许先做相互独立的本机模块。
- P1/G1：真实双端 LAN 配对、互验身份、会话与 DTLS 绑定、显式权限、有界传输、合成媒体；安全测试含拒绝、重放、撤权中途、重连、过期、错误身份/角色和候选拒绝。验证无权限产生零新的屏幕/输入数据。独立软构建只属于 LAB。
- P2/G2：Windows host/controller、Android controller/host，公开 OS API 和真正硬解渲染，四方向逐项采集范围/输入能力/权限矩阵。2/4 仅 PARTIAL，模拟器不得标真机。Android 14+ 每次新会话同意、SDK 权限与 FGS，Windows UIPI/安全桌面限制。
- P3/G3：实际候选与网络变化重连，路径清晰可辨；测试 NAT、UDP 封闭、网络切换和容量阶跃；可选外服无供应方标 BLOCKED_OPTIONAL；按真实反馈优化视频、输入公平性。不得让可选跨网阻止严格 LAN。
- P4/G4：音频、文本剪贴板、文件、精细触控、多屏切换，逐权限验证、撤销和负载并行测试。文件只指定路径/SAF，资源预算及原子落盘、无自动执行。
- P5/G5：原生 UI、包瘦身、安装、升级、卸载、签名/SBOM、安全扫描、8h 持续运行与异常恢复。未达到 4 向可用不得称全面首发；实机未覆盖列 NOT RUN，交可用测试包和实测指南而非假 PASS；严重授权/加密问题未解决时不发布可远控安装包。
- P6/G6 后续：公开 HarmonyOS API 与签名和系统权限单独核查，不复刻 Android 隐藏能力，不以卓易通结果替代原生鸿蒙。本轮不启动。

## 6. 测试、统计和交付
固定硬件、网络、刷新率、编码器、画质/内容/版本；P0 连接每拓扑 ≥30 次，P2/P3 端到端每场景 3 轮每轮建议 ≥100 事件，光学 ≥240fps 或同一硬件时基；报告 p50/p95/p99（尾部分布独立样本不足时仅描述）、不确定度、丢帧率、画质/文字可读性、真实包长和冻结恢复时间。不同设备时钟不同不得直接相减。初始筛选目标 Windows idle CPU≤1%、内存≤80 MB、安装包≤35 MB；Android idle PSS≤90 MB、单 ABI APK≤25 MB；LAN 1080p60 P50≤80ms、P95≤120ms，已配对授权到首帧≤3s；并行文件相对延迟增幅≤20ms；以上均非实测结果，不为达标删安全功能。基准 RustDesk 同 LAN/码率/能力、Sunshine+Moonlight 同条件、scrcpy 同模式独立比较、RDP 独立语义。测试矩阵按 V03.md 的 N/P/S/M/U 条款及旧规范 N01–N07、P01–P05、S01–S02、C01，冲突以本稿/V03 修订为准；逐 Gate 产出证据。
交付 reports/status.json、r0_findings.csv、source_and_license_lock.csv、build_manifest.json、connections.csv、latency.csv、resources.csv、security.csv、capability_matrix.csv、BLOCKERS.md；原始日志和测试输入保留，敏感内容脱敏。状态枚举 PASS/FAIL/PARTIAL/BLOCKED/NOT_RUN，证据类别 STATIC/UNIT/LOOPBACK/SIMULATOR/CI/REAL_DEVICE/REAL_NETWORK；未测项值 null，禁止编数字。CI 真实 run URL 与提交 SHA，测试包版本、签名类型、SHA256、操作指南、复现脚本。可交付 Windows EXE/安装包、Android arm64 APK（签名测试版或说明实际阻塞），不上传测试私钥、token、真实 IP、用户数据。成功后发独立 Draft PR，给简明总结和剩余事项。不因缺真机停止全部云端验证，不自行开始下一轮功能扩张。

## 7. 基线证据（当前）
现有源码来自已交付 V0.3 P0 实验包，SHA256SUMS 记录原文件；131072 组权限矩阵、TLS 回环、合成 H.264 30 帧解码日志见 reports/linux.txt。该日志非 WebRTC、非 Windows/Android 实测、非生产信任链；peer_probe/CI 尚未实跑。R0 33 项修订不代表 33 项已测试通过。将真实研发进度推动至可测的完成状态。
