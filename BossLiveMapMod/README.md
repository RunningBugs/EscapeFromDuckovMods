# BossLiveMapMod

## 两种地图

新用户按 M 后看到经典界面。地图右上角的 **新版地图** 默认关闭。点击开关即可切换，选择保存在本机，重启和换存档后仍然生效。只有当前选择的地图引擎参与更新。

新版第一次开启时读取当前经典版的标记、小怪、实时位置、附近、名称、名单、透明度和字号设置。之后两套界面独立保存这些选项。关闭新版会恢复之前的经典版设置。

### 新版地图怎么用

在新版地图左上角点 **齿轮**，开启 **物品地图**。左上角会出现一个圆角分段按钮，第一次开启时直接显示物品地图。之后会记住上次选中的一侧。关闭物品地图后回到怪物视图，分段按钮随之隐藏。

- **左侧 · 怪物地图** 显示怪物和可折叠的 Boss 名单。实时位置开启时，名单右侧显示与玩家的距离。点击名单标题可临时折叠。默认只显示角色，如需同时看物品，可在物品追踪页开启 **怪物地图也显示物品**。
- **右侧 · 物品地图** 只显示物品，收起怪物图标与名单。下方显示匹配数和品质范围。点击地面、怪物、箱子三个来源可独立切换，点品质范围可直接编辑。数量按同一来源位置的不同物品类型统计，堆叠数量不重复计入。
- 分段按钮只切换视图。点旁边的 **筛选** 打开当前一侧的筛选器，齿轮可随时访问地图设置、怪物筛选、物品追踪与品质配色。经典版沿用原界面，没有新增图层。

- **齿轮** 打开地图设置，集中调整 Boss、小怪、附近 100 米、标记、名单、实时位置、名称避让、透明度与字号。**显示武器与子弹** 和 **物品地图** 初始均关闭，已有配置升级后也不会自动打开。
- **图标阴影** 位于左上角齿轮 → **地图设置** → **地图样式**，默认关闭。开启后，怪物标记、头像和全身像，以及武器、弹药和物品图标都会加上经典风格的柔和黑色阴影。阴影跟随图标不透明度，独立于游戏的全局 UI 阴影选项。切回经典版不改变原有外观。设置跨地图与存档保存。
- **怪物筛选** 控制角色图标。可按本图、全部、已调整、Boss 或小怪缩小范围，搜索名称或角色代号。选中一行后可显示或隐藏该类型、设为自动分类、Boss 或小怪，以及选择自动图标、游戏徽章、透明头像、全身像或地图符号。自动分类沿用各实例的游戏分类。同一类型含不同变体时会显示“混合”。头像不可用时暂用普通符号。
- **物品追踪** 控制物品图标。地面、怪物、箱子三项可独立启用。调节最低与最高品质，两端都算入，初始均为大红。可按物品名、代号或数字 ID 搜索，多个词用空格分隔。完整匹配优先。**随品质** 使用所选范围，**始终** 忽略范围，**隐藏** 排除该物品。三种规则都服从追踪总开关和来源开关。搜索仅过滤设置列表。
- 编辑搜索框时，第一次 Esc 结束输入，再按 Esc 关闭设置。点击 **完成** 返回地图。设置自动保存。**恢复此项** 仅清除选中怪物的规则。地图设置中的 **恢复经典版默认值** 须再次确认，会清空新版怪物和物品规则，再读入经典版设置。

#### 武器、弹种与品质

开启武器显示后，已显示的怪物优先使用手持武器图标。未持武器时依次读取主武器、副武器、近战槽。近战只显示武器。枪旁的小图标优先显示弹匣里的实际弹种，空枪仅在背包有同口径备弹时显示子弹。武器、弹药、追踪物品各按自身品质描边。悬停查看名称、来源、品质与物品 ID。没有武器时仍用原角色图标。关闭后恢复之前的自定义选择。

#### 品质配色

打开 **新版地图 → 齿轮 → 品质配色**。地图始终用自己的七档规则判断物品等级，只读取内置色表和本机保存的配色。第三方品质插件的安装、启用或停用都不参与计算。

1. 在左侧选择要修改的品质。下方色相条选色，中间取色板横向调饱和度、纵向调亮度。也可以点常用色，或输入六位十六进制 RGB（如 `#00ECAB`，可省略 `#`）。
2. 右侧用同一档颜色预览武器、子弹和物品的描边。实际地图按各自的物品等级着色。拖动时先显示预览，松手后应用到地图。合法色值会自动保存，不完整的输入不会覆盖之前的颜色。
3. **恢复此档默认色** 只重置选中的一档。**恢复全部默认色** 再点一次确认，只重置颜色。地图设置中的 **恢复经典版默认值** 保留自定义颜色。

配色不改变等级名称、物品分类、追踪范围或掉落。描边透明度仍由地图设置控制。深色文字在深色背景上会适当提亮。物品列表、品质滑块、地图提示及范围色点都遵循所选配色。经典版不读取新版配色来改变外观。

| 等级 | 配置键 | 内置 RGB |
|---|---|---|
| 白 | White | `#FFFFFF` |
| 绿 | Green | `#7CFF7C` |
| 蓝 | Blue | `#7CD5FF` |
| 紫 | Purple | `#D0ACFF` |
| 金 | Gold | `#FFDC24` |
| 浅红 | LightRed | `#FF5858` |
| 大红 | Red | `#BB0000` |

`preferences.json` 的 `QualityColors` 仅记录改过的档位。例如，仅把大红档改为青绿色时，该字段的值为 `{"Red":"#00ECAB"}`。没有此字段的旧配置自动沿用内置配色。请优先在界面中编辑，保留其他字段。

