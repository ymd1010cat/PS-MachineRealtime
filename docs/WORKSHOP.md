# 分发 / 创意工坊

## 工坊物品

- 链接：<https://steamcommunity.com/sharedfiles/filedetails/?id=3847366527>
- PublishedFileId：**3847366527**（已写入 `dist/workshop/workshop_item.vdf`，后续版本更新复用此 ID）
- 状态：首次提交后等待 Valve 自动内容检查 + 版务批准；**批准后请在网页端 Edit → Visibility 改 Public**，
  不要用重新上传的方式改可见性（重传会刷新"最新版本"审核状态）。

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
