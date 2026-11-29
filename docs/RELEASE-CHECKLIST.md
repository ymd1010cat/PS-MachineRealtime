# 公开发布检查清单（创意工坊 / 手动包）

> 状态：✅ 工坊物品**已通过审核并上架**（<https://steamcommunity.com/sharedfiles/filedetails/?id=3847366527>）。
> GitHub 仓库与 Release 1.0.0 均已公开。

## A. 上传前（已完成）

- [x] 版本号：`manifest.xml` / `ModInfo.Version` = 1.0.0
- [x] 作者：`ymd1010cat`
- [x] 内容：`dist/workshop/content/`（DLL 65,536 B + manifest + Content + Localization + README + CHANGELOG）
- [x] 封面：`dist/workshop/preview.png`（1024×512，版本无关，实机截图）
- [x] 附加截图：`dist/workshop/screenshots/11-running-furnace.png`、`12-furnace-waiting.png`、`13-furnace-paused.png`
- [x] 描述：无外部链接、无敏感词、说明兼容性与安装方式
- [x] `workshop_item.vdf`：appid 4348910、标题、描述、changenote

## B. 批准后（立即执行）

1. 从工坊页面 URL / steamcmd 输出取得 **PublishedFileId**（`id=数字`）→ 已取得：**3847366527**
   （<https://steamcommunity.com/sharedfiles/filedetails/?id=3847366527>），已填回 vdf；
3. 按需调可见性：
   - vdf 方式：`"visibility"` 改 `0`（公开）/ `2`（隐藏），重新 `workshop_build_item`；
   - 或直接在工坊页面编辑 Visibility；
4. 工坊页面补图集：上传 `11/12/13` 三张截图，第一张保持运行中状态；
5. 页面核对：
   - 标题/描述分段、封面清晰、DLL 版本 1.0.0；
   - 订阅 → 游戏内 Mods 面板能看到本 Mod 且 `Init, version 1.0.0`；
6. 发公告/更新说明（可选）：首版说明 + 反馈渠道（工坊评论/GitHub Issues）。

## C. 玩家安装验证（发布前自测一次）

- [ ] 取消本地手动安装（把 `Mods\machine_realtime` 移走）
- [ ] 工坊订阅 → 启动游戏 → Mods 面板出现本 Mod
- [ ] 机器 tooltip 出现 `[实时]` 三行状态 + 进度条
- [ ] 过夜不双产出、断电暂停恢复
- [ ] 卸载订阅后存档仍可读（`MR_*` 标签被原版忽略）

## D. 更新发布流程（以后每个版本）

1. 改 `manifest.xml` `<ModVersion>` + `src/ModEntry.cs` `ModInfo.Version`；
2. 更新 `CHANGELOG.md`；
3. 重新构建 DLL → 覆盖 `dist/workshop/content/MachineRealtime.dll`；
   - **从 1.2 起**：工坊 `content/` 不再放 `README.md` 与 `CHANGELOG.md`（玩家没必要下载完整文档，省 ~15 KB）；
     这两个文档只保留在仓库与手动安装 zip 里；
4. 若功能/特性有变，重跑 `scripts/make_workshop_cover.py`（封面版本无关，可长期复用）；
5. `workshop_build_item` 同一 vdf（publishedfileid 已填）→ 等"最新版本"批准；
6. 重新打包 `dist/machine_realtime-<版本>.zip` 供手动安装（zip 内保留完整文档）。

## 备选渠道

- GitHub Release：仓库目前 private；若改 public，可附 `dist/machine_realtime-1.0.0.zip` 与 CHANGELOG。
- Nexus 等其它分发渠道（按需）。
