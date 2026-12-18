# 清联 ClearLink 0.3 · P0 实验源码
当前 G0 PARTIAL。没有可安装应用。先看 docs/V03.md 中覆盖旧稿的 33 项修订，然后按 docs/R0.md 对账。旧稿仅供追溯。

## 可复现检查
Linux 需 g++、Python 3、openssl、带 libx264 的 ffmpeg。执行 bash tools/check.sh。所有临时证书、密钥和编译产物在本机临时目录生成并清理。日志见 reports/linux.txt。ASan 与 UBSan 检查 C++ 测试，ptrace 环境不支持 LeakSanitizer，故禁用其泄漏检测。
独立核心可用 cmake -S . -B build 然后 cmake --build build 和 ctest --test-dir build -C Debug。联网且具备 CMake、Git、OpenSSL 开发包时另建 cmake -S . -B rtc -DCL_RTC=ON，再 cmake --build rtc 和 ctest --test-dir rtc --output-on-failure。仅在自有隔离测试网络运行。手动 CI 定义已提供，尚未执行。不含第三方二进制。
## 证据边界
- 编译实测的 core 为单所有者串行策略模块。平台认证回调必须可信，cl_bind 的两个参数不能从远端消息读取。测试以临时互信 TLS 端点作为单一信道，通过后由测试夹具置位。未验证独立 DTLS 与信令绑定、证书持久化、密钥轮换或真实用户同意。测试只模拟同意和传输前撤权，无远程系统输入。队列清理、在途停止、跨线程销毁仍需实现。
- FFmpeg 仅测试端合成 H.264，经本机 TLS over TCP 传送完整样本。生产使用 WebRTC。peer_probe 是独立的同进程候选协商实验，未编译，无跨端授权、实际媒体和外联抓包证据。cl_turn_supported 仅表达 UDP 必要条件。码率模块使用合成反馈，缺少接收端测量与发送调度。
- 工具链锁、依赖闭包、线上与离线无外联实测、iroh 对照、Windows 与 Android 原生界面与媒体后端均未完成。四方向真机 0/4 已验证。P1–P6 未通过。不可用于生产。
## Codex 持续执行顺序
在可写私有仓库的独立分支保留已有改动。优先恢复 CMake、NDK、MSVC 环境，运行 lab 流程，修真实编译错误。固定所有递归依赖与许可证，完成 libjuice 的主机候选及禁 UDP 负例、在线/离线按进程抓包。完成 G0 后继续 G1 双端扫码认证与独立授权，G2 四个方向逐项集成原生媒体和公开授权输入，G3 可选跨网及真实反馈，G4 独立授权功能，G5 验包与逐方向 8h 测试。按修订稿记录原始证据。未选外服不阻塞局域网，不启用公共服务。无真机的条目标 NOT RUN。保留 Draft PR，不合并或上架。
