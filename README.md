# 三国杀快捷效果（WotkEffects）

![Steam Workshop 封面](workshop/image.png)

适配《杀戮尖塔 2》v0.111.0 测试版的 Godot/.NET 模组，包含以下功能：

- 多人战斗结束回合 Ping 播放“能不能快点啊，兵贵神速啊”，并按发起者角色使用男声或女声。
- 单人和多人跑图中使用“送花”“砸蛋”“送酒杯”与“砸拖鞋”快捷消息。
- 四种效果会播放对应动画和音频；多人客户端会同步相同的目标、音频选择和长演出散布。

## 使用方法

进入一局游戏后，画面左侧中部会出现四个快捷效果按钮，按钮旁会显示当前快捷键：

- 默认 `F`：送花。
- 默认 `G`：砸蛋。
- 默认 `H`：送酒杯；完整演出会依次投出七朵花和两只酒壶。
- 默认 `J`：砸拖鞋；完整演出会依次投出七枚鸡蛋和两只拖鞋。
- 按快捷键会立即对当前鼠标位置使用对应效果。
- 点击按钮会进入目标选择；左键确认目标，右键或 `Esc` 取消。
- 不能选择自己的角色或自己的玩家状态栏。
- 其他玩家会被精确识别；怪物、NPC、普通商人、？？？商人及其他场景物件按点击位置显示效果。

快捷键可在游戏的 **设置 → 输入** 页面重新绑定。绑定会随游戏设置保存，“恢复默认”会还原为 `F/G/H/J`。

## 模组设置

安装 BaseLib v3.4.5 或更高版本后，可以在游戏的 **设置 → 模组设置 → 三国杀快捷效果** 中调整：

- 是否播放四种快捷效果的音频。
- 是否显示四种快捷效果的动画。
- 是否播放结束回合 Ping 的催促语音。
- 催促语音最小触发间隔：`1000–10000ms`，步进 `100ms`，默认 `1000ms`。游戏原生 Ping 本身最快每秒触发一次，因此不会低于 `1000ms`。
- 每个当前已注册可玩角色的催促声线（男声/女声）；其他模组添加的角色也会自动列出。默认按角色的性别元数据判断，中性角色默认男声。
- 快捷效果防刷屏间隔：`0–5000ms`，步进 `25ms`，默认 `200ms`。

配置按玩家分别保存在游戏用户数据目录的 `mod_configs/WotkEffects.cfg`，修改后立即影响当前客户端。输入文字、打开暂停/设置窗口、画面转场或游戏原有目标选择期间不会触发快捷消息。

## 多人同步

四种快捷效果使用模组自定义的不可靠广播消息，不会改变卡牌、生命、随机数或行动队列：

- 同一页面的玩家在目标位置看到动画并听到相同音频；酒杯与拖鞋的七次散布也由消息种子保持一致。
- 对其他玩家使用时，各客户端会按玩家网络 ID 将效果放到正确角色附近。
- 对场景物件使用但接收者位于其他页面时，接收者仍会听到语音，并在发送者玩家栏附近看到缩略效果。

由于联机消息类型必须一致，`affects_gameplay` 设为 `true`。**多人房间中的所有玩家必须安装完全相同版本的本模组。** 这项标记用于强制模组匹配，并不表示快捷消息会影响战斗数值。

## 资源

音频和图片均嵌入 `WotkEffects.dll`，安装时不需要 PCK：

- `Assets/Audio/end_turn_ping_male.mp3`、`end_turn_ping_female.mp3`
- `Assets/Audio/flower1.mp3`、`flower2.mp3`
- `Assets/Audio/egg1.mp3`、`egg2.mp3`
- `Assets/Audio/wine1.mp3`、`wine2.mp3`
- `Assets/Audio/shoe1.mp3`、`shoe2.mp3`
- `Assets/Image/flower/`、`egg/`、`wine/` 与 `shoe/` 下的动画图片

上述花、蛋、酒杯和拖鞋素材来自 FreeKill v0.5.19，原文件按 GPLv3
重新分发；完整来源与文件清单见 `THIRD_PARTY_NOTICES.md`。本项目整体采用
GNU GPL version 3 only（SPDX：`GPL-3.0-only`），完整条款见 `LICENSE`。

本模组的完整对应源码托管于 GitHub：

- 项目主页：https://github.com/CircleCly/WoTKSpire
- v0.5.1 对应源码：https://github.com/CircleCly/WoTKSpire/tree/v0.5.1
- v0.5.1 源码下载：https://github.com/CircleCly/WoTKSpire/archive/refs/tags/v0.5.1.zip

## 开发与构建

要求：

- .NET SDK 9.0+
- Slay the Spire 2 v0.111.0
- BaseLib v3.4.5+
- MegaDot / Godot.NET SDK 4.5.1

如果游戏不在 Steam 默认目录，复制 `Directory.Build.props.example` 为被 Git 忽略的 `Directory.Build.props`，填写 `Sts2Path`。也可以设置 `STS2_INSTALL_DIR` 环境变量或传入 `/p:Sts2Path=...`。构建会自动查找游戏 `mods` 目录或 Steam Workshop 中的 BaseLib；必要时可设置 `BASELIB_DLL` 或 `BaseLibPath`。

```bash
dotnet build WotkEffects.sln -c Release
dotnet build WotkEffects.csproj -c Release -t:PackageMod
```

第二条命令在 `artifacts/WotkEffects/` 生成可安装目录，其中包含 DLL、
manifest、许可证和第三方声明。与二进制精确对应的源码由上面的 GitHub 版本标签提供。
可以将该目录复制到游戏的 `mods/` 文件夹，或显式执行：

```bash
dotnet build WotkEffects.csproj -c Release -t:DeployMod
```

发布新的二进制版本前，必须先提交并推送同版本 Git 标签，确保对应源码可公开下载。
安装辅助脚本和 Mod Uploader 可执行文件不属于重建模组所需的最小源码集合，因此不纳入仓库。

## Steam 创意工坊

仓库中的 `workshop/` 是官方 Mod Uploader 可直接使用的工作区。执行以下命令会将
DLL、manifest、许可证和第三方声明放入被 Git 忽略的 `workshop/content/`：

```bash
dotnet build WotkEffects.csproj -c Release -t:PackageWorkshop
```

如果自动发现到了旧的 Steam 安装记录，请像普通构建一样通过 `Directory.Build.props`、`STS2_INSTALL_DIR` 或 `/p:Sts2Path=...` 指定当前游戏目录。

保持 Steam 客户端开启并登录，然后使用 Mega Crit 官方 Mod Uploader 上传：

```bash
ModUploader.exe upload -w "<本仓库绝对路径>/workshop"
```

首次上传默认设为私密，确认依赖、说明、封面与实际游戏效果后再在 `workshop/workshop.json` 中改为 `public`。详细检查清单见 [`workshop/README.md`](workshop/README.md)。

## 兼容性说明

当前项目已针对 v0.111.0 的以下接口完成编译验证：

- `FlavorSynchronizer` 的结束回合 Ping 路径。
- `INetMessage`、`IPacketSerializable` 与 mod 消息类型发现机制。
- `NReactionContainer`、`NMultiplayerPlayerState`、`NCombatRoom` 和 `NetScreenType`。
- `NInputManager` 与原生输入设置页面。

游戏仍处于测试阶段。更新游戏后若日志出现补丁目标、输入字段或消息注册错误，需要针对新版本重新核对接口。
