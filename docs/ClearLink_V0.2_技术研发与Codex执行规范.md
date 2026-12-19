# ClearLink 清联：第二轮技术执行规范（评审稿）
日期：2026-12-18｜状态：REVIEW_ONLY｜版本：Architecture Draft 0.2
本文为规划与评审交付，不是实现、测试通过证明或发布授权。未经用户批准不得创建/修改 GitHub 仓库、开发应用、提交 PR 或部署服务。

## 0. 设计决议和用户审核项
- D1：Windows 11 x64 + Android（建议 minSdk 29，arm64-v8a，target SDK 以发行时官方要求为准）首发；Windows 10、x86、鸿蒙卓易通须另测，原生鸿蒙后续独立适配。
- D2：首发完整方向 Windows↔Windows、Android→Windows、Windows→Android、Android↔Android；移动被控端必须由本人同意屏幕共享和单独授权控制；Android 无人值守不承诺；Windows 首发仅解锁的交互式桌面，后期才做显式长期授权。
- D3：共享 C++20 core，C ABI，libdatachannel + libjuice + TLS backend + libSRTP + usrsctp；系统硬件编码，Opus；独立身份和权限模块。iroh 仅 Phase 0 对照、不在生产包中保留双栈。
- D4：严格直连为默认；用户可自主开启外部协商、外部现有私有网络或获授权中继。禁止自动使用未许可的公共服务器、硬编码免费服务或后台免费额度消耗。零成本指不另购服务器或订阅（端点电费、宽带、流量、签名或应用分发费用不在承诺内）；跨网络全可达与无协商/无中继无法同时保证。
- D5：建议保留未来闭源/开源选项，GPL/AGPL 上游只作独立实现参考，MPL/Apache/MIT 依赖遵守文件级/再分发义务。是否开源、分发、签名费用及外部服务提供方由用户另行批准。
- D6：正式包不含 ADB、Root、Shizuku、任意命令执行、隐藏控制、绕过权限、安全桌面控制或锁屏绕过。第一版不做虚拟驱动、120fps、HDR、远程摄像头/麦克风、远程开关机或公网自动唤醒。
- D7：先可行性、再网络、再媒体、再功能与 UI；不为测试数优化；每阶段经 gate 才可进入下一阶段。
- 评审需要选择：是否允许外部免费协商服务/可选第三方现有私网（推荐允许但默认关闭）；是否允许用户自有中继；是否接受 Android 每次授权、仅可支持的输入类型；应用是否整体开源。若选择严格零外部依赖，跨公网不保证成功。

## 1. 上游源码审计与迁移策略
证据等级 A：本轮实际读取指定 GitHub 文件的请求范围（首段或关键声明），取得 blob SHA。B：公开文档/网页源码。C：待固定提交、逐模块完整复核。附录提供 A 级文件、原始链接、SHA；这些 SHA 是文件 blob 而非代码库 commit。尚未完成整库 clone、完整逐行评审、构建或安全审计。后续必须锁定 commit、全部 submodule、真实许可证版本并记录构建工具版本。
| 项目 | 源码事实 | 迁移决议 | 禁止/风险 |
|---|---|---|---|
| RustDesk (AGPL-3.0) | rendezvous_mediator 管理候选、连接事件及有限协商资源；video_service 引用 GPU/RAM 编码及 DXGI 恢复结构；video_qos 注释说明先调整码率再帧率、确认连续拥塞后降级；rustdesk-server rendezvous 使用 UDP/TCP/WS | 独立实现会话机、反滥用、按测量反馈调画质 | 不导入源码、默认公共 hbbs/hbbr 或自行克隆其协议；服务器不是零依赖 |
| Moonlight common-c (GPL-3.0) | VideoStream 具备 RTP 等待窗、接收与解码线程；VideoDepacketizer 限制分片和帧长，丢失参考帧等待恢复 | 独立实现有界重组、按播放截止时间重传/请求 IDR | 不照搬 GameStream private 协议、固定缓冲值或 GPL 实现 |
| Moonlight Android | MediaCodecDecoderRenderer 维护 AVC/HEVC/AV1、CSD、刷新回调及分级 codec 恢复 | 仅参考硬解、资源生命周期、渲染节拍和恢复 | 不直接复制，需在 phase 0 复核客户端 LICENSE |
| Sunshine (GPL-3.0) | 旧 LizardByte 链接重定向到 SunshineStream；video.cpp 使用 NVENC/FFmpeg/编码器探测，display_base.cpp QueryInterface/ DuplicateOutput1 与捕获格式探测 | 系统 Media Foundation/D3D11 先行。正式支持的 NVENC/QSV/AMF 后端仅在实测必要时引入 | 不复制 GPL 代码、不直接带完整 FFmpeg 或非必要厂商 SDK；独立核查编解码分发/专利条件 |
| scrcpy (Apache-2.0) | SurfaceEncoder 使用 createInputSurface、能力对齐、错误与尺寸回退；develop.md 指明 shell 权限与独立 socket | 复用公开 MediaCodec 工程思路，保留许可证和 NOTICE（若采用代码） | 不复用 shell 屏幕权限、隐藏 API、ADB 常驻/网络调试；不能将 USB 延时当作 WAN 延时 |
| droidVNC-NG (GPL-2.0) | InputService 原始注释 GPL-2.0，维护每客户端手势与按键；MediaProjectionService 是前台服务，使用 ImageReader/VirtualDisplay | 自研更短 Surface→MediaCodec 链路，自研公开 AccessibilityService 手势与授权状态 | 不复制 GPL-2.0 代码，不使用 VNC 明文/暴露端口，不在受保护窗口推断或重建内容 |
| libdatachannel (MPL-2.0) | 配置 iceServers、端口、证书指纹校验；PeerConnection 选中候选查询、SDP 交换；Reliability 有序/无序及部分可靠；Channel 有 bufferedAmount 水位；streamer 示例 RTP/RTCP/NACK 及外部 WS 信令 | 主选，C ABI 包装；使用 SRTP 媒体和 SCTP 数据通道，禁用不使用的功能；自研权限/信令/拥塞和播放逻辑 | 不是全量浏览器 WebRTC；不能假定自动 GCC/TWCC、动态迁移、通道优先级、公网信令均已实现。按固定版本验证 |
| iroh (MIT/Apache-2.0) | Endpoint/Builder 基于设备密钥、QUIC、连接/数据报；RelayMode 分 Disabled/Default/Staging/Custom；N0 preset 默认外部 DNS 与 relay；Minimal 仅 crypto 配置 | Phase 0 作为连接与网络变化对照。配置明确关闭 relay、lookup、自动端口映射和网络探测才可用于 strict；实际以流量抓包验证 | 不假设 default relay 可无限免费使用；无内建完整 RTP/RTCP媒体链；Rust FFI、二进制和鸿蒙成本要测；不引入生产双网络栈 |
许可证登记：MPL 修改覆盖文件保留授权及相应源码供应；Apache/MIT 保留通知等；GPL/AGPL 组合与分发义务需要审核，不能靠动态链接或拆进程自动规避；GPL-2.0-only 与 GPL-3.0 不当然兼容。固定版本后生成 SBOM（SPDX/CycloneDX）、third_party_notices、源码提供计划、依赖漏洞报告。范围包括 libjuice、usrsctp、libSRTP、TLS、Opus、UI/二维码库、构建时下载物；许可证未决不分发；法律结论需专业核验。

