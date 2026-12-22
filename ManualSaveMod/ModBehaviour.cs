using System;
using System.IO;
using Cysharp.Threading.Tasks;
using Duckov.UI.MainMenu;
using HarmonyLib;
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
        private Button saveButton, manualButton;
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
            SavesSystem.OnSetFile += Refresh;
            SavesSystem.OnSaveDeleted += OnDeleted;
            LocalizationManager.OnSetLanguage += OnLanguageChanged;
        }

        protected override void OnAfterSetup()
        {
            // Hot enabling the mod after ContinueButton.Start should also work.
            var existing = FindObjectOfType<ContinueButton>();
            if (existing != null && manualButton == null) AddContinueButton(existing);
        }

        private void OnDisable()
        {
            if (active == this) active = null;
            SavesSystem.OnSetFile -= Refresh;
            SavesSystem.OnSaveDeleted -= OnDeleted;
            LocalizationManager.OnSetLanguage -= OnLanguageChanged;
            if (saveButton != null) Destroy(saveButton.gameObject);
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
            saveButton = manualButton = null;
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

        private void OnLanguageChanged(SystemLanguage _) => Refresh();

        private void Refresh()
        {
            confirmSlot = -1;
            if (!saving) SetText(saveButton, Label("save_game", "Save Game"));
            if (manualButton == null) return;
            manualButton.gameObject.SetActive(File.Exists(ManualPath(SavesSystem.CurrentSlot)));
            SetText(manualButton, Label("manual_continue", "Continue (manual)"));
        }

        private void OnDeleted()
        {
            // Do not offer an old character's checkpoint when the slot is reused.
            try { ManualFiles.ArchiveDeletedSlot(ManualPath(SavesSystem.CurrentSlot)); }
            catch (Exception ex) { Debug.LogError($"[ManualSaveMod] Could not archive checkpoint: {ex}"); }
            Refresh();
        }

        private static long ReadTimestamp(string path)
        {
            var disk = new ES3Settings { location = ES3.Location.File };
            long stamp = ES3.Load<long>("SaveTime", path, disk);
            if (stamp == 0 || !ES3.Load<bool>("IsOldGame", path, disk))
                throw new InvalidDataException("Missing or incomplete save metadata.");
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
                    if (ReadTimestamp(staged) != stamp)
                        throw new InvalidDataException("Disk and cached saves do not match.");
                });
                SavesSystem.CreateIndexedBackup();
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
                if (button != null && active == this)
                {
                    button.interactable = true;
                    SetText(button, Label("save_game", "Save Game"));
                }
            }
        }

        private void RequestRestore()
        {
            if (active != this || restoring || saving) return;
            int slot = SavesSystem.CurrentSlot;
            if (confirmSlot != slot || Time.unscaledTime > confirmUntil)
            {
                confirmSlot = slot;
                confirmUntil = Time.unscaledTime + 5f;
                SetText(manualButton, Label("confirm_restore", "Click again to restore"));
                return;
            }
            confirmSlot = -1;
            RestoreAsync(slot).Forget();
        }

        private async UniTaskVoid RestoreAsync(int slot)
        {
            restoring = true;
            var button = manualButton;
            if (button != null) button.interactable = false;
            try
            {
                CheckSlot(slot);
                if (original == null || SceneLoader.Instance == null) return;
                var warning = original.modChangedWarning;
                if (warning != null && !await warning.Check()) return;
                if (active != this || original == null || button == null || SceneLoader.Instance == null) return;
                CheckSlot(slot);
                string main = MainPath(slot);
                // Upgrade and validate a staging file only. File.Replace retains the
                // pre-restore slot, including saves newer than the manual checkpoint.
                ManualFiles.ReplaceWithCopy(ManualPath(slot), main, staged =>
                {
                    SavesSystem.UpgradeSaveFileAssemblyInfo(staged);
                    ReadTimestamp(staged);
                }, main + ".before-manual");
                SavesSystem.SetFile(slot);
                GameManager.newBoot = true;
                await SceneLoader.Instance.LoadBaseScene();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ManualSaveMod] Restore failed: {ex}");
                SetText(button, Label("restore_error", "Restore failed"));
                await UniTask.WaitForSeconds(2f, ignoreTimeScale: true);
            }
            finally
            {
                restoring = false;
                if (active == this && button != null)
                {
                    button.interactable = true;
                    Refresh();
                }
            }
        }

        // Replacing the event removes serialized listeners as well as runtime ones.
        private static Button Clone(Button template, Transform parent, string name)
        {
            var button = Instantiate(template, parent);
            button.name = name;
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

        private void AddSaveButton(PauseMenu pause)
        {
            if (saveButton != null && saveButton.transform.IsChildOf(pause.transform)) return;
            if (saveButton != null) Destroy(saveButton.gameObject);
            var root = pause.transform.Find("Content") ?? pause.transform.Find("Buttons") ?? pause.transform;
            var template = root.GetComponentInChildren<Button>(true);
            if (template == null || template.transform.parent == null) return;
            saveButton = Clone(template, template.transform.parent, "SaveGameButton");
            saveButton.transform.SetSiblingIndex(1);
            saveButton.onClick.AddListener(() => SaveAsync().Forget());
            saveButton.gameObject.SetActive(true);
            Refresh();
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
            manualButton.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
            manualButton.onClick.AddListener(RequestRestore);
            Refresh();
        }

        [HarmonyPatch(typeof(UIPanel), "Open")]
        private static class PausePatch
        {
            private static void Postfix(UIPanel __instance)
            {
                if (active == null || !(__instance is PauseMenu pause)) return;
                try { active.AddSaveButton(pause); }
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
