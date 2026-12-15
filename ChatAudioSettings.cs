using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NoMicAccessebility
{
    public sealed partial class Plugin
    {
        internal enum ChatAudioMode { TTS, Ping, Off }

        private static readonly Action<IngamePlayerSettings, bool> ShowUnappliedSettings =
            AccessTools.MethodDelegate<Action<IngamePlayerSettings, bool>>(
                AccessTools.Method(typeof(IngamePlayerSettings), "SetChangesNotAppliedTextVisible"));

        private static ConfigEntry<ChatAudioMode> chatAudioMode;
        private static ChatAudioMode? pendingChatAudioMode;
        private static TMP_Dropdown chatAudioDropdown;

        private static void LoadChatAudioMode(ConfigFile config)
        {
            // Older versions always played the ping and had a separate speech switch.
            config.SaveOnConfigSet = false;
            var legacySpeech = config.Bind("Text to speech", "Enabled", false);
            var initialMode = legacySpeech.Value ? ChatAudioMode.TTS : ChatAudioMode.Ping;
            chatAudioMode = config.Bind("Chat audio", "Mode", initialMode, "Audio for incoming player chat.");
            config.Remove(legacySpeech.Definition);
            config.SaveOnConfigSet = true;
            config.Save();
        }

        private static void AddChatAudioRow(SettingsOption accessibilityOption)
        {
            if (chatAudioDropdown != null)
            {
                RefreshChatAudioDropdown();
                return;
            }

            var accessibilityRow = (RectTransform)accessibilityOption.transform;
            var panel = accessibilityRow.parent;
            var template = panel.Find("MotionBlur")?.GetComponent<TMP_Dropdown>();
            var checkbox = accessibilityRow.Find("Background") as RectTransform;
            var labelTemplate = accessibilityRow.GetComponentInChildren<TextMeshProUGUI>(true);
            if (template == null || checkbox == null || labelTemplate == null)
                return;

            var rowObject = new GameObject("NoMicAccessebilityChatAudio", typeof(RectTransform));
            rowObject.SetActive(false);
            var row = (RectTransform)rowObject.transform;
            row.SetParent(panel, false);
            row.anchorMin = accessibilityRow.anchorMin;
            row.anchorMax = accessibilityRow.anchorMax;
            row.pivot = accessibilityRow.pivot;
            row.sizeDelta = accessibilityRow.sizeDelta;
            row.localScale = accessibilityRow.localScale;
            row.anchoredPosition = accessibilityRow.anchoredPosition + new Vector2(0f, -28f);

            var label = Instantiate(labelTemplate, row, false);
            label.text = "Chat audio";
            label.raycastTarget = false;

            var dropdown = Instantiate(template, row, false);
            dropdown.name = "ChatAudioDropdown";
            var originalSetting = dropdown.GetComponent<SettingsOption>();
            originalSetting.enabled = false;
            Destroy(originalSetting);
            dropdown.transform.Find("Label2")?.gameObject.SetActive(false);
            dropdown.onValueChanged = new TMP_Dropdown.DropdownEvent();
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string>(Enum.GetNames(typeof(ChatAudioMode))));

            var rect = (RectTransform)dropdown.transform;
            var width = rect.sizeDelta.x * 0.5f;
            var rightEdge = RectTransformUtility.CalculateRelativeRectTransformBounds(accessibilityRow, checkbox).max.x;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y - 6f);
            rect.anchoredPosition = new Vector2(rightEdge - width * 0.5f, 0f);

            var navigation = dropdown.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            dropdown.navigation = navigation;
            var previousButton = accessibilityOption.GetComponent<Button>();
            if (previousButton != null && previousButton.navigation.mode == Navigation.Mode.Explicit)
            {
                var previousNavigation = previousButton.navigation;
                previousNavigation.selectOnDown = dropdown;
                previousButton.navigation = previousNavigation;
            }

            chatAudioDropdown = dropdown;
            RefreshChatAudioDropdown();
            dropdown.onValueChanged.AddListener(StageChatAudioMode);
            rowObject.SetActive(true);
        }

        private static void StageChatAudioMode(int option)
        {
            pendingChatAudioMode = (ChatAudioMode)option;
            ShowUnappliedSettings(IngamePlayerSettings.Instance, true);
        }

        private static void RefreshChatAudioDropdown()
        {
            if (chatAudioDropdown != null)
                chatAudioDropdown.SetValueWithoutNotify((int)(pendingChatAudioMode ?? chatAudioMode.Value));
        }

        private static void ApplyChatAudioMode(ChatAudioMode mode)
        {
            chatAudioMode.Value = mode;
            pendingChatAudioMode = null;
            var hud = HUDManager.Instance;
            if (mode != ChatAudioMode.Ping && hud != null && hud.TryGetComponent<ChatAudioPlayback>(out var playback))
                playback.StopPing();
            RefreshChatAudioDropdown();
        }

        [HarmonyPatch(typeof(SettingsOption), nameof(SettingsOption.OnEnable))]
        private static class SettingsOpenedPatch
        {
            private static void Postfix(SettingsOption __instance)
            {
                if (__instance.optionType == SettingsOptionType.SpiderSafeMode)
                    AddChatAudioRow(__instance);
            }
        }

        [HarmonyPatch(typeof(IngamePlayerSettings), nameof(IngamePlayerSettings.SaveChangedSettings))]
        private static class ConfirmSettingsPatch
        {
            private static void Postfix()
            {
                if (pendingChatAudioMode.HasValue)
                    ApplyChatAudioMode(pendingChatAudioMode.Value);
            }
        }

        [HarmonyPatch(typeof(IngamePlayerSettings), nameof(IngamePlayerSettings.DiscardChangedSettings))]
        private static class DiscardSettingsPatch
        {
            private static void Postfix()
            {
                pendingChatAudioMode = null;
                RefreshChatAudioDropdown();
            }
        }

        [HarmonyPatch(typeof(IngamePlayerSettings), nameof(IngamePlayerSettings.ResetSettingsToDefault))]
        private static class ResetSettingsPatch
        {
            private static void Postfix()
            {
                ApplyChatAudioMode(ChatAudioMode.Ping);
            }
        }
    }
}
