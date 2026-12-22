# Manual Save Mod

在《逃离鸭科夫》里按 Esc，点击 **保存游戏** 为当前栏位创建一份手动存档。**手动读档** 旁显示这份存档在本机的写入时间。点击后请先阅读提示，再在 5 秒内点一次确认。按 Esc 或等提示消失即可取消。

读档会让角色带着存档中的物品和进度回到基地。未保存的进度会丢失，外出场景和敌人的状态不会重现。主菜单也可以选择对应栏位，再点两次 **从最新手动档继续**。

## In game

- Open the pause menu with Esc. **Save Game** is available where the game permits character saves. Wait for **Saved!** before leaving.
- **Load manual save** is dimmed when the selected slot has no checkpoint. Otherwise, the adjacent time is the checkpoint file's local modification time.
- Click once to preview the warning. Click again within five seconds to load the checkpoint and return to base. Esc, a timeout or a slot change cancels the request. A new checkpoint requires fresh confirmation.
- To restore from the title screen, select the slot and choose **Continue (manual)**. Confirm within five seconds. The ordinary Continue button still loads the current game.

Loading discards progress made since the checkpoint. The character returns to base. Raid locations, enemies and world state are not replayed.

## Files and recovery

The mod keeps one checkpoint per slot in the game's Saves folder.

| File | Contents |
| --- | --- |
| `Save_<slot>.sav` | Current game save |
| `Save_<slot>.sav.manual` | Last successful manual checkpoint |
| `Save_<slot>.sav.before-manual` | Most recent on-disk save immediately before a restore |
| `Save_<slot>.sav.manual.deleted-<id>` | Checkpoint archived when a slot was cleared |

For recovery, quit the game and make a separate copy of the whole Saves folder before replacing a slot file. The recovery copy contains the last state written to disk. It cannot preserve changes the game has not yet saved. Each successful restore replaces the previous recovery copy.

## Implementation

Pause controls use the game's Resume style with independent click handlers and labels. The cloned buttons drop the original localization component to prevent **Resume** from replacing their captions on the next open. Edit `Lang.ini` for translated labels.

Saving collects the current character and game data, writes the normal save and validates a staged ES3 copy before replacing the manual checkpoint. Restoration checks the metadata and player record before leaving the level. For a pause-menu restore, Duckov 2.3.30 still collects the outgoing character in memory during scene changes. The mod replaces the slot and resets the cache just before the base scene becomes active, after the old scene has unloaded.

## Install and build

Copy the complete ManualSaveMod folder to Duckov_Data/Mods. Enable only one copy of the mod. The package includes Harmony 2.2.2. Build against Duckov 2.3.30 as described in [BUILD.md](../BUILD.md).

```bash
dotnet build ManualSaveMod/ManualSaveMod.csproj -c Release
dotnet run --project checks/save/SaveTests.csproj -c Release -f net10.0
```

The build updates ManualSaveMod/ReleaseExample/ManualSaveMod. See the repository license.
