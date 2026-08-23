# 兵贵神速 Ping（WotkEffects）

适配《杀戮尖塔 2》v0.107.0+ 的纯表现型多人模组，已针对 v0.111.0 测试版程序集完成兼容性构建与接口验证。玩家结束自己的回合、等待队友时，可以点击游戏自带的 **Ping** 按钮；本模组会在每个已安装客户端上播放一句“能不能快点啊，兵贵神速啊”。

- 所有角色统一播放 `end_turn_ping.mp3`。
- 使用游戏原有的一秒 ping 节流，不会因为无效连点重复播放。
- `affects_gameplay` 为 `false`，不改变战斗状态，也不要求房间内所有玩家安装。

## 音频说明

模组使用以下单一音频文件：

- `Assets/Audio/end_turn_ping.mp3`

重新构建后，MP3 会嵌入 DLL，不需要 PCK。替换文件时应保留相同文件名，并确保你拥有使用和分发该音频的权利。

## 开发环境

- .NET SDK 9.0+
- Slay the Spire 2 v0.107.0+
- MegaDot 4.5.1（当前代码不打 PCK，因此仅在以后增加 Godot 资源时需要）

如果游戏不在 Steam 默认目录，复制 `Directory.Build.props.example` 为被 Git 忽略的 `Directory.Build.props`，填写 `Sts2Path`。也可以设置 `STS2_INSTALL_DIR` 环境变量或传入 `/p:Sts2Path=...`。

```powershell
dotnet build WotkEffects.sln -c Release
dotnet build WotkEffects.csproj -c Release -t:PackageMod
```

第二条命令会在 `artifacts/WotkEffects/` 生成可安装目录。复制该目录到游戏的 `mods/` 文件夹，或显式执行：

```powershell
dotnet build WotkEffects.csproj -c Release -t:DeployMod
```

## 实现原理

模组通过 Harmony 后缀补丁监听 `FlavorSynchronizer.CreateEndTurnPingDialogueIfNecessary(Player)`。该方法是本地发送与远端接收结束回合 ping 的共同路径，因此所有安装并启用本模组的客户端都会播放同一段语音。音频只在各客户端本机播放，不添加网络消息，不参与存档、随机数或行动队列。

## 更新兼容性

游戏仍处于抢先体验阶段。若更新后日志出现 “Could not find the end-turn ping patch target”，说明 `FlavorSynchronizer` API 已变化，需要针对新版本重新确认补丁入口。