## 2. 零付费连接：必须独立验收的四模式
| 模式/标签 | 信令如何交换 | 视频路径 | 外部依赖 |
|---|---|---|---|
| STRICT_DIRECT | 同网 NSD/mDNS 查找，用户选择设备；受信任端点的直接 TLS 信令；可跨网手输已知且可达地址 | host candidates、实际可达 IPv4/IPv6；无外部 STUN/TURN/地址目录 | 无，允许系统网络基础设施；不使用自动端口映射 |
| MANUAL_P2P（可选实验） | 双方在受控界面导出签名 offer/answer/candidates，经用户选定方式交换；短时有效 | ICE host/srflx，仅授权 STUN；成功走直连 | 可用 STUN（需获准）；用户选择的带外信道；不保证无人值守 |
| ASSISTED_P2P | 用户指定 HTTPS/WSS mailbox/自有可达协调设备，双端已配对后登记、投递端到端加密、签名信令，转发端不能授权控制 | ICE host/srflx，默认不包含 relay | 需要可达信令及通常 STUN；免费额度/政策不保证 |
| OPTIONAL_RELAY | 用户批准 TURN 或已有私有网络，例如用户自行使用 Tailscale personal，或自己的可达节点；不捆绑账号/第三方服务 | TURN relay/私网路由，应用侧仍验证身份+加密 | 可能有限额、电费、流量；用户必须有权限。默认关闭 |
注意：局域网 listener/TLS server 在设备本地，不是购买服务器；IPv6 全球单播地址并非意味着防火墙可入站，无公网可达端点时必须报告；STUN 仅提供映射发现，不传递 SDP，不替代信令；ICE 失败不能误报 P2P；TURN 搬运流量，与零付费服务器目标有条件冲突。无公共提供商或自家可达节点时，双方严格 NAT/UDP 被阻断可预期失败。
首版无需手动路由器端口映射；仅在用户许可时提示系统防火墙网络范围（默认 Private、局域网接口）；不修改任意路由器或自动 UPnP/NAT-PMP。公网模式单独允许 host listening，限制来源/速率，禁用开放管理。发现广播只公开短期随机标识、协议版本、设备类型、不公开凭据。Android NSD/组播权限跟随系统限制；无发现时用户手动输入局域地址。
外部信令的工程形态：接口定义先行，实验用独立 CLI/本地可达测试协调器，不假装已经存在免费生产服务。用户配置 URL、认证、使用限额、信令 TTL、地域；不默认使用 RustDesk 官方服务、iroh 默认 relay 或公开 STUN。生产选择必须有书面服务政策/个人用途适用性和停用策略；外部私有网络仅由用户独立安装，ClearLink 把其地址作为普通已知可达 IP，不承诺其延迟与直连；不进行公共扫描或利用不获准服务。

### 2.1 连接状态机与协商
Idle→Discovering→Pairing/TrustCheck→Signaling→ICEChecking→TransportAuthenticated→PermissionPending→Active→Suspended/Reconnect→Closed。每状态有 deadline 与 cancel token；只有本地已经授权状态可启动采集和控制，各类失败统一释放。发现不代表可访问。选择候选由 ICE 标准库完成：允许的本地直连和已授权 STUN 并行检查，使用标准 ICE nomination，不另造打洞或 NAT 分类算法；secure signaling 支持显式候选地址及双栈，IPv6 和 IPv4 的尝试采用有界并发，必要时交由 ICE 优先级处理。每次记录实际 selected pair 类别及 RTT，目的为测试而非公开具体 IP。
网络切换：ConnectivityManager callback/Windows network notifications → 暂停发送并释放按键 → 重新候选协商/新 peer connection → 复验身份、权限、epoch → 请求 IDR 恢复。libdatachannel 固定版本如果没有稳定的 ICE restart API，用重建，不宣称无缝迁移。旧 epoch 的数据不能驱动新会话。禁止跨用户/网络自动改变授权。重新连接仍受 OS 捕获授权约束。
连接超时初值：发现 3s（可继续显示附近设备），协商/ICE 10s，直连失败后仅已启用可选中继才试 10s；本地批准等待 60s；断线 2s 释放控制状态，重连 1/2/4/8s 有界退避，最长 30s 后用户决定。仅为初始参数，P0 调整。
诊断事件：NO_ROUTE、SIGNAL_UNREACHABLE、ICE_TIMEOUT、UDP_BLOCKED_SUSPECTED、AUTH_FAILED、CONSENT_DENIED、CAPTURE_REVOKED、CODEC_UNSUPPORTED、RELAY_NOT_ALLOWED。UDP_BLOCKED_SUSPECTED 不是确证。界面显示 DIRECT_LAN / DIRECT_IPV4 / DIRECT_IPV6 / DIRECT_P2P / RELAY / UNKNOWN，虚拟网络可注明 VIRTUAL_NETWORK，无法洞悉底层连接时 UNKNOWN，不冒充物理直连。

