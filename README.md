# 三国杀快捷效果（WotkEffects）

![Steam Workshop 封面](workshop/image.png)

以《杀戮尖塔 2》v0.113.0 public-beta 为兼容目标的 Godot/.NET 模组，包含以下功能：

- 多人战斗结束回合 Ping 播放“能不能快点啊，兵贵神速啊”，并按发起者角色使用男声或女声。
- 单人及多人跑图中可本地使用“送花”“砸蛋”“送酒杯”与“砸拖鞋”效果。
- 四种效果会播放对应动画和音频；Steam 联机中已安装且协议兼容的玩家可直接互相同步。

## 使用方法

进入一局游戏后，画面左侧中部会出现四个快捷效果按钮，按钮旁会显示当前快捷键：

- 默认 `F`：送花。
- 默认 `G`：砸蛋。
- 默认 `H`：送酒杯；完整演出会依次投出七朵花和两只酒壶。
- 默认 `J`：砸拖鞋；完整演出会依次投出七枚鸡蛋和两只拖鞋。
- 按快捷键会立即对当前鼠标位置使用对应效果。
- 点击按钮会进入目标选择；左键确认目标，右键或 `Esc` 取消。
- 其他玩家头像旁和战斗怪物名称旁也有四个按钮，点击后直接对对应目标使用效果。
- 不能选择自己的角色或自己的玩家状态栏。
- 其他玩家会被精确识别；怪物、NPC、普通商人、？？？商人及其他场景物件按点击位置显示效果。

快捷键可在游戏的 **设置 → 输入** 页面重新绑定。绑定会随游戏设置保存，“恢复默认”会还原为 `F/G/H/J`。

## 模组设置

安装 BaseLib v3.4.8 或更高版本后，可以在游戏的 **设置 → 模组设置 → 三国杀快捷效果** 中调整：

- 是否播放四种快捷效果的音频。
- 是否显示四种快捷效果的动画。
- 是否播放结束回合 Ping 的催促语音。
- 催促语音最小触发间隔：`1000–10000ms`，步进 `100ms`，默认 `1000ms`。游戏原生 Ping 本身最快每秒触发一次，因此不会低于 `1000ms`。
- 每个当前已注册可玩角色的催促声线（男声/女声）；其他模组添加的角色也会自动列出。愚者默认女声，其他角色默认按性别元数据判断，中性角色默认男声。
- 快捷效果防刷屏间隔：`0–5000ms`，步进 `25ms`，默认 `200ms`。

配置按玩家分别保存在游戏用户数据目录的 `mod_configs/WotkEffects.cfg`，修改后立即影响当前客户端。输入文字、打开暂停/设置窗口、画面转场或游戏原有目标选择期间不会触发快捷消息。

## 多人同步与安装要求

模组可以只安装在部分玩家的客户端。未安装的房主或队友不需要转发消息，也不需要安装本模组。每个安装者始终先在本地播放礼物；Steam 房间内，本模组通过独立的 SteamNetworkingMessages 频道发现同一 Lobby 的安装者并握手，确认协议兼容后才直接发送礼物事件，因此不经过房主的游戏消息转发。发送失败不会影响本地播放。

接收者按自己的音频和视觉设置播放。目标可以是未安装玩家的角色；该玩家不接收模组数据，礼物仍会显示在发送者和其他已握手安装者的画面上。跨页面场景目标会在接收端缩略显示；酒杯和拖鞋的随机散布由事件种子保持一致。原生结束回合 Ping 路径不增加额外广播，安装者只按本地设置播放声线。

战斗怪物目标按战斗作用域和怪物 `CombatId` 精确定位，因此同名怪物不会混淆。新增目标类型使用协议版本 2；只有协议版本相同的安装者之间会同步礼物，旧版本客户端不会接收新协议消息。

- Steam：这是当前实现的跨客户端同步目标。编译和本机 API 已核对，但还没有真实多客户端运行验证；互通范围暂按同一 Steam Lobby、同一跑局及相同协议版本限定。
- 非 Steam / ENet：安装者可使用本地礼物、音频、动画和结束回合语音；礼物不跨客户端同步。
- 单人：所有本地功能可用，不发送网络消息。

manifest 将 `affects_gameplay` 设为 `false`。本机 BaseLib v3.4.9 和 BaseLibCompatibilityHelper v0.0.0 的 manifest 也均为 `false`；它们仍是安装本模组客户端的配置页依赖，不要求房间中未安装本模组的玩家安装。游戏混装加入行为仍需按下方步骤实测。

## Steam 联机验收步骤（尚未实测）

在三台 Steam 客户端上按下列顺序手测，并分别记录各端日志、效果、音频和视觉开关结果：

1. 单人安装：本地验证 F/G/H/J、两种短演出、酒杯/拖鞋完整演出、音频/动画开关及角色声线。
2. 房主未安装，只有 A 安装：确认所有人正常进房；A 本地有效，未安装者无新 UI、音频或连接错误。
3. 房主安装，其他玩家未安装：确认未安装客户端正常加入，房主本地可播放，其他玩家不受影响。
4. 房主未安装，A/B 安装：确认 A 与 B 互相看到/听到、房主无模组数据；A 与 B 互相选择对方角色以及未安装房主角色都有效。
5. 全员安装：确认每位安装者对其他成员的礼物单次播放，没有回环重复。
6. 不兼容协议、同页/跨页、快速连续发送、断线重连：确认不兼容端不收到事件，重连后重新握手，乱序/重复/旧会话数据不重复播放，失败不阻塞本地效果。
7. 将 A 的音频关闭、B 的视觉关闭，再交换设置：分别确认每个接收者只遵循自己的配置。

ENet/非 Steam 只验证本地效果和原生 Ping 语音，不测试跨客户端同步。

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
- 当前 v0.5.2 改动与验证状态（PR）：https://github.com/CircleCly/WoTKSpire/pull/1
- 已发布 v0.5.1 源码：https://github.com/CircleCly/WoTKSpire/tree/v0.5.1
- v0.5.1 源码下载：https://github.com/CircleCly/WoTKSpire/archive/refs/tags/v0.5.1.zip

## 开发与构建

要求：

- .NET SDK 9.0+
- Slay the Spire 2 v0.113.0 public-beta
- BaseLib v3.4.8+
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

当前发布工作区默认使用 `public` 可见性；上传前仍应完成依赖、说明、封面和实际游戏效果检查。详细检查清单见 [`workshop/README.md`](workshop/README.md)。

## 兼容性说明

当前兼容目标为 v0.113.0 public-beta。模组使用的游戏接口包括：

- `FlavorSynchronizer` 的结束回合 Ping 路径。
- Steamworks.NET 的 `SteamNetworkingMessages`、会话请求回调、按频道收发与消息释放。
- `NReactionContainer`、`NMultiplayerPlayerState`、`NCombatRoom` 和 `NetScreenType`。
- `NInputManager` 与原生输入设置页面。

v0.113.0 官方更新说明没有列出模组 API 变更；新增角色的声线选项由可玩角色列表动态生成，新增游戏模式也沿用普通房间的快捷效果路径。本机已用 v0.113.1 public-beta 游戏程序集和 BaseLib v3.4.9 完成 Release 编译；独立 Steam 消息代码按本机 Steamworks.NET API 编译。尚未进行游戏内运行和多客户端联机验证。v0.113.1 是 v0.113.0 的后续 beta 热修版本。

游戏仍处于测试阶段。更新游戏后若日志出现补丁目标、输入字段或消息注册错误，需要针对新版本重新核对接口。
