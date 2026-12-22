# Manual Save Mod

A mod for "Escape from Duckov" that adds a manual save button to the pause menu.

## Features

- Adds a "Save Game" button at the top of the pause menu (ESC)
- Triggers the same autosave functionality used by the game
- Shows visual feedback when saving ("Saving..." → "Saved!")
- Multi-language support (English, Chinese, Japanese, Korean, Russian, Spanish, French, German, Portuguese)
- Available in gameplay scenes where Duckov allows character saves

## Installation

1. Copy `ManualSaveMod.dll`, `0Harmony.dll`, and `Lang.ini` to your game's mod folder
2. Typical mod folder location: `Escape from Duckov/Duckov_Data/Mods/ManualSaveMod/`
3. Launch the game and press ESC to see the new "Save Game" button

## Usage

1. Press ESC to open the pause menu
2. Click the "Save Game" button at the top of the menu
3. Wait for the "Saved!" confirmation (about 1-2 seconds)
4. Check for the saved message. A failed manual copy shows an error.

To load a checkpoint, select the slot and click **Continue (manual)** twice within five seconds. This loads the saved character at the base, as with the normal game flow. It does not recreate a raid. The pre-restore slot is retained as Save_<slot>.sav.before-manual. Deleting a slot archives its manual checkpoint separately so it will not appear on a new character.

## Customization

You can customize the button text by editing `Lang.ini`:

- The file uses INI format with sections for each text key
- Each section contains translations for different languages
- Supported keys: `save_game`, `saving`, `saved`, `error`
- Language codes follow Unity's SystemLanguage enum (e.g., `ChineseSimplified`, `Japanese`, `English`)

Example:
```ini
[save_game]
English=Save Game
ChineseSimplified=保存游戏
```

## How It Works

When you click the "Save Game" button, the mod:
1. Calls `SavesSystem.CollectSaveData()` - notifies all game systems to prepare their save data
2. Calls `SavesSystem.SaveFile()` - writes the save file to disk and creates a backup
3. Validates the staged ES3 copy and replaces the manual file only on success
4. Shows visual feedback on the button

The mod adds a manual checkpoint after the regular save.

## Technical Details

- Uses Harmony patching to inject the button into the pause menu
- Patches `UIPanel.Open()` to add the button dynamically
- Button is cloned from existing pause menu buttons to match the UI style
- Uses async/await pattern for smooth save operations without blocking the UI

## Compatibility

- Built for .NET Standard 2.1
- Requires Lib.Harmony 2.2.2 (included)
- Should be compatible with other mods

## Building from Source

```bash
dotnet build ManualSaveMod/ManualSaveMod.csproj -c Release
```

The compiled mod will be in `ManualSaveMod/ReleaseExample/ManualSaveMod/`

## License

See project root LICENSE file.