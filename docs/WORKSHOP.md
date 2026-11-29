# 分发 / 创意工坊

## 工坊物品

- 链接：<https://steamcommunity.com/sharedfiles/filedetails/?id=3847366527>
- PublishedFileId：**3847366527**（已写入 `dist/workshop/workshop_item.vdf`，后续版本更新复用此 ID）
- 状态：✅ 已通过 Valve 审核并上架；1.1.0 版本也已通过审核。订阅后游戏自动加载。
  首次提交时的"等待自动检查 + 版务批准"流程已走完。
- 注意：**修改标题/描述/语言等页面信息也会触发一次"最新版本待批"**（内容未变时通常几小时通过）。
  期间物品对其他用户暂时隐藏，属正常流程；不要反复编辑或重传。
- 已验证：工坊物品的**多语言描述**（简体中文 + English）显示正常。

## 结论

游戏内**没有**"上传到创意工坊"按钮：`ModWorkshop` 只提供查询/取消订阅（`Unsubscribe` / `OnUnsubscribed`），
`ModLoader` 则通过 `WorkshopModFolders` **消费**已订阅的工坊 Mod。

但本作（appid **4348910**）确实支持 Steam 创意工坊（社区 Mod 如 `multi_desequencer` 即为工坊物品），
因此可以用 **steamcmd + `workshop_build_item`** 或第三方工坊上传工具发布。

## 发布包结构

工坊内容根目录即为 Mod 目录：

```
manifest.xml
MachineRealtime.dll
Content/machines.json
Localization/{zh,en}.csv
README.md
CHANGELOG.md
```

预览图：`preview.png`（建议 ≤1MB；仓库脚本 `scripts/make_workshop_preview.py` 可生成模板封面）。

## steamcmd 上传

1. 安装 steamcmd：<https://developer.valvesoftware.com/wiki/SteamCMD>
2. 登录：`steamcmd +login <账号> +quit`
3. 首次上传：
   `steamcmd +login <账号> +workshop_build_item "<仓库>/dist/workshop/workshop_item.vdf" +quit`
4. 控制台输出 `PublishedFileId : <数字>` → 写回 vdf 的 `publishedfileid`，之后重复步骤 3 更新物品。
5. 首次建议 `visibility 2`（隐藏）验证，确认后再改 `0`（公开）。

## 注意

- 若 steamcmd 报 `Invalid appid` / 权限错误：该游戏的工坊上传可能被限制为开发者，只能走
  GitHub Release / Nexus 等其它分发渠道。
- 更新内容（DLL/配置/说明）后重新 `workshop_build_item` 即可，订阅者自动更新。
- 工坊物品可被游戏原生 `ModLoader` 直接加载；手动安装包仍解压到 `Mods\machine_realtime\`。
