---
AIGC:
    Label: "1"
    ContentProducer: 001191440300708461136T1XGW3
    ProduceID: fd71b50614e88cee2d6c8fbda0691c54_38662037fc5911f19b6352540072b1e8
    ReservedCode1: OiIg09/LBNgs+mthcCOhw4FKkdz6QR+BgBrBuu7Lz+dnUS4JX8e+lozVIbsFGcIHqj2HBRtMrANg7JnKUIUie1bB2XmEmzj98bLSd+bzly2so715U1Yquo1wCW59Yjh3TyRPYsxP8KSgN4ql0/Eyv2LfpSM4V6knsWr2LLmSHGN3dEZ+EtrSUNyyIrg=
    ContentPropagator: 001191440300708461136T1XGW3
    PropagateID: fd71b50614e88cee2d6c8fbda0691c54_38662037fc5911f19b6352540072b1e8
    ReservedCode2: OiIg09/LBNgs+mthcCOhw4FKkdz6QR+BgBrBuu7Lz+dnUS4JX8e+lozVIbsFGcIHqj2HBRtMrANg7JnKUIUie1bB2XmEmzj98bLSd+bzly2so715U1Yquo1wCW59Yjh3TyRPYsxP8KSgN4ql0/Eyv2LfpSM4V6knsWr2LLmSHGN3dEZ+EtrSUNyyIrg=
---

# AIRDivGuard

[![GitHub Actions](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml/badge.svg)](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml) [![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

AIRDivGuard 是一款面向 Windows 平台的便携进程级调试器，用于修复《火柴人亨利合集》（HenryStickmin Collection）因 `Adobe_AIR.dll` 内部整数溢出而引发的固定位置崩溃；它通过向量异常处理（VEH）在运行时拦截溢出并修正隐式被除数 EDX:EAX，且不修改任何游戏二进制文件即可让游戏继续正常运行。

## 功能特性

- **精准定位** — 仅针对游戏崩溃路径进行干预，不修改、不分发受版权保护的游戏文件。
- **便携进程级** — 无需安装，直接放入游戏目录即可运行。
- **多种启动方式** — 支持 IFEO（图像文件执行选项）、Steam 启动参数或手动附加三种模式。
- **纯用户态实现** — 基于 Windows VEH API，无需内核或驱动支持。
- **开源透明** — 完整源码开放，遵循 MIT 协议发布。

## 快速上手

1. 下载或克隆本仓库。
2. 将 `AIRDivGuard.exe` 复制到游戏目录中。
3. 选择启动方式：
   - **IFEO**：运行 `AIRDivGuard.cmd`，在菜单中选择 **选项 1**（"建立关联启动"）自动注册调试器。
   - **Steam 启动参数**：在游戏库右键 → 属性 → 常规 → 启动选项中添加 `"C:\path\to\AIRDivGuard.exe" %command%`。
   - **手动附加**：把 `AIRDivGuard.exe` 放在游戏可执行文件旁边双击即可。
4. 验证此前会崩溃的固定位置现在可以正常继续运行。

## 架构概述

该游戏的崩溃源于 `Adobe_AIR.dll` 内部的整数除法例程在接收错误的隐式被除数 EDX:EAX 后触发 `STATUS_INTEGER_OVERFLOW`（0xC0000095）。AIRDivGuard 并不对磁盘上的 DLL 做补丁处理，而是通过以下流程完成修复：

1. 使用 Windows 调试 API 向目标进程注入 VEH 回调函数。
2. 拦截由除法指令抛出的 `STATUS_INTEGER_OVERFLOW` 异常。
3. 恢复执行前修正 EDX:EAX，使除法例程安全完成执行。

此设计在不触碰游戏二进制的前提下，精确中和了引发该特定缺陷的路径。

## 使用方法

| 方式 | 操作说明 |
|------|----------|
| IFEO | 运行 `AIRDivGuard.cmd` 菜单中的选项 1（"建立关联启动"），自动写入注册表（需管理员）。 |
| Steam | 右键游戏库条目 → 属性 → 常规 → 启动选项填写 `"C:\path\to\AIRDivGuard.exe" %command%`。 |
| 手动 | 将 `AIRDivGuard.exe` 放在游戏可执行文件旁，双击即可启动监听。 |

## License

MIT License — 详见 [LICENSE](LICENSE)。
