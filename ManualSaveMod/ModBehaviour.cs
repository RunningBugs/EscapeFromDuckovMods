using System;
using System.IO;
using Cysharp.Threading.Tasks;
using Duckov.UI.MainMenu;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem.Data;
using Saves;
using SodaCraft.Localizations;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ManualSaveMod
{
    public class ModBehaviour : Duckov.Modding.ModBehaviour
    {
        private static ModBehaviour active;
        private Harmony harmony;
        private Button saveButton, loadButton, manualButton;
        private Button confirmButton;
        private TextMeshProUGUI checkpointHint, continueLabel;
        private float continueFontSize;
        private string measuredCaption;
        private Vector2Int measuredScreen;
        private CanvasGroup loadGroup;
        private DateTime confirmWriteTime;
        private ContinueButton original;
        private Transform originalParent;
        private GameObject row;
        private bool saving, restoring;
        private int confirmSlot = -1;
        private float confirmUntil;

        private static string Label(string key, string fallback) =>
            ModLocalization.GetText(key, LocalizationManager.CurrentLanguage, fallback);

        private static string MainPath(int slot) =>
            Path.Combine(Application.persistentDataPath, SavesSystem.GetFilePath(slot));

        private static string ManualPath(int slot) => MainPath(slot) + ".manual";

        private static void SetText(Button button, string text)
        {
            if (button == null) return;
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = text;
        }

        private void Awake()
        {
            ModLocalization.Initialize(Path.GetDirectoryName(typeof(ModBehaviour).Assembly.Location));
        }

        private void OnEnable()
        {
            if (harmony != null) return;
            active = this;
            harmony = new Harmony("ManualSaveMod");
            harmony.PatchAll(typeof(ModBehaviour).Assembly);
            PauseMenu.onPauseMenuOff += PauseClosed;
            SavesSystem.OnSetFile += Refresh;
            SavesSystem.OnSaveDeleted += OnDeleted;
            LocalizationManager.OnSetLanguage += OnLanguageChanged;
        }

        protected override void OnAfterSetup()
        {
            // Hot enabling the mod after ContinueButton.Start should also work.
            var existing = FindObjectOfType<ContinueButton>();
            if (existing != null && manualButton == null) AddContinueButton(existing);
            if (GameManager.Paused && GameManager.PauseMenu != null)
                AddPauseButtons(GameManager.PauseMenu);
        }

        private void OnDisable()
        {
            if (active == this) active = null;
            PauseMenu.onPauseMenuOff -= PauseClosed;
            SavesSystem.OnSetFile -= Refresh;
            SavesSystem.OnSaveDeleted -= OnDeleted;
            LocalizationManager.OnSetLanguage -= OnLanguageChanged;
            if (saveButton != null) Destroy(saveButton.gameObject);
            if (loadButton != null) Destroy(loadButton.gameObject);
            if (manualButton != null) Destroy(manualButton.gameObject);
            if (row != null)
            {
                if (original != null && original.button != null && originalParent != null)
                {
                    var template = original.button.transform;
                    int index = row.transform.GetSiblingIndex();
                    template.SetParent(originalParent, false);
                    template.SetSiblingIndex(index);
                }
                Destroy(row);
            }
            saveButton = loadButton = manualButton = confirmButton = null;
            checkpointHint = continueLabel = null;
            measuredCaption = null;
            loadGroup = null;
            row = null;
            original = null;
            originalParent = null;
            confirmSlot = -1;
            harmony?.UnpatchAll(harmony.Id);
            harmony = null;
        }

        private void Update()
        {
            if (confirmSlot >= 0 && Time.unscaledTime > confirmUntil) Refresh();
        }

        private void LateUpdate()
        {
            // A horizontal row can exceed the screen on narrower displays.
            // Re-measure only the added label when its text or resolution changes.
            if (continueLabel == null || !continueLabel.isActiveAndEnabled) return;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (measuredCaption == continueLabel.text && measuredScreen == screen) return;
            measuredCaption = continueLabel.text;
            measuredScreen = screen;
            continueLabel.fontSize = continueFontSize;
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)manualButton.transform;
            var canvas = continueLabel.canvas.rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float right = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.max)).x;
            float excess = right - screen.x + 20f;
            if (excess <= 0) return;
            float width = continueLabel.preferredWidth * canvas.scaleFactor;
            if (width > 0)
                continueLabel.fontSize = Mathf.Max(continueFontSize * .5f,
                    Mathf.Floor(continueFontSize * (1f - excess / width)));
        }

        private void OnLanguageChanged(SystemLanguage _) => Refresh();

        private void PauseClosed()
        {
            if (!restoring && confirmButton == loadButton) Refresh();
        }

        private void Refresh()
        {
            confirmSlot = -1;
            confirmButton = null;
            if (!saving) SetText(saveButton, Label("save_game", "Save Game"));
            if (saveButton != null) saveButton.interactable = !saving && !restoring && LevelConfig.SaveCharacter;
            if (loadButton == null && manualButton == null) return;

            string path = ManualPath(SavesSystem.CurrentSlot);
            bool exists = File.Exists(path);
            if (loadButton != null)
            {
                loadButton.interactable = exists && !saving && !restoring;
                if (loadGroup != null) loadGroup.alpha = exists ? 1f : .55f;
                SetText(loadButton, Label("load_manual", "Load manual save"));
                if (checkpointHint != null)
                {
                    string stamp = "";
                    if (exists)
                    {
                        try { stamp = File.GetLastWriteTime(path).ToString("MM-dd HH:mm"); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                    checkpointHint.text = exists ? stamp : Label("no_manual", "No manual save yet");
                    checkpointHint.color = new Color(0.79f, 0.87f, 0.94f, .9f);
                }
            }
            if (manualButton != null)
            {
                measuredCaption = null;
                manualButton.gameObject.SetActive(exists);
                manualButton.interactable = exists && !restoring && !saving;
                SetText(manualButton, Label("manual_continue", "Continue (manual)"));
            }
        }

        private void OnDeleted()
        {
            // Do not offer an old character's checkpoint when the slot is reused.
            try { ManualFiles.ArchiveDeletedSlot(ManualPath(SavesSystem.CurrentSlot)); }
            catch (Exception ex) { Debug.LogError($"[ManualSaveMod] Could not archive checkpoint: {ex}"); }
            Refresh();
        }

        private static long ValidateCheckpoint(string path)
        {
            // Read an isolated ES3 file, leaving the active slot cache untouched.
            var file = new ES3File(path, new ES3Settings { location = ES3.Location.File });
            long stamp = file.Load<long>("SaveTime");
            if (stamp == 0 || !file.Load<bool>("IsOldGame"))
                throw new InvalidDataException("Missing or incomplete save metadata.");
            DateTime.FromBinary(stamp);
            var character = file.Load<ItemTreeData>("Item/" + LevelManager.MainCharacterItemSaveKey);
            if (character?.entries == null || character.RootData == null)
                throw new InvalidDataException("The checkpoint has no player character.");
            return stamp;
        }

        private static void CheckSlot(int slot)
        {
            if (slot != SavesSystem.CurrentSlot || SavesSystem.IsSaving || SceneLoader.IsSceneLoading)
                throw new InvalidOperationException("Slot has changed or is busy.");
        }

        private async UniTaskVoid SaveAsync()
        {
            if (saving || restoring || active != this) return;
            saving = true;
            Refresh();
            var button = saveButton;
            if (button != null) button.interactable = false;
            try
            {
                int slot = SavesSystem.CurrentSlot;
                CheckSlot(slot);
                if (!LevelManager.LevelInited || CharacterMainControl.Main == null || !LevelConfig.SaveCharacter)
                    throw new InvalidOperationException("Character saving is unavailable in this scene.");

                SetText(button, Label("saving", "Saving..."));
                LevelManager.Instance.SaveMainCharacter();
                SavesSystem.CollectSaveData();
                CheckSlot(slot);
                SavesSystem.SaveFile();
                float deadline = Time.realtimeSinceStartup + 5f;
                while (SavesSystem.IsSaving && Time.realtimeSinceStartup < deadline)
                    await UniTask.Yield();
                if (active != this) return;
                CheckSlot(slot);
                long stamp = SavesSystem.Load<long>("SaveTime");
                ManualFiles.ReplaceWithCopy(MainPath(slot), ManualPath(slot), staged =>
                {
                    if (ValidateCheckpoint(staged) != stamp)
                        throw new InvalidDataException("Disk and cached saves do not match.");
                });
                SavesSystem.CreateIndexedBackup();
                Refresh();
                SetText(button, Label("saved", "Saved!"));
                await UniTask.WaitForSeconds(1.5f, ignoreTimeScale: true);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ManualSaveMod] Could not save: {ex}");
                SetText(button, Label("error", "Error!"));
                await UniTask.WaitForSeconds(2f, ignoreTimeScale: true);
            }
            finally
            {
                saving = false;
                if (active == this) Refresh();
            }
        }

        private void RequestRestore(Button button)
        {
            if (active != this || restoring || saving || button == null || !button.interactable) return;
            int slot = SavesSystem.CurrentSlot;
            string path = ManualPath(slot);
            if (!File.Exists(path)) { Refresh(); return; }
            DateTime write;
            try { write = File.GetLastWriteTimeUtc(path); }
            catch (IOException) { Refresh(); return; }
            catch (UnauthorizedAccessException) { Refresh(); return; }

            if (confirmSlot != slot || confirmButton != button || write != confirmWriteTime ||
                Time.unscaledTime >= confirmUntil)
            {
                confirmSlot = slot;
                confirmButton = button;
                confirmWriteTime = write;
                confirmUntil = Time.unscaledTime + 5f;
                if (button == loadButton)
                {
                    SetText(button, Label("confirm_load", "Confirm load"));
                    if (checkpointHint != null)
                    {
                        checkpointHint.text = Label("load_warning", "Click again to return to base. Unsaved progress will be lost.");
                        checkpointHint.color = new Color(1f, .81f, .42f, 1f);
                    }
                }
                else SetText(button, Label("confirm_restore", "Click again to restore"));
                return;
            }
            confirmSlot = -1;
            confirmButton = null;
            RestoreAsync(slot, button, write).Forget();
        }

        private void ActivateCheckpoint(ManualFiles.StagedCopy staged, int slot)
        {
            if (slot != SavesSystem.CurrentSlot || SavesSystem.IsSaving || active != this)
                throw new InvalidOperationException("Manual checkpoint no longer belongs to this session.");
            staged.Commit(MainPath(slot) + ".before-manual");
            SavesSystem.SetFile(slot);
            GameManager.newBoot = true;
        }

        private async UniTask RestoreFromPause(ManualFiles.StagedCopy staged, int slot)
        {
            var destination = GameplayDataSettings.SceneManagement?.BaseScene;
            if (destination == null || string.IsNullOrEmpty(destination.Name))
                throw new InvalidOperationException("Base scene is unavailable.");

            bool committed = false;
            Exception failure = null;
            // In 2.3.30 NotifySaveBeforeLoadScene(false) still collects the old
            // character into the ES3 cache. Reload that cache after unloading it.
            void BeforeActivation(SceneLoadingContext context)
            {
                if (context.sceneName != destination.Name || committed || failure != null) return;
                try
                {
                    ActivateCheckpoint(staged, slot);
                    committed = true;
                }
                catch (Exception ex)
                {
                    // Never interrupt SceneLoader inside its event callback.
                    failure = ex;
                }
            }

            PauseMenu.Hide();
            SceneLoader.onBeforeSetSceneActive += BeforeActivation;
            try
            {
                await SceneLoader.Instance.LoadScene(destination, clickToConinue: false, saveToFile: false);
            }
            finally { SceneLoader.onBeforeSetSceneActive -= BeforeActivation; }
            if (failure != null) throw failure;
            if (!committed) throw new InvalidOperationException("Checkpoint activation did not complete.");
        }

        private async UniTaskVoid RestoreAsync(int slot, Button button, DateTime expectedWrite)
        {
            restoring = true;
            bool fromPause = button == loadButton;
            Refresh();
            try
            {
                CheckSlot(slot);
                if (SceneLoader.Instance == null) return;
                if (fromPause)
                {
                    if (!GameManager.Paused || !LevelManager.LevelInited) return;
                }
                else
                {
                    if (original == null) return;
                    var warning = original.modChangedWarning;
                    if (warning != null && !await warning.Check()) return;
                    if (active != this || original == null || button == null || SceneLoader.Instance == null) return;
                }
                CheckSlot(slot);
                string path = ManualPath(slot);
                if (File.GetLastWriteTimeUtc(path) != expectedWrite) return;
                using (var staged = new ManualFiles.StagedCopy(path, MainPath(slot), file =>
                {
                    SavesSystem.UpgradeSaveFileAssemblyInfo(file);
                    ValidateCheckpoint(file);
                }))
                {
                    if (fromPause) await RestoreFromPause(staged, slot);
                    else
                    {
                        ActivateCheckpoint(staged, slot);
                        await SceneLoader.Instance.LoadBaseScene();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ManualSaveMod] Restore failed: {ex}");
                string message = Label("restore_error", "Restore failed");
                SetText(button, message);
                if (fromPause && !GameManager.Paused) Duckov.UI.NotificationText.Push(message);
                await UniTask.WaitForSeconds(2f, ignoreTimeScale: true);
            }
            finally
            {
                restoring = false;
                if (active == this) Refresh();
            }
        }

        // Replacing the event removes serialized listeners as well as runtime ones.
        private static Button Clone(Button template, Transform parent, string name)
        {
            var button = Instantiate(template, parent);
            button.name = name;
            // The original Resume translator writes UI_Menu_Resume on every
            // OnEnable and language change. Only the game's own button keeps it.
            foreach (var binding in button.GetComponentsInChildren<TextLocalizor>(true))
            {
                binding.enabled = false;
                Destroy(binding);
            }
            var continueScript = button.GetComponent<ContinueButton>();
            if (continueScript != null)
            {
                continueScript.enabled = false;
                Destroy(continueScript);
            }
            button.onClick = new Button.ButtonClickedEvent();
            button.interactable = true;
            return button;
        }

        private void AddPauseButtons(PauseMenu pause)
        {
            if (saveButton != null && loadButton != null &&
                saveButton.transform.IsChildOf(pause.transform) && loadButton.transform.IsChildOf(pause.transform))
            {
                Refresh();
                return;
            }

            if (saveButton != null) Destroy(saveButton.gameObject);
            if (loadButton != null) Destroy(loadButton.gameObject);
            Button template = null;
            foreach (var b in pause.GetComponentsInChildren<Button>(true))
            {
                if (b.name == "Btn_Resume") { template = b; break; }
                var binding = b.GetComponentInChildren<TextLocalizor>(true);
                if (binding != null && binding.Key == "UI_Menu_Resume") template = b;
            }
            if (template == null || template.transform.parent == null) return;
            int index = template.transform.GetSiblingIndex() + 1;
            var parent = template.transform.parent;
            saveButton = Clone(template, parent, "SaveGameButton");
            saveButton.transform.SetSiblingIndex(index);
            saveButton.onClick.AddListener(() => SaveAsync().Forget());
            loadButton = Clone(template, parent, "LoadManualGameButton");
            loadButton.transform.SetSiblingIndex(index + 1);
            loadGroup = loadButton.GetComponent<CanvasGroup>();
            if (loadGroup == null) loadGroup = loadButton.gameObject.AddComponent<CanvasGroup>();
            loadButton.onClick.AddListener(() => RequestRestore(loadButton));
            saveButton.gameObject.SetActive(true);
            loadButton.gameObject.SetActive(true);
            CreateCheckpointHint();
            Refresh();
        }

        private void CreateCheckpointHint()
        {
            var source = loadButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (source == null) return;
            var hint = new GameObject("CheckpointHint", typeof(RectTransform), typeof(LayoutElement));
            var rect = (RectTransform)hint.transform;
            rect.SetParent(loadButton.transform, false);
            hint.GetComponent<LayoutElement>().ignoreLayout = true;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, .5f);
            rect.pivot = new Vector2(0f, .5f);
            rect.anchoredPosition = new Vector2(14f, 0f);
            rect.sizeDelta = new Vector2(620f, 44f);
            checkpointHint = hint.AddComponent<TextMeshProUGUI>();
            checkpointHint.font = source.font;
            checkpointHint.fontSize = Mathf.Max(12f, source.fontSize * .8f);
            checkpointHint.enableAutoSizing = true;
            checkpointHint.fontSizeMax = checkpointHint.fontSize;
            checkpointHint.fontSizeMin = 12f;
            checkpointHint.fontStyle = FontStyles.Normal;
            checkpointHint.alignment = TextAlignmentOptions.MidlineLeft;
            checkpointHint.raycastTarget = false;
        }

        private void AddContinueButton(ContinueButton source)
        {
            if (manualButton != null || source == null || source.button == null) return;
            var template = source.button;
            if (template.name == "ManualContinueButton") return;
            original = source;
            originalParent = template.transform.parent;
            if (originalParent == null) return;
            Transform parent = originalParent;
            if (parent.GetComponent<VerticalLayoutGroup>() != null)
            {
                row = new GameObject("ContinueRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                row.transform.SetParent(parent, false);
                row.transform.SetSiblingIndex(template.transform.GetSiblingIndex());
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = 20f;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                layout.childAlignment = TextAnchor.MiddleCenter;
                row.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                parent = row.transform;
                template.transform.SetParent(parent, false);
            }
            manualButton = Clone(template, parent, "ManualContinueButton");
            continueLabel = manualButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (continueLabel != null) continueFontSize = continueLabel.fontSize;
            manualButton.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
            manualButton.onClick.AddListener(() => RequestRestore(manualButton));
            Refresh();
        }

        [HarmonyPatch(typeof(UIPanel), "Open")]
        private static class PausePatch
        {
            private static void Postfix(UIPanel __instance)
            {
                if (active == null || !(__instance is PauseMenu pause)) return;
                try { active.AddPauseButtons(pause); }
                catch (Exception ex) { Debug.LogError($"[ManualSaveMod] Save button: {ex}"); }
            }
        }

        [HarmonyPatch(typeof(ContinueButton), "Start")]
        private static class ContinuePatch
        {
            private static void Postfix(ContinueButton __instance)
            {
                if (active == null) return;
                try { active.AddContinueButton(__instance); }
                catch (Exception ex) { Debug.LogError($"[ManualSaveMod] Continue button: {ex}"); }
            }
        }
    }
}
