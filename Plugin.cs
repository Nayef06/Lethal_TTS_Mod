using System;
using System.Collections;
using System.IO;
using BepInEx;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace NoMicAccessebility
{
    [BepInPlugin(PluginId, "NoMicAccessebility", "1.3.0")]
    [BepInProcess("Lethal Company.exe")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        private const string PluginId = "nayef.lethalcompany.nomicaccessebility";
        private const string TestMessagePrefix = "[NoMicAccessebility TTS test] ";
        private const string TestButtonName = "NoMicAccessebilityTestButton";
        private const string PingFileName = "ping.mp3";

        private static Plugin instance;
        private SpeechPlayback speech;
        private AudioSource pingSource;
        private Harmony harmony;
        private int testMessageNumber;

        private void Awake()
        {
            LoadChatAudioMode();
            instance = this;
            speech = new SpeechPlayback(Logger);
            harmony = new Harmony(PluginId);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        private IEnumerator Start()
        {
            var path = Path.Combine(Path.GetDirectoryName(Info.Location), PingFileName);
            using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.MPEG))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Logger.LogWarning($"Unable to load {PingFileName}. {request.error}");
                    yield break;
                }

                var clip = DownloadHandlerAudioClip.GetContent(request);
                if (clip == null)
                {
                    Logger.LogWarning($"No audio clip was decoded from {PingFileName}.");
                    yield break;
                }

                pingSource = gameObject.AddComponent<AudioSource>();
                pingSource.playOnAwake = false;
                pingSource.spatialBlend = 0f;
                pingSource.clip = clip;
                Logger.LogInfo($"Loaded {PingFileName} ({clip.length:F2} seconds).");
            }
        }

        private void Update()
        {
            if (chatAudioMode.Value != ChatAudioMode.TTS || HUDManager.Instance == null)
                speech.Stop();
            else
                speech.Update();
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            speech?.Stop();
            if (pingSource != null)
            {
                Destroy(pingSource.clip);
                Destroy(pingSource);
            }
            instance = null;
        }

        private void PlayChatAudio(string text)
        {
            if (chatAudioMode.Value == ChatAudioMode.Ping && pingSource != null)
                pingSource.PlayOneShot(pingSource.clip);
            else if (chatAudioMode.Value == ChatAudioMode.TTS)
                speech.Enqueue(text);
        }

        private void SendTestMessage()
        {
            var hud = HUDManager.Instance;
            if (hud != null && hud.IsSpawned && hud.IsHost)
                hud.AddTextToChatOnServer(TestMessagePrefix + ++testMessageNumber);
        }

        [HarmonyPatch(typeof(HUDManager), "AddChatMessage", typeof(string), typeof(string), typeof(int), typeof(bool))]
        private static class ChatMessagePatch
        {
            private static void Prefix(HUDManager __instance, out string __state)
            {
                __state = LastChatEntry(__instance);
            }

            private static void Postfix(HUDManager __instance, string chatMessage, string nameOfUserWhoTyped,
                int playerWhoSent, string __state)
            {
                // The history can stay the same size when a new entry replaces the oldest one.
                if (instance == null || ReferenceEquals(__state, LastChatEntry(__instance)) ||
                    string.IsNullOrWhiteSpace(chatMessage))
                    return;

                if (playerWhoSent == -1 && string.IsNullOrEmpty(nameOfUserWhoTyped) &&
                    chatMessage.StartsWith(TestMessagePrefix, StringComparison.Ordinal))
                {
                    instance.Logger.LogInfo("Server chat audio test message received.");
                    instance.PlayChatAudio("This is a text to speech test from the server.");
                    return;
                }

                var network = GameNetworkManager.Instance;
                var localPlayer = network != null ? network.localPlayerController : null;
                if (playerWhoSent < 0 || localPlayer == null || (ulong)playerWhoSent == localPlayer.playerClientId)
                    return;

                instance.PlayChatAudio(chatMessage);
            }

            private static string LastChatEntry(HUDManager hud)
            {
                var history = hud.ChatMessageHistory;
                return history != null && history.Count > 0 ? history[history.Count - 1] : null;
            }
        }

        [HarmonyPatch(typeof(QuickMenuManager), nameof(QuickMenuManager.OpenQuickMenu))]
        private static class QuickMenuPatch
        {
            private static void Postfix(QuickMenuManager __instance)
            {
                var hud = HUDManager.Instance;
                var panel = __instance.mainButtonsPanel;
                if (instance == null || hud == null || !hud.IsSpawned || !hud.IsHost || panel == null ||
                    panel.transform.Find(TestButtonName) != null)
                    return;

                var buttonObject = new GameObject(TestButtonName, typeof(RectTransform), typeof(Image), typeof(Button));
                var buttonRect = (RectTransform)buttonObject.transform;
                buttonRect.SetParent(panel.transform, false);
                buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0, 1);
                buttonRect.pivot = new Vector2(0, 1);
                buttonRect.anchoredPosition = new Vector2(16, -16);
                buttonRect.sizeDelta = new Vector2(192, 32);

                var image = buttonObject.GetComponent<Image>();
                image.color = new Color(0.30f, 0.17f, 0.09f, 0.98f);
                var button = buttonObject.GetComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(instance.SendTestMessage);

                var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>();
                label.rectTransform.SetParent(buttonRect, false);
                label.rectTransform.anchorMin = Vector2.zero;
                label.rectTransform.anchorMax = Vector2.one;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                if (__instance.interactTipText != null)
                    label.font = __instance.interactTipText.font;
                label.fontSize = 16;
                label.alignment = TextAlignmentOptions.Center;
                label.color = new Color(1f, 0.86f, 0.64f);
                label.raycastTarget = false;
                label.text = "Send TTS test message";
            }
        }
    }
}
