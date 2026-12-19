# ClearLink 研发协作约定

- Read docs/EXECUTION_SPEC_CN.md first; it is the current task and takes precedence over historical plans. Read docs/V03.md and docs/R0.md for the 33 R0 items.
- Continue P0–P5 development and actual tests on a separate branch; use the current base commit and preserve existing user work. Keep main unchanged after initialization, use a Draft PR.
- Develop only authorized, visible endpoint control with separate local consent, revocation and platform permission checks. No bypasses, stealth, hidden endpoints, public relay deployment, purchase, or external service without user choice.
- Report actual results and evidence scope; never pass real-device or real-network checks using mocks or loopback. Do not commit credentials. Preserve license and source provenance.
- Use reports/status.json, evidence logs, reproducible builds, gate and artifact manifests. Review all failures; continue independent work when a hardware or network test is blocked.