## 3. 软件分层和目录（建议）
```
clearlink/
  CMakeLists.txt; CMakePresets.json; dependency-lock.*
  core/
    include/clearlink/{types.h,api.h}
    src/{session,identity,permission,discovery,signaling,transport,media,input,files,diagnostics}/
    transport/{webrtc,iroh_spike}/     # spike 不进入发行
    protocol/{schema,codec,validation}/
  platform/
    windows/{capture_wgc,capture_dxgi,codec_mf,render_d3d11,input_win32,audio_wasapi,keystore,net}/
    android/{jni,capture,codec,render,input,keystore,net}/
    harmony/{README.md,capability-matrix.md} # 暂无伪实现
  apps/
    windows/{ui,controller,host,installer}/
    android/{app,corebridge}/
  tools/{pairing_cli,network_lab,signal_lab,bench,pcap_verify,report}/
  tests/{unit,integration,protocol_fuzz,network,platform,security,perf}/
  docs/{architecture,protocol,threat-model,adr,licenses,build,test,review}/
  third_party/{manifest,notices,patches}/
  .github/workflows/
```
单一 core，原生平台层持有系统资源；core 不直接包含 JNI/Win32/ArkTS 头。Capture、Encoder、Decoder、Renderer、InputAdapter 各接口可以用测试 mock，但不能冒充真实操作系统后端。Windows 仅显式启用接入时保留后台 tray；默认 app 退出即结束，host 不以系统权限运行；Android 仅连接期间运行合法 foreground service，不常驻后台轮询。

### 3.1 C ABI 和平台接口（概念规范，待评审非代码）
- cl_context_create(config, callbacks) / cl_context_destroy：所有句柄生命周期，错误码，调用线程约定。
- cl_set_network_policy(mode, endpoints, relay_policy) / cl_discover / cl_pair_begin / cl_pair_confirm / cl_pair_revoke。
- cl_session_open(peer_id, role, requested_caps) / cl_session_accept(session_id, granted_caps) / cl_session_reject / cl_session_close；session 状态回调串行化。
- cl_session_attach_capture(platform_handle) / cl_session_attach_render(target) / cl_submit_encoded_frame(frame) / cl_receive_frame(callback)。
- cl_send_input(event) / cl_send_clipboard(text, user_action) / cl_offer_file(fd_or_uri, bytes, name) / cl_accept_file / cl_cancel_file。
- cl_get_stats(session_id) / cl_set_quality(profile) / cl_cancel(operation_id)。
平台接口：ICapture.start(CaptureConfig, onFrame)/stop；IEncoder.configure/submit/setBitrate/requestKeyframe/flush；IDecoder.decode/reset；IRenderer.present；IInputAdapter.apply/releaseAll；IKeyProvider.generate/sign/delete；ITransport.connect/sendReliable/sendTransient/sendMedia/getStats/close；ISignaling.exchange/cancel；IPolicy.evaluate/revoke；IClock.monotonic。
Frame 结构：frame_id, epoch, pts_us, coded_width/height, visible_rect, rotation, pixel_format, color_primaries/range, keyframe, codec_id, opaque buffer handle + release callback。C ABI 无 STL、异常或平台对象跨边界，长度+版本、明确线程及所有权；JNI 只传必要数据/直接缓冲或 Surface 句柄，禁止 callback 线程同步等待 UI，阻塞媒体线程；close 幂等，队列有界。

### 3.2 协议
采用标准 SDP、RTP/SRTP、DTLS/SCTP；不要发明密码学传输。应用消息采用 schema 管理的有限二进制（建议 protobuf lite，P0 比大小及依赖决定），明确 major/minor、消息类型、session_id、epoch、sequence、payload_len；解析前限长，unknown major reject；新增 minor 可跳过未知非必要类型；认证与授权先于所有副作用。
控制可靠有序：Capability、Consent、InputDown/Up、KeyDown/Up、InputCancel、Geometry、MediaConfig、FileOffer/Accept/Cancel、ClipboardOffer/Accept、Heartbeat、Close。鼠标位置/触控移动使用独立低重传无序通道，绝对/相对坐标语义区分；重要边沿事件可靠，需携带拖拽/按钮状态及 sequence watermark，接收方忽略落后于按键边沿的移动，失联释放所有远端按键且不干扰本地真实按键。触控手势严格遵循系统回调反馈和取消行为；不能承诺所有游戏/键盘注入。
媒体使用 RTP video/audio tracks；协商 codec profile、packetization-mode、SSRC、payload type、FIR/PLI/NACK 能力、最大包；SPS/PPS 在协商后重新送出，变更 resolution/geometry 递增 epoch，旧输入坐标拒收。首版 H.264 SDR/8bit 4:2:0，Opus 48kHz，HEVC/AV1 仅真实双端硬件支持时启用。RTP 初始 MTU 目标 1200 bytes 全包预算，最终以库参数/路径 MTU 测试为准。
文件/剪贴板独立可靠通道：P1 文本、显式文件选择（Windows 文件对话框、Android SAF），max control 32KiB，clipboard 64KiB UTF-8，file chunk 16KiB（不超过协商 message cap），初始在途 256KiB；拒绝路径穿越、符号链接/reparse point 越界、覆盖未确认和执行文件，不自动打开；校验 SHA-256、大小、取消/断线清临时文件，续传需同一可信身份及内容哈希。名称和正文密文传输；默认不记录正文；系统剪贴板只用户交互时读写。大文件限速并基于 bufferedAmount 低水位继续，不认为 SCTP 通道天然提供硬性 QoS。

