# Steam 创意工坊发布工作区

此目录遵循 Mega Crit 官方 `sts2-mod-uploader` 的工作区结构：

- `workshop.json`：标题、BBCode 说明、标签、可见性和 BaseLib 依赖。
- `image.png`：512×512 PNG 主预览图，必须小于 1 MB。
- `bilibili-description.md`：B 站视频标题与简介草稿，发布后补充创意工坊链接。
- `content/`：上传内容，由 `PackageWorkshop` 生成并被 Git 忽略。
- `mod_id.txt`：首次上传后由上传器生成并被 Git 忽略；不要把它复制到其他模组工作区。

## 发布步骤

1. 确认 `WotkEffects.json` 与 `workshop/workshop.json` 中的版本说明和依赖一致。
2. 核对根目录 `LICENSE` 与 `THIRD_PARTY_NOTICES.md`；花、蛋、酒杯和拖鞋素材来自
   GPLv3 的 FreeKill v0.5.19，不得漏传许可证或对应源码地址。
3. 确认与 manifest 版本相同的 GitHub 标签已经公开：
   https://github.com/CircleCly/WoTKSpire/tree/v0.5.1
4. 生成上传内容：

   ```bash
   dotnet build WotkEffects.csproj -c Release -t:PackageWorkshop
   ```

   如果自动发现到了旧的 Steam 安装记录，请传入 `-p:Sts2Path="<当前游戏安装目录>"`，或在仓库根目录配置被 Git 忽略的 `Directory.Build.props`。

5. 检查 `workshop/content/` 只包含 `WotkEffects.dll`、`WotkEffects.json`、
   `LICENSE` 与 `THIRD_PARTY_NOTICES.md`。对应源码从 GitHub 的同版本标签下载。
6. 保持 Steam 客户端开启并登录，在官方 Mod Uploader 目录执行：

   ```bash
   ModUploader.exe upload -w "E:/Games/SlayTheSpire2Modding/wotk-effects/workshop"
   ```

7. 首次上传保持 `visibility` 为 `private`。订阅自己的私密条目，在 v0.111.0
   测试版分别验证单人、主机和客户端的 F/G/H/J、完整长演出、同步散布及音频/视觉开关。
8. 确认 Workshop 自动挂接 BaseLib 依赖、封面显示正常且配置页可用后，再将可见性改为 `public` 并重新上传。
9. 后续更新不要删除 `mod_id.txt`；修改 `changeNote`、源码链接和版本标签后重新打包和上传。

## 封面信息

封面是为本项目生成的原创图，未使用《杀戮尖塔 2》或《三国杀》的官方 Logo、角色立绘或 UI。源图保留在本地的 Codex 生成图片目录中；仓库只保存符合 Steam 后端限制的 512×512 PNG。

生成提示词：

> Square Steam Workshop cover art for an original fantasy roguelike multiplayer reaction mod: a vivid red rose and a cracking egg collide as playful magical projectiles in front of a mysterious dark spire, with three generic adventurers reacting below; painterly fantasy card-art texture, dark teal and violet clouds, red/cream/gold accents, bold readable thumbnail composition, no text, logos, trademarks, watermarks, game UI, or recognizable copyrighted characters.

## 不随工作区提交的文件

- `workshop/content/`
- `workshop/mod_id.txt`
- `workshop/mod-uploader.log`
- Mod Uploader 可执行文件及其 Steamworks 运行库