#### 追踪范围

- 能单独关闭怪物图标，仅看物品。怪物的显示规则和物品的显示规则各自生效。同一地点的相同物品类型只计一次，已显示的枪弹不会重复画。多种匹配会先显示品质较高的三种，指针移上去展开其余图标。
- 只标记已生成的地面拾取物、存活怪物的装备与背包，以及已有实际库存的箱子和掉落箱。箱子没打开也可以显示已生成物品。地图不会创建仓库、调用掉落生成、鉴定物品或修改已搜索状态。玩家背包、装备及其内部物品、宠物背包和基地仓库不参与追踪，也不计入“本图”数量。即使设为“始终”，也只会标出场景中同类物品的其他实例。丢在脚边的物品仍能标记。
- 物品标记按当前分区显示。地面物品使用拾取对象的位置，箱内物品使用箱子位置。身上物品跟随怪物的采样位置，同时显示武器时在角色图标上方排开。若只需物品和装备，可关闭名称。普通小怪的“附近”沿用 100 米范围，只作用于怪物图层。

### 风暴区与多分区地图

经典版和新版只显示当前分区及共用角色的标记和名单。切换分区会清除上一个分区的临时记录，保留同一分区内因距离而休眠的目标。若传送时一直开着地图，抵达后会按当前分区刷新底图并重新定位玩家。平时拖动或缩放不会触发重新居中。

风暴区 B0 的三个小 Boss 和“口口口口”在相应区域触发后才生成。地图不预报出生点，已经生成但因距离休眠的角色仍可显示。

角色的图标、分类、可见性和按物品 ID 保存的规则在各分区之间共用。实时位置开关只决定同一分区内是否跟踪移动，不会把上一个分区的位置带进来。

### 配置与迁移

个人配置在游戏的 `Application.persistentDataPath/ModConfigs/BossLiveMapMod/` 下。Windows 通常位于 `%USERPROFILE%\AppData\LocalLow\TeamSoda\Duckov\ModConfigs\BossLiveMapMod`，Proton 位于游戏前缀内相同的 Windows 目录。配置由同一系统用户下的地图和存档共用，无跨设备同步功能。

| 文件 | 内容 |
|---|---|
| `config.ini` | 经典版选项和共用的高价值物品阈值 |
| `special_presets.txt` | 经典版及新版的特别关注预设，每行一个预设名 |
| `preferences.json` | 版本选择、新版显示与来源设置、按名称键保存的角色规则、品质配色、品质区间和按物品 ID 保存的显示规则 |
| `preferences.json.bak` | 上一次成功替换时保留的偏好备份 |

在目标文件不存在时，首次运行会导入原安装目录中仍存在的 INI 与特别关注列表，已有目标文件不会被替换。升级前请先备份旧配置，已被之前更新覆盖的文件无法自动找回。新版按游戏名称键共享规则，例如不同地图的雇佣兵都使用 `Cname_Usec`。缺少名称键时使用预设名。用游戏提供的名称键可以避开切换界面语言带来的文本变化。

### 安装和构建

仅启用一份同名 MOD。安装包中包含 `BossLiveMapMod.dll`、`Lang.ini`、`info.ini`、`preview.png`。不要把本机的配置、调试文件或备份打进分发包。地图使用游戏自带的 Newtonsoft.Json 和 LeTai.TrueShadow，玩家无需安装额外插件。

按仓库 [BUILD.md](../BUILD.md) 准备 Duckov 2.3.30 的游戏程序集。构建前退出使用目标 ReleaseExample 目录的游戏进程。

```bash
dotnet build BossLiveMapMod/BossLiveMapMod.csproj -c Release
dotnet run --project checks/map/MapTests.csproj -c Release -f net10.0
```

## Quick start

Press M and enable **New map** in the top right. The classic map remains the default. Open the gear for display settings. **Weapons and ammo** and **Item map** both start off, including on upgrade.

- **Settings → Appearance → Icon shadows** adds soft black shadows to map symbols, character pictures, weapons, ammunition and loot. It starts off, follows pin opacity, and leaves the classic view and the game’s global UI settings unchanged.
- Enable **Item map** in Settings for a rounded two-way switch. The left side shows actors and the right side shows items. **Filter** opens the active tab. **Actors** supports character search, roles, visibility and icon choices. A weapon icon temporarily replaces the selected appearance. Guns show their own outline plus a separate ammo icon. Loaded rounds take priority over compatible reserves. Melee weapons show no ammo.
- **Items** hides actors and provides quick source controls. Use **Filter** to choose tiers, individual item rules and the optional overlay for the actor map. Set both ends of the inclusive range. The default is the highest red tier only. Search by name, key or ID. **Tier** follows the sliders, **Always** bypasses the range and **Hide** excludes the type. The source and tracking switches still apply. Hover for details and to expand a stack.
- Ground pickups, equipment and items carried by enemies, and existing container contents are supported. Unopened containers are read without generating loot or revealing inspection state to the game. Unspawned characters and ungenerated items are never predicted. Personal gear, nested contents, the pet inventory and base storage are excluded from pins and local counts, even for Always rules. Other copies of the same item remain visible.
- Open the gear and choose **Tier colours** to edit each of the seven built-in tiers with the colour picker, quick swatches or six-digit hex RGB. The map uses its own grading rules and your saved colours exclusively. Restoring one tier or all colours does not affect filters. Colour choices never change the tier of an item. Settings are saved across maps and local save slots. **Restore classic defaults** clears custom character and item rules after confirmation.