## 4. 媒体平台实现
Windows P0：Windows Graphics Capture 以受控选择的窗口/显示器获得 D3D11 texture；DXGI Desktop Duplication 作为整屏后端，可读取 dirty rect/move rect，严格 Acquire/ReleaseFrame 配对、处理 ACCESS_LOST/分辨率变更；尊重受保护内容。先验证 D3D11 video processor/shader BGRA→NV12 和 Media Foundation 硬件 MFT 输入/输出，D3D manager 与同适配器资源，验证真实硬件、异步 MFT、设备丢失。禁止声称绝对零拷贝：记录 GPU copy、CPU readback、跨适配器拷贝。低延迟模式、B 帧=0（支持时）、低队列、多显示器同一会话先切换而非同时全量编码。硬件失败先降 720p30，后评估合法系统软件编码，须明确 telemetry。控制端 MF 硬解→D3D11 texture→swap chain，优先最近可解帧；本地光标使用版本化 cursor 元数据（避免双光标）；SendInput 仅交互式普通权限桌面、检查 UIPI，不注入 UAC/secure desktop，不提升权限。多显示器负坐标/DPI/缩放/letterbox 用 geometry epoch；WASAPI loopback 非受保护共享音频，按要求启用。
Android host：显式 consent intent→合规前台服务→MediaProjection callback→VirtualDisplay 直接输出 MediaCodec input Surface→编码帧→JNI→RTP。Android 14+ 每次新 capture session 授权，token 不重复使用；已有 session 旋转用 resize/setSurface 并处理 onCapturedContentResize、onStop 等 API 版本差异；停止后不能静默重建。系统保护内容与锁屏遵守平台；非 root，不截取其他进程受保护数据。Android controller：MediaCodec 硬件 decoder→SurfaceView；直接 render、可选刷新节拍；检查 codec caps/对齐/厂商异常；CSD 与 IDR 后 reset/重建，不随意丢 H.264 参考帧。捕获音频仅 Android 10+ 允许 playback capture 的应用，系统限制或 opt-out 时提示不可捕获，不录电话/不绕过。AccessibilityService 由用户手动启用并在 app 内单独授权：dispatchGesture 与回调串行化、Back/Home 等明确操作；文字输入仅受支持的可编辑元素或用户主动粘贴，不能用无障碍读取内容扩权，也不将其用于暗中启用权限；发布渠道政策待核。Android 的强制锁屏、熄屏、重启后台不承诺。
HarmonyOS P6：原生公开屏幕采集、编码、输入、HUKS、IPv4/IPv6、网络授权逐项查版本官方 API，以 Windows↔卓易通 与 Windows↔原生鸿蒙区别实机验收。能够共享屏幕但不能获得公开注入权限时明确只读；不得以 Android 模拟器结果证明鸿蒙通过。

## 5. 延迟和自适应算法（初始参数，须实验）
策略：capture/encode/transport/render 分线程；采集队列 1–2 个最新帧（drop-before-encode）；编码输出按依赖链发送；收到损坏引用帧后丢弃依赖帧并节流请求 IDR；只有解码后可安全跳过显示旧帧，不能任意丢弃 encoded P/B frame。初始视频重组等待 10ms LAN，WAN 依据 jitter 调 10–40ms；设绝对 deadline 与内存上限（默认 8MiB/帧、3个在途重组、总 24MiB，实测后调）；不因无限等待旧帧拉长时延。RTCP RR/SR + NACK/PLI 的使用须用固定依赖实际验证；短截止时间内可 NACK，过期或参考损坏 PLI，初值最短间隔 500ms；确认解码器 reset 后收 keyframe 才恢复。音视频用时间戳同步，音频实时优先但可丢弃过时包，20ms Opus packet，初始 20–60ms 抖动窗。
带宽控制：每 500ms 汇总实际 RTP bytes、接收反馈、loss、jitter、RTT、发送应用队列时长、解码/渲染时间；通过滚动最小 RTT（如 30s）估计 excess_rtt，EWMA 0.2 平滑。初始 1080p60 6Mbps；硬件不支持时 720p30。连续2窗 loss>3% 或 excess RTT>25ms 或发送队列>30ms：R←max(Rmin,0.8R)；严重队列>80ms 快速降 0.6 并暂停文件；连续 5s loss<1%、excess RTT<10ms 且队列<10ms：R←min(Rmax,1.08R)。无反馈保守下降，3s 无反馈暂停高码率并诊断。基准带宽测量、保守 pacer 和上限独立于 EWMA，避免自行算法无约束增发；P3 必须对照固定码率、库反馈能力和网络竞争公平性，有成熟可用的标准拥塞控制实现优先选用。动态调整先码率、后帧率、后尺寸；降级滞回至少 3秒，升档需 10秒稳定，分辨率调整重协商。active→idle 采用系统 dirty frame/变化检测低帧率 5–15 工作，键鼠活动/画面变化快速恢复；不能检测脏矩形的平台不增加全屏 CPU readback。文本模式可优先质量/降低帧率；ROI/4:4:4/HEVC/AV1 是后续实验，不保证系统 MFT 或 MediaCodec 均提供可用 ROI。
性能模式：办公 1080p30 1–5 Mbps、均衡 1080p60 5–15 Mbps；低带宽 720p30 0.8–3 Mbps；先验值，不是实测结论。后续 4K60 / 120fps 单独门槛。不能通过高压缩牺牲文本可读性来报告带宽优势。

