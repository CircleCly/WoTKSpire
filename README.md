# 三国杀快捷效果（WotkEffects）

适配《杀戮尖塔 2》v0.111.0 测试版的 Godot/.NET 模组，包含以下功能：

- 多人战斗结束回合 Ping 播放“能不能快点啊，兵贵神速啊”。
- 单人和多人跑图中使用“送花”与“砸蛋”快捷消息。
- 送花、砸蛋会播放对应动画和随机语音；多人客户端会同步相同的目标及音频版本。

## 使用方法

进入一局游戏后，画面左侧中部会出现送花和砸蛋按钮，按钮旁会显示当前快捷键：

- 默认 `F`：送花。
- 默认 `G`：砸蛋。
- 按快捷键会立即对当前鼠标位置使用对应效果。
- 点击按钮会进入目标选择；左键确认目标，右键或 `Esc` 取消。
- 不能选择自己的角色或自己的玩家状态栏。
- 其他玩家会被精确识别；怪物、NPC、普通商人、？？？商人及其他场景物件按点击位置显示效果。

快捷键可在游戏的 **设置 → 输入** 页面重新绑定。绑定会随游戏设置保存，“恢复默认”会还原为 `F` 和 `G`。

每位发送者共用 200 毫秒冷却。输入文字、打开暂停/设置窗口、画面转场或游戏原有目标选择期间不会触发快捷消息。

## 多人同步

送花和砸蛋使用模组自定义的不可靠广播消息，不会改变卡牌、生命、随机数或行动队列：

- 同一页面的玩家在目标位置看到动画并听到相同语音。
- 对其他玩家使用时，各客户端会按玩家网络 ID 将效果放到正确角色附近。
- 对场景物件使用但接收者位于其他页面时，接收者仍会听到语音，并在发送者玩家栏附近看到缩略效果。

由于联机消息类型必须一致，`affects_gameplay` 设为 `true`。**多人房间中的所有玩家必须安装完全相同版本的本模组。** 这项标记用于强制模组匹配，并不表示快捷消息会影响战斗数值。

## 资源

音频和图片均嵌入 `WotkEffects.dll`，安装时不需要 PCK：

- `Assets/Audio/end_turn_ping.mp3`
- `Assets/Audio/flower1.mp3`、`flower2.mp3`
- `Assets/Audio/egg1.mp3`、`egg2.mp3`
- `Assets/Image/flower/` 与 `Assets/Image/egg/` 下的动画图片

替换资源时应保留文件名，并确保拥有使用和分发这些音频、图片的权利。

## 开发与构建

要求：

- .NET SDK 9.0+
- Slay the Spire 2 v0.111.0
- MegaDot / Godot.NET SDK 4.5.1

如果游戏不在 Steam 默认目录，复制 `Directory.Build.props.example` 为被 Git 忽略的 `Directory.Build.props`，填写 `Sts2Path`。也可以设置 `STS2_INSTALL_DIR` 环境变量或传入 `/p:Sts2Path=...`。

```bash
dotnet build WotkEffects.sln -c Release
dotnet build WotkEffects.csproj -c Release -t:PackageMod
```

第二条命令在 `artifacts/WotkEffects/` 生成可安装目录。可以将该目录复制到游戏的 `mods/` 文件夹，或显式执行：

```bash
dotnet build WotkEffects.csproj -c Release -t:DeployMod
```

仓库中的 `tools/build-and-install.sh` 是本地辅助脚本，不属于重建模组所需的最小源码集合。

## 兼容性说明

当前项目已针对 v0.111.0 的以下接口完成编译验证：

- `FlavorSynchronizer` 的结束回合 Ping 路径。
- `INetMessage`、`IPacketSerializable` 与 mod 消息类型发现机制。
- `NReactionContainer`、`NMultiplayerPlayerState`、`NCombatRoom` 和 `NetScreenType`。
- `NInputManager` 与原生输入设置页面。

游戏仍处于测试阶段。更新游戏后若日志出现补丁目标、输入字段或消息注册错误，需要针对新版本重新核对接口。
