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
        private enum ChatAudioMode { TTS, Ping, Off }

        private static readonly Action<IngamePlayerSettings, bool> ShowUnappliedSettings =
            AccessTools.MethodDelegate<Action<IngamePlayerSettings, bool>>(
                AccessTools.Method(typeof(IngamePlayerSettings), "SetChangesNotAppliedTextVisible"));

        private ConfigEntry<ChatAudioMode> chatAudioMode;
        private ChatAudioMode? pendingChatAudioMode;
        private TMP_Dropdown chatAudioDropdown;

        private void LoadChatAudioMode()
        {
            // Older versions always played the ping and had a separate speech switch.
            Config.SaveOnConfigSet = false;
            var legacySpeech = Config.Bind("Text to speech", "Enabled", false);
            var initialMode = legacySpeech.Value ? ChatAudioMode.TTS : ChatAudioMode.Ping;
            chatAudioMode = Config.Bind("Chat audio", "Mode", initialMode, "Audio for incoming player chat.");
            Config.Remove(legacySpeech.Definition);
            Config.SaveOnConfigSet = true;
            Config.Save();
        }

        private void AddChatAudioRow(SettingsOption accessibilityOption)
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

        private void StageChatAudioMode(int option)
        {
            pendingChatAudioMode = (ChatAudioMode)option;
            ShowUnappliedSettings(IngamePlayerSettings.Instance, true);
        }

        private void RefreshChatAudioDropdown()
        {
            if (chatAudioDropdown != null)
                chatAudioDropdown.SetValueWithoutNotify((int)(pendingChatAudioMode ?? chatAudioMode.Value));
        }

        private void ApplyChatAudioMode(ChatAudioMode mode)
        {
            chatAudioMode.Value = mode;
            pendingChatAudioMode = null;
            if (mode != ChatAudioMode.Ping && pingSource != null)
                pingSource.Stop();
            RefreshChatAudioDropdown();
        }

        [HarmonyPatch(typeof(SettingsOption), nameof(SettingsOption.OnEnable))]
        private static class SettingsOpenedPatch
        {
            private static void Postfix(SettingsOption __instance)
            {
                if (__instance.optionType == SettingsOptionType.SpiderSafeMode && instance != null)
                    instance.AddChatAudioRow(__instance);
            }
        }

        [HarmonyPatch(typeof(IngamePlayerSettings), nameof(IngamePlayerSettings.SaveChangedSettings))]
        private static class ConfirmSettingsPatch
        {
            private static void Postfix()
            {
                if (instance != null && instance.pendingChatAudioMode.HasValue)
                    instance.ApplyChatAudioMode(instance.pendingChatAudioMode.Value);
            }
        }

        [HarmonyPatch(typeof(IngamePlayerSettings), nameof(IngamePlayerSettings.DiscardChangedSettings))]
        private static class DiscardSettingsPatch
        {
            private static void Postfix()
            {
                if (instance == null)
                    return;

                instance.pendingChatAudioMode = null;
                instance.RefreshChatAudioDropdown();
            }
        }

        [HarmonyPatch(typeof(IngamePlayerSettings), nameof(IngamePlayerSettings.ResetSettingsToDefault))]
        private static class ResetSettingsPatch
        {
            private static void Postfix()
            {
                if (instance != null)
                    instance.ApplyChatAudioMode(ChatAudioMode.Ping);
            }
        }
    }
}
