# AIRDivGuard

[![GitHub Actions](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml/badge.svg)](https://github.com/<OWNER>/AIRDivGuard/actions/workflows/build.yml) [![License](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

AIRDivGuard 是一款面向 Windows 平台的便携进程级调试器，用于修复《火柴人亨利合集》（The Henry Stickmin Collection）因 `Adobe_AIR.dll` 内部整数溢出而引发的固定位置崩溃；它通过向量异常处理（VEH）在运行时拦截溢出并修正隐式被除数 EDX:EAX，且不修改任何游戏二进制文件即可让游戏继续正常运行。

## 游戏汉化包（可选）

以下说明的是**《火柴人亨利合集》的游戏简体中文汉化包**，与本项目无关：AIRDivGuard 只负责修复崩溃，不提供、不参与、也不维护任何汉化内容。

- 汉化名称：地狱烤炉汉化
- 下载地址：https://pan.quark.cn/s/1b52414f04c9?pwd=iYS9
- 提取码：iYS9
- 使用方式：将压缩包解压到游戏安装目录，按汉化包内附带的说明启用。

该汉化由第三方制作，版权与维护权归原作者所有，本项目不对其可用性与安全性作出任何承诺。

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
   - **IFEO**：将 `AIRDivGuard.exe` 与 `AIRDivGuard.cmd` **放在同一目录**（推荐游戏根目录），双击 `AIRDivGuard.cmd` 或在菜单中选 **选项 1**（"建立关联启动"）自动注册调试器；该脚本为可选项，若改用 Steam 启动选项则无需此脚本。
   - **Steam 启动参数**：`AIRDivGuard.exe` **必须放在游戏根目录**（与 `HenryStickmin.exe` 同级），否则程序会判定为路径不匹配并直通启动、不做修复；随后在游戏库右键 → 属性 → 常规 → 启动选项中填写 `"<游戏根目录>\AIRDivGuard.exe" %command%`。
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
| Steam | `AIRDivGuard.exe` 须位于游戏根目录且与 `HenryStickmin.exe` 同级，然后在游戏库右键 → 属性 → 常规 → 启动选项填写 `"<游戏根目录>\AIRDivGuard.exe" %command%`。 |
| 手动 | 将 `AIRDivGuard.exe` 放在游戏可执行文件旁，双击即可启动监听。 |

## License

MIT License — 详见 [LICENSE](LICENSE)。
