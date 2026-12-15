using System;
using System.Collections;
using System.IO;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Networking;
using ChatAudioMode = NoMicAccessebility.Plugin.ChatAudioMode;

namespace NoMicAccessebility
{
    internal sealed class ChatAudioPlayback : MonoBehaviour
    {
        private const string PingFileName = "ping.mp3";

        private ConfigEntry<ChatAudioMode> mode;
        private ManualLogSource log;
        private string pingPath;
        private SpeechPlayback speech;
        private UnityWebRequest pingRequest;
        private AudioClip pingClip;
        private AudioSource pingSource;

        public void Initialize(ConfigEntry<ChatAudioMode> mode, ManualLogSource log, string pluginDirectory)
        {
            this.mode = mode;
            this.log = log;
            pingPath = Path.Combine(pluginDirectory, PingFileName);
            speech = new SpeechPlayback(log);
        }

        private IEnumerator Start()
        {
            pingRequest = UnityWebRequestMultimedia.GetAudioClip(new Uri(pingPath).AbsoluteUri, AudioType.MPEG);
            yield return pingRequest.SendWebRequest();
            using (var request = pingRequest)
            {
                pingRequest = null;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    log.LogWarning($"Unable to load {PingFileName}. {request.error}");
                    yield break;
                }

                pingClip = DownloadHandlerAudioClip.GetContent(request);
                if (pingClip == null)
                {
                    log.LogWarning($"No audio clip was decoded from {PingFileName}.");
                    yield break;
                }

                pingSource = gameObject.AddComponent<AudioSource>();
                pingSource.playOnAwake = false;
                pingSource.spatialBlend = 0f;
                log.LogInfo($"Loaded {PingFileName} ({pingClip.length:F2} seconds).");
            }
        }

        private void Update()
        {
            if (mode.Value == ChatAudioMode.TTS)
                speech.Update();
            else
                speech.Stop();
        }

        private void OnDisable()
        {
            speech?.Stop();
            StopPing();
        }

        private void OnDestroy()
        {
            pingRequest?.Dispose();
            if (pingSource != null)
                Destroy(pingSource);
            if (pingClip != null)
                Destroy(pingClip);
        }

        public void Play(string text)
        {
            if (!isActiveAndEnabled)
                return;

            if (mode.Value == ChatAudioMode.Ping && pingSource != null)
                pingSource.PlayOneShot(pingClip);
            else if (mode.Value == ChatAudioMode.TTS)
                speech.Enqueue(text);
        }

        public void StopPing()
        {
            if (pingSource != null)
                pingSource.Stop();
        }
    }
}
