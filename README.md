<p align="center"><img src="assets/moon.png" width="88" alt=""></p>
<h1 align="center">ScreenOff · 一键熄屏</h1>
<p align="center">让 Windows 熄灭显示器，电脑继续工作。按 Esc 或自定义快捷键恢复。</p>
<p align="center">
  <a href="https://github.com/DogeOne/ScreenOff/releases/latest/download/ScreenOff.exe"><b>下载 ScreenOff.exe</b></a>
  &nbsp;·&nbsp; <a href="https://github.com/DogeOne/ScreenOff/releases/latest">版本与校验值</a>
  &nbsp;·&nbsp; <a href="README.en.md">English</a>
</p>

适用于 Windows 10 / 11 台式机和笔记本，适合下载、编译、离线渲染和运行后台脚本。单个可执行文件，无需安装或管理员权限。支持中文、英文界面。

> **熄屏期间桌面仍可操作。** 如需隐私，请按 **Win + L** 锁屏。锁屏后，程序把屏幕交给 Windows 管理，继续请求阻止空闲睡眠，解锁时自动退出。

<p align="center"><img src="assets/settings-zh.png" width="484" alt="设置窗口，默认退出键为 Esc，可选择每次启动先显示设置"></p>

## 使用

1. 下载并打开 **ScreenOff.exe**。首次启动会显示设置。
2. 默认按 **Esc** 退出熄屏。要改键，点击蓝色按键区域，再按下想用的快捷键。
3. 点击 **保存并熄屏**，约 1.5 秒后熄屏。也可选择 **仅保存**。默认从下次开始，双击程序跳过设置。
4. 按住 **Shift** 再启动程序，或运行 `ScreenOff.exe --settings`，可以重新设置。也可以勾选“每次启动先显示设置”。

通常无需更改电源计划。设置窗口可查看当前供电方式和系统睡眠时间，点击 **系统电源设置** 可打开 Windows 设置。程序不会修改电源计划。

| 操作 | 按键或命令 |
| --- | --- |
| 自定义恢复键 | Esc、F1–F11、F13–F24，或 Ctrl / Alt 加字母或主键盘数字。可加 Shift |
| 备用恢复键 | Ctrl + Alt + B。冲突时改用 Ctrl + Shift + F11，以设置窗口为准 |
| 其他退出方式 | 双击托盘图标，或运行 `ScreenOff.exe --restore` |
| 不熄屏自检 | `ScreenOff.exe --check`。退出码 0 表示本地桌面、快捷键注册和电源通知检查通过 |

设置窗口会检查系统快捷键冲突。部分应用内快捷键无法提前检测。F12、Alt + F4、Windows 键组合和单独的字母、数字不可选。部分笔记本需要按住 Fn 才能输入功能键。

## 兼容性与限制

- 面向 Windows 10、11 的本地桌面，需 [.NET Framework 4.8 或更高版本](https://learn.microsoft.com/zh-cn/dotnet/framework/get-started/system-requirements)。同一份 AnyCPU 程序可在 32 位或 64 位 CLR 上运行。ARM64、不同扩展坞和显示器组合尚未逐机验证。
- **长任务建议插电开盖。** 程序请求 Windows [阻止空闲睡眠](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setthreadexecutionstate)，但使用电池时系统仍可能睡眠，尤其是支持[现代待机](https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/prepare-software-for-modern-standby)的机型。合盖、手动睡眠和低电量保护照常生效。收到睡眠、休眠或唤醒通知时，程序自动退出。
- **无法单独熄灭一块屏幕。** 程序通过 [Windows 显示器电源命令](https://learn.microsoft.com/en-us/windows/win32/menurc/wm-syscommand) 请求所有屏幕熄灭，无需 DDC/CI，也不用黑色遮罩。外接屏可能显示“无信号”，开启自动搜源或联动 KVM 时可能切换输入源。部分 DisplayPort（DP）显示器从深度睡眠唤醒后，窗口可能重排。
- **通过 HDMI 或 DP 接收声音的显示器音响或耳机可能静音。** 要持续听音，请改用主机音频口或直连主机的 USB 声卡。
- **需要实时画面时慎用。** 录屏、直播、识图挂机和部分本地桌面远控或串流软件可能黑屏或停帧。不支持在 Windows 远程桌面会话中启动。
- 外设、驱动或自动化操作可能点亮屏幕。程序仅在 [Windows 报告熄屏后又亮屏](https://learn.microsoft.com/en-us/windows/win32/power/power-setting-guids)时重试，频繁唤醒时延长间隔。持续输入可能让屏幕保持亮起，此时可按恢复键退出。
- 主恢复键忽略 Windows 标记的模拟输入，备用键仍可能被模拟组合键触发。安全桌面或独占输入可能限制快捷键。

## 数据与构建

仅在保存设置时写入 `%LOCALAPPDATA%\ScreenOff\settings.ini`，内容为退出键和启动偏好。程序不记录按键、设备标识或唤醒历史，不联网，不安装服务。可执行文件未签名，首次运行可能出现 SmartScreen 提示。发布页提供 SHA-256 校验值。

在 Windows 命令提示符中进入源码目录。

```bat
build.cmd
build.cmd test
build.cmd test --desktop
```

第一条生成 `dist\ScreenOff.exe`。第二条构建并运行 AnyCPU 与 x86 测试。第三条增加本地桌面集成测试，短暂注册测试快捷键并使用模拟显示输出。运行桌面测试前请退出正在运行的 ScreenOff。测试不向显示器发送电源指令。

`--check` 只验证启动条件，不能验证显示器能否实际熄灭。退出码 1 表示环境或注册失败，2 表示已有实例或没有可恢复的会话，3 表示设置损坏，64 表示参数无效。
