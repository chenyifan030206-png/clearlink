> **独立的清联直连客户端** 见 [direct](direct/README.md)。支持同网段 Windows 共享至 Android 或 Windows，需在电脑上逐次核验和批准。现有 Lab CI 和以下报告只覆盖原实验工程。

# 清联 ClearLink 0.3 LAB

原 0.3 LAB 提供 Windows x64 和 Android arm64 离线样片测试程序。应用没有发现、配对、联网、屏幕采集、远程输入和用户文件访问功能。生产身份与权限链未完成，禁止作为远控版发布。四方向真机验收 0/4。

- [安装与构建](docs/build/LAB.md)
- [测试结果与未完成项](reports/BLOCKERS.md)
- [固定执行规范](docs/EXECUTION_SPEC_CN.md) · [33 项核对表](reports/r0_findings.csv)
- [本地包哈希与云构建](reports/build_manifest.json) · [实验依赖](reports/source_and_license_lock.csv) · [Android 运行时清单](reports/android_runtime.csv)

原始 SHA256SUMS 仅对应 8d1b7b5 导入的基线。当前实验包请按 build_manifest.json 核对。
