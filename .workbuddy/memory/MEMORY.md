# 项目长期记忆 · BossRoom 学习计划

## 用户偏好
- 使用 **Unity 中文界面**：提到编辑器菜单/选项时优先给中文名，可附英文原名。
- 学习节奏：**用户自己发起每一课**，不要自动开始下一项或替他执行构建/修改；他遇到问题再问。
- 当前进度：Day 1–4 完成（Day 4 双开联机验收通过）；Day 5 Android 首包已出并装真机能开（Mono + ARMv7，新机有"不兼容"提示），IL2CPP + ARM64 对比不重打、留到 Day 43/44。下次从 **Day 6（C# 补课·类型值与引用）** 开始。
- 编辑器字体已调：首选项 > UI Scaling（自定义缩放 1.25–1.5）。

## 环境
- 编辑器：`D:/anzhuang/Unity/Editor/2022.3.22f1c1`（含 Android 模块，无 Windows IL2CPP）；另有 2022.3.17f1c1。
- Android SDK 自带 android-33/34/35；本机 Gradle/D8 旧，**Target API 需锁 33**，否则 `D8 NullPointerException`。
- adb：`D:/anzhuang/Unity/Editor/2022.3.22f1c1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`
- Windows 构建：`Builds/Windows/BossRoom.exe` + `Play-Host.bat`/`Play-Client.bat`（带 `-AuthProfile host|client`）。
- 工程自带汉化脚本 `Assets/Editor/BossRoomChineseLocalization.cs`，界面为中文。
- 打包后 `ProjectSettings/UnityConnectSettings.asset` 会被写脏，提交前 `git checkout` 还原。