## 6. 安全设计和测试要求
设备身份：使用系统安全密钥存储（Windows CNG/DPAPI 保护，Android Keystore P-256 等系统支持密钥），公共指纹 SHA-256，设备可重命名但不改变信任记录；私钥不得上传。初次配对默认现场扫码/核验指纹，双端确认；配对邀请含 128-bit 随机挑战、角色、会话和过期时间，短验证码仅用于核验、不得作为长期密码或裸密码认证；如以后支持短口令远程配对须经评审采用成熟 PAKE，不自主发明。
信令：直接连接可用 TLS + pinning，初次见面通过现场二维码受信验证；已配对端点的外部信令采用标准 HPKE (RFC 9180) 或经评审的成熟库进行端到端保护、使用设备身份签名验证规范化结构，含双方身份、session_id、epoch、随机挑战、期限、协议版本、SDP 与 ICE 摘要，拒绝替换、过期、重放、降级。不要自己实现 HPKE。P0 比较 TLS/cert 身份签名实现，固定握手格式，禁用不安全跳过校验的配置；DTLS cert fingerprint 必须与可信签名信令绑定。所有媒体和数据只能通过已经认证的加密通道，relay 仅转发，不掌握密钥。
权限：查看、控制、音频、剪贴板、文件发送/接收、长期接入分别授权；默认每次被控端确认；用户名/设备名/验证指纹与用途清晰；优先单 controller，同意后才开始采集/控制。撤销授权本地即时切断、停止捕获、释放输入，撤销后旧会话不能重连。Windows 后续长期接入仅当前已登录用户主动配置、可信设备列表、可取消；不默认开机自启，启用必须本地确认，持续可见托盘/共享提示与急停。不提供远程 shell/命令执行、隐蔽上传、浏览器密码读取、权限绕过和后台匿名访问。安全桌面/受保护窗口保持系统限制。
防护：会话建立前限并发（例如全局8，单来源2）、限消息大小与速率、挑战/TTL、失败退避、内存上限；防重放窗口按 epoch 与可靠序号；未认证状态分配最少资源；外部协调器仅投递指定设备的密文、登记和路由鉴权、防穷举或广播、短 TTL、最小日志和拒绝任意目标转发。日志不含私钥、pair token、SDP 全文/公网地址、屏幕/clipboard/file 内容；诊断导出预览、脱敏并需用户主动选择，默认本地保存。更新仅正式签名/哈希、版本校验，禁止执行任意远程脚本；首发未签名测试包显式标记，不宣称生产发布。测试：伪造设备、伪造协调响应、证书替换、旧 epoch/nonce、撤权、链接过期、恶意超长消息/分片、畸形 SDP、文件路径穿越、符号链接、权限缺失、被锁/保护内容、重连期间按键、无障碍关闭、系统 stop；关键认证与授权失败须 fail closed。

## 7. 性能测试矩阵和验收
P50/P95/P99 延迟必须给样本数和条件、原始 CSV，不把 RTT 代替操作到显示。用 ≥240fps 摄像同步拍摄控制端输入动作与被控端响应在控制端的显示，用专用闪色/可重复输入样本；区分 screen-to-screen、input-to-photon 与 capture→decode 管线时间；机器不同的 monotonic clock 不直接相减，使用 RTT 校准或端侧各阶段时间。每组合至少 3 轮，建议 100 次事件/轮；记录屏幕刷新率、硬件、驱动、电源、分辨率、编码器、Wi-Fi RSSI、网络类型、应用版本；P0 无硬件就报告测量缺失，模拟器与合成码流只用于功能/回归。
| ID | 测试场景 | 预期 |
|---|---|---|
| N01 | 隔绝 WAN 的交换机/同 Wi-Fi/手机热点，DNS/STUN/TURN 禁止，以 pcap 验证 | STRICT 无外部包，成功或解释系统 AP 隔离 |
| N02 | IPv4/IPv6 可达端点，已配对地址，网络重启和 IPv6 地址变化 | 真实直连，身份保持，失效地址提示 |
| N03 | 普通 NAT、双 NAT、不同映射/过滤行为 | ASSISTED_P2P 记录 host/srflx 选中类型，无法连接就如实失败 |
| N04 | CGNAT/严格 NAT、双侧封 UDP | 无 relay 预期可能失败，仅授权 relay 时尝试，不偷偷改模式 |
| N05 | 公共协商服务失联、DNS 错、额度限制、证书替换 | strict/LAN 不受影响；外部失败安全终止 |
| N06 | Wi-Fi→4G/5G→Wi-Fi、网卡切换、IP变化、断网10s | 重连复验身份和同意；无滞留按键 |
| N07 | rtt 20/60/120ms，loss 0/1/3/5%，jitter 0/10/30ms，2/5/20Mbps，乱序/突发丢包 | 分层实验及若干交叉恶劣组合；比较固定码率、自适应；真实网络另测 |
| P01 | Win→Win、Android→Win、Win→Android、Android→Android，都真实授权 | 四方向完成观看、点击/滚动/文本能力与清理 |
| P02 | Windows AMD/Intel/NVIDIA 及 Android 至少两家 SoC；不同分辨率/旋转/多屏 | 明确实测硬编码、回退、geometry |
| P03 | Office 文本、浏览、代码滚动、CAD 窗口、视频运动、静止 UI | 对比 PSNR/SSIM 可选 + 文字可读性、FPS、输入延迟、真实码率 |
| P04 | 大文件同时控制、音频开启、拖动、多次切换模式 | P95 输入延迟增幅 ≤20ms 目标、无队列爆炸、文件哈希一致 |
| P05 | 空闲30min、串流8h、100次真实打开关闭、失败路径 | 内存无持续增长，无崩溃/卡住，停止采集 |
| S01 | 伪造配对/重放/越权/篡改/异常协议/未授权 relay | 0 未授权成功、0 明文内容；拒绝且无副作用 |
| S02 | 断网、权限撤回、锁屏、异进程高权限界面 | 停止控制、释放输入、不可绕过系统；Windows 用户急停可用 |
| C01 | 禁止联网的离线运行与依赖清单、许可/安全扫描 | 组件固定、可重复构建、无无关 SDK/遥测 |
基线：同硬件同分辨率帧率、同网络和刷新率，与 RustDesk 常规远控（LAN直连且记录codec）、Sunshine+Moonlight 游戏串流（记录帧 pacing）、scrcpy（Android 本地/USB 或单独网络，区别 Shell 场景，不混同公网）、Windows RDP（不同会话语义，单列）比对；无法匹配的平台/模式为 N/A。至少报告 1%/3% loss 曲线、峰值带宽、画质和输入体验，不只给平均值。
初始目标（非已测）：win 自包含安装包 ≤35MB、Android arm64 release APK ≤25MB（不含 SDK、符号、其他 ABI；冷安装另报依赖）；win idle private working set ≤80MB、CPU ≤1%（标注整机/单核占比），Android idle PSS ≤90MB、被动活跃能耗实测。LAN Android→Windows 1080p60 P50 input-to-photon ≤80ms、P95 ≤120ms（挑战目标 50/80ms），同网已配对已有授权到首帧 ≤3s（不含人工操作时长，另报含人工确认），一般网络延迟报告 RTT 与额外开销不设统一绝对 SLA。三次8h至少完整一轮/平台方向后再评估。无签名/平台硬件不足、无法访问公网网络拓扑等真实阻塞不能列为 PASS。
Phase 0 网络对照：libdatachannel、iroh 同环境、同 payload 与语义对照；测 cold/warm connect 成功率/耗时、路径标签、空闲/传输 RSS、CPU、剥离二进制增量、网络切换恢复、外部依赖包、编译难度；至少每拓扑30次连接。合成 H.264 测试不是实体桌面 GPU benchmark。iroh 仅当显著改善关键可达性且额外依赖、跨平台移植、媒体恢复与安全验证通过才申请替换，不能只因 QUIC 更新就选用；任何更改通过 ADR 由用户批准。

## 8. Codex 分阶段执行指令（待授权）
本文件只供评审，当前 Codex 任务唯一动作是只读评审，严禁开发/写仓库。
R0 评审：核查全部源码路径与 SHA，固定上游提交和传递许可证；检查 D1–D7、平台权限、连接模式与接口、加密信令的库可实现性、G0–G6 门槛、性能方法。表格输出 finding_id, severity, source_path或官方链接, issue, impact, proposed_change, test；结论 REVIEW_PASS / REVIEW_CHANGE_REQUIRED / BLOCKED；不得修改仓库和代码，不启动后续 P。
用户批准后才 P0–P6，独立开发分支（建议 feature/clearlink-p0-lab，后续逐 gate 独立 draft PR；尚未指定仓库），禁止合并 main、上架或部署收费/公共服务。固定 toolchain lock，Windows MSVC/CMake 3.21+（根据固定依赖调整）、Android SDK/NDK、Gradle/JDK；调试符号单独归档。每步提交最小可审核变更，保存 commit、输入、工具链、实际测试日志、失败原因及下一阶段 go/no-go。
| 阶段 | 执行 | 交付与 Gate |
|---|---|---|
| P0 | 源码完整复核、依赖锁、网络 spike；仅测试自有授权网络；libdatachannel/iroh 对照；验证 strict 无外流、信令与身份库、Windows MF/D3D11 与 Android MediaCodec/permission 最小探针 | G0：ADR + 可重复构建 + 真实候选类型、pcap、许可证表、所有缺项清楚；关键依赖/外部协商未决定停 |
| P1 | 共享 core + ABI + strict local discovery + TLS/pinning、扫码配对、授权会话；测试真实 Win/Android 构建、无外网；合成码流先通过只读传输 | G1：真实双端局域网加密、未授权无法打开通道；S01 基础通过；不冒充远控完成 |
| P2 | Win/Android capture/encode/decode/render/input；实现四方向最小闭环，优先 Android→Windows，Windows→Android 单独授权；平台错误诊断 | G2：四方向至少真实 Win↔Android 双向、其余方向待测须标记；端到端指标、关闭资源/权限测试；缺真机不得写 PASS |
| P3 | 可选 ASSISTED_P2P/MANUAL_P2P、用户授权中继或外部私网；N01–N07 真/仿真区分；优化带宽、丢包、pacer、帧缓冲 | G3：strict 无泄漏、实际路径可证、不强行宣称全 NAT 成功，外部路径无服务则明确 BLOCKED；P95 与画质数据、ABR 对照 |
| P4 | 音频、文本剪贴板、文件、多屏切换、精确触控、连接诊断、可选 Win 长期授权 | G4：权限矩阵、P04、S01/S02，无越权/卡键/路径逃逸；不实现支持不足的平台功能 |
| P5 | 轻量 UI、键盘快捷工具栏、设备管理、无障碍说明、质量配置、日志导出；包瘦身、签名与安装、8h 测试、SBOM/安全扫描 | G5：真实 build artifacts、校验 SHA256、安装/卸载、P05、性能 report、已知限制；未签名/漏洞未解决不发布 |
| P6 | 原生鸿蒙公开 API 与实际双栈/屏幕和输入能力评估，建立 Native C ABI 适配 | G6：开发与发布工具链、正式权限、设备测试；能力不足提供只读或停止 |
P0 review package: docs/review/{FINDINGS.md,ADR-0001.md,SOURCE_AUDIT.csv,LICENSE_MATRIX.csv,BLOCKERS.md}; P≥1: status.json (PASS/FAIL/BLOCKED/PARTIAL per gate; evidence paths); reports/{connections.csv,latency.csv,resources.csv,security.csv,build_manifest.json}, checksums.txt, README-test-cn.md; no fabricated values, no unverified artifacts.
研发规则：不擅自引入另一套协议、重构产品范围或改既定安全边界；禁止将 mock、编译通过、静态分析当成真实穿透/真机/性能通过。每 gate 复核后再决定是否继续；失败先定位，不为成功率选择可达拓扑作结果美化。性能优化必须同机器同设置基线对照。平台能力 API 缺失时按 BLOCKED 停止，不走非公开绕过。最终只交用户批准的版本。

## 9. 用户可见产品
设备主页只有可信设备、附近设备、添加设备；配对后连接权限页；连接工具栏：断开/暂停输入/键盘/质量/文件/屏幕；手机竖屏精细触控板、横屏最大化远程画面；诊断页真实路径和各阶段耗时，明确不可用原因。在连接失败时仅提示有权使用的现有网络、重新配对或用户指定中继，不引导关闭所有防火墙。创新项优先做细粒度操作、透明可诊断的路径、静态画面低功耗；ROI 和多屏扩展只做后续对照实验。
 
## 10. 官方资料
- ICE RFC 8445: https://www.rfc-editor.org/rfc/rfc8445 ; STUN RFC 8489: https://www.rfc-editor.org/rfc/rfc8489 ; TURN RFC 8656: https://www.rfc-editor.org/rfc/rfc8656
- Android MediaProjection: https://developer.android.com/media/grow/media-projection
- Android AccessibilityService: https://developer.android.com/reference/android/accessibilityservice/AccessibilityService
- Android playback capture: https://developer.android.com/media/platform/av-capture
- Windows WGC: https://learn.microsoft.com/en-us/windows/apps/develop/media-authoring-processing/screen-capture
- Windows DXGI: https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api
- Windows SendInput/UIPI: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-sendinput
- Tailscale connect types: https://tailscale.com/docs/reference/connection-types ; pricing: https://tailscale.com/pricing （资格及当前限制需要另核）
- libdatachannel 示例: https://github.com/paullouisageneau/libdatachannel/blob/master/examples/streamer/main.cpp
- 源码证据见附录。HPKE、Media Foundation MFT、Google Play 无障碍政策、HarmonyOS 公共能力与平台签名在 P0/P6 取得对应版本官方规范后定案。

## 附录 A：实际读取源码登记
GitHub 默认分支读取，记录 blob SHA 可用于文件对账，不能误当 commit。* 表示请求最大范围，短文件实际以 EOF 为限；部分文件仅阅读/摘录首段，尚未全量审计。Sunshine 原路径失效后使用重定向后的仓库；nvenc_encoder.cpp 预期路径返回 404，未将其作为证据。Moonlight Android 的独立 LICENSE 尚待核对。上游文件链接可能随分支变化，R0 应记录固定 commit 永久链接。
| Repo | 源码路径（上游链接） | 请求行范围 | Blob SHA |
|---|---|---|---|
| rustdesk/rustdesk | [src/rendezvous_mediator.rs](https://github.com/rustdesk/rustdesk/blob/master/src/rendezvous_mediator.rs) | 1–180 | `1b0720193204e2e4bf085c99988a68eb211181b7` |
| moonlight-stream/moonlight-common-c | [src/VideoStream.c](https://github.com/moonlight-stream/moonlight-common-c/blob/master/src/VideoStream.c) | 1–180 | `f31116f58eb7ef9b984238acb379d08de0c5cc2d` |
| Genymobile/scrcpy | [server/src/main/java/com/genymobile/scrcpy/video/SurfaceEncoder.java](https://github.com/Genymobile/scrcpy/blob/master/server/src/main/java/com/genymobile/scrcpy/video/SurfaceEncoder.java) | 1–180 | `12255fbcef4dd92c49a6c3f60f3ce41a445f5012` |
| bk138/droidVNC-NG | [app/src/main/java/net/christianbeier/droidvnc_ng/InputService.java](https://github.com/bk138/droidVNC-NG/blob/master/app/src/main/java/net/christianbeier/droidvnc_ng/InputService.java) | 1–180 | `40b5760939477aad1fc095cadb642ad55dcbe417` |
| paullouisageneau/libdatachannel | [include/rtc/configuration.hpp](https://github.com/paullouisageneau/libdatachannel/blob/master/include/rtc/configuration.hpp) | 1–180 | `d02fa7ea9451632136b1736bcb20a35a1ffc05e4` |
| n0-computer/iroh | [iroh/src/endpoint.rs](https://github.com/n0-computer/iroh/blob/main/iroh/src/endpoint.rs) | 1–180 | `a9e7839d5284b193ebe77754f114409ad8353799` |
| rustdesk/rustdesk | [LICENCE](https://github.com/rustdesk/rustdesk/blob/master/LICENCE) | 1–25* | `0ad25db4bd1d86c452db3f9602ccdbe172438f52` |
| rustdesk/rustdesk | [src/server/video_service.rs](https://github.com/rustdesk/rustdesk/blob/master/src/server/video_service.rs) | 1–100* | `21300f27f8da846239bdfce3aa28ecc391e87e17` |
| rustdesk/rustdesk | [src/server/video_qos.rs](https://github.com/rustdesk/rustdesk/blob/master/src/server/video_qos.rs) | 1–125* | `96ffa6315d20fc37b15f4299e42ad06b3f644a4e` |
| rustdesk/rustdesk-server | [src/rendezvous_server.rs](https://github.com/rustdesk/rustdesk-server/blob/master/src/rendezvous_server.rs) | 1–100* | `9033b9f2fb7672ca2d9367ce006a22ce089726d5` |
| moonlight-stream/moonlight-common-c | [LICENSE.txt](https://github.com/moonlight-stream/moonlight-common-c/blob/master/LICENSE.txt) | 1–25* | `03dfa3ef8f18c254968ccccd2df010f74d6344eb` |
| moonlight-stream/moonlight-common-c | [src/VideoDepacketizer.c](https://github.com/moonlight-stream/moonlight-common-c/blob/master/src/VideoDepacketizer.c) | 1–125* | `27da0ee324aaa84658edf4419c9bab7389d05161` |
| moonlight-stream/moonlight-android | [app/src/main/java/com/limelight/binding/video/MediaCodecDecoderRenderer.java](https://github.com/moonlight-stream/moonlight-android/blob/master/app/src/main/java/com/limelight/binding/video/MediaCodecDecoderRenderer.java) | 1–110* | `14a04bea340ff35c6cd94deea117f8849c754c36` |
| SunshineStream/Sunshine | [LICENSE](https://github.com/SunshineStream/Sunshine/blob/master/LICENSE) | 1–25* | `f288702d2fa16d3cdf0035b15a9fcbc552cd88e7` |
| SunshineStream/Sunshine | [src/video.cpp](https://github.com/SunshineStream/Sunshine/blob/master/src/video.cpp) | 1–135* | `9b3201b18fd4f9771558eb3e964ad982e9831cdd` |
| SunshineStream/Sunshine | [src/platform/windows/display_base.cpp](https://github.com/SunshineStream/Sunshine/blob/master/src/platform/windows/display_base.cpp) | 1–110* | `ff83fa99e012e7280473bf0bb7477a622636e0f1` |
| Genymobile/scrcpy | [LICENSE](https://github.com/Genymobile/scrcpy/blob/master/LICENSE) | 1–110* | `3325e9f36a470805cf20e3088d63669bf2a527b9` |
| Genymobile/scrcpy | [doc/develop.md](https://github.com/Genymobile/scrcpy/blob/master/doc/develop.md) | 1–125* | `c89a3e7fc6ca4b22ae9ae808ba6cc3b1c256ba75` |
| bk138/droidVNC-NG | [COPYING](https://github.com/bk138/droidVNC-NG/blob/master/COPYING) | 1–25* | `4189933be9f243b1d99dc4f10ff544a35bc7b9ec` |
| bk138/droidVNC-NG | [app/src/main/java/net/christianbeier/droidvnc_ng/capture/mediaprojection/MediaProjectionService.java](https://github.com/bk138/droidVNC-NG/blob/master/app/src/main/java/net/christianbeier/droidvnc_ng/capture/mediaprojection/MediaProjectionService.java) | 1–110* | `8c278a2dfb6f95575d3958078e419180148c44c5` |
| paullouisageneau/libdatachannel | [LICENSE](https://github.com/paullouisageneau/libdatachannel/blob/master/LICENSE) | 1–110* | `14e2f777f6c395e7e04ab4aa306bbcc4b0c1120e` |
| paullouisageneau/libdatachannel | [include/rtc/peerconnection.hpp](https://github.com/paullouisageneau/libdatachannel/blob/master/include/rtc/peerconnection.hpp) | 1–110* | `f7a76a16d01393eb41ed30443e64ef6be230a727` |
| paullouisageneau/libdatachannel | [include/rtc/channel.hpp](https://github.com/paullouisageneau/libdatachannel/blob/master/include/rtc/channel.hpp) | 1–125* | `384279d76a43f24851a3a1ae9634ba85ba33b9dd` |
| paullouisageneau/libdatachannel | [include/rtc/reliability.hpp](https://github.com/paullouisageneau/libdatachannel/blob/master/include/rtc/reliability.hpp) | 1–125* | `df63b93b78cb8962bb631ab3f409d0bb90696239` |
| paullouisageneau/libdatachannel | [include/rtc/rtcpnackresponder.hpp](https://github.com/paullouisageneau/libdatachannel/blob/master/include/rtc/rtcpnackresponder.hpp) | 1–125* | `045d956641f9d03ac5e6108b6b6f72702e9c134b` |
| paullouisageneau/libdatachannel | [examples/streamer/main.cpp](https://github.com/paullouisageneau/libdatachannel/blob/master/examples/streamer/main.cpp) | 1–180* | `e0a78831506304c9f730bdef98a1df2ddb479446` |
| paullouisageneau/libdatachannel | [CMakeLists.txt](https://github.com/paullouisageneau/libdatachannel/blob/master/CMakeLists.txt) | 1–125* | `17b8b343bf25e12652c5d996254af706457a0d25` |
| n0-computer/iroh | [LICENSE-APACHE](https://github.com/n0-computer/iroh/blob/main/LICENSE-APACHE) | 1–110* | `885ed2846ee03e243cbdd6769336769fbfb4be7e` |
| n0-computer/iroh | [LICENSE-MIT](https://github.com/n0-computer/iroh/blob/main/LICENSE-MIT) | 1–110* | `c7edc9fff2baf277d2f796df3a9fc85dbf90d69b` |
| n0-computer/iroh | [iroh/src/endpoint/presets.rs](https://github.com/n0-computer/iroh/blob/main/iroh/src/endpoint/presets.rs) | 1–180* | `9c9d38b4242b9035f8612c5bcca4fbac5f70bfd1` |
| n0-computer/iroh | [Cargo.toml](https://github.com/n0-computer/iroh/blob/main/Cargo.toml) | 1–125* | `47712d74b1dd04b3a1e555e2bf20a3ce9e82f124` |

## 附录 B：可直接交给 Codex 的评审启动语
请完整读取本执行规范。现在只开展 R0 技术评审（READ ONLY），不得创建仓库、修改文件、提交 PR、开发、部署或购买服务。逐项核对引用文件和版本、开放许可及依赖、实际跨网可达条件和信令接口、strict 与 assisted 的外部依赖隔离、Windows/Android 公共权限、移动端控制可实现性、身份绑定、DTLS/SRTP、输入状态、媒体队列、拥塞算法和测评。列出具体证据与可执行修改建议，标明是否属于架构阻塞、安全阻塞或参数优化。重视首版的轻量与真实使用，优先发现不可成立的前提；不得自行选择外部公共服务或改动范围。输出 FINDINGS 评审表、推荐决策和 REVIEW_PASS / REVIEW_CHANGE_REQUIRED / BLOCKED。停在评审结果，等待用户与 ChatGPT 再决定后续 P0。
