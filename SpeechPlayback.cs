using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Logging;

namespace NoMicAccessebility
{
    internal sealed class SpeechPlayback
    {
        private const int QueueCapacity = 8;
        private const string Ready = "ready";

        private const string SpeechWorker = @"
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName System.Speech
$speaker = [System.Speech.Synthesis.SpeechSynthesizer]::new()
try {
    $speaker.SelectVoice('Microsoft David Desktop')
    $speaker.Rate = 2
    $speaker.SetOutputToDefaultAudioDevice()
    [Console]::WriteLine('ready')
    while ($null -ne ($text = [Console]::ReadLine())) {
        $speaker.Speak($text)
        [Console]::WriteLine('ready')
    }
} finally {
    $speaker.Dispose()
}";

        private static readonly Regex Formatting = new Regex(@"<[^<>]*>|\s+");

        private readonly ManualLogSource logger;
        private readonly Queue<string> queue = new Queue<string>(QueueCapacity);
        private Process process;
        private StreamWriter input;
        private volatile bool ready;

        public SpeechPlayback(ManualLogSource logger)
        {
            this.logger = logger;
        }

        public void Enqueue(string text)
        {
            // Keep formatting and line breaks out of the plain-text speech stream.
            var cleanText = Formatting.Replace(text, match => match.Value[0] == '<' ? "" : " ").Trim();
            if (cleanText.Length == 0)
                return;

            if (queue.Count == QueueCapacity)
                queue.Dequeue();
            queue.Enqueue(cleanText);
        }

        public void Update()
        {
            if (process != null && process.HasExited)
            {
                logger.LogWarning($"Windows speech stopped with exit code {process.ExitCode}.");
                Stop();
            }
            if (queue.Count == 0)
                return;

            try
            {
                if (process == null)
                    Start();
                if (!ready)
                    return;

                ready = false;
                input.WriteLine(queue.Dequeue());
            }
            catch (Exception error)
            {
                logger.LogWarning($"Unable to read chat aloud. {error.Message}");
                Stop();
            }
        }

        public void Stop()
        {
            queue.Clear();
            if (process == null)
                return;

            var worker = process;
            process = null;
            ready = false;
            if (!worker.HasExited)
            {
                try { worker.Kill(); }
                catch (InvalidOperationException) { }
            }

            input = null;
            worker.Dispose();
        }

        private void Start()
        {
            var worker = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments = "-NoLogo -NoProfile -NonInteractive -Command \"" + SpeechWorker + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            worker.OutputDataReceived += (sender, args) =>
            {
                if (ReferenceEquals(process, sender) && args.Data == Ready)
                    ready = true;
            };
            worker.ErrorDataReceived += (_, args) =>
            {
                if (!string.IsNullOrWhiteSpace(args.Data))
                    logger.LogWarning(args.Data);
            };

            try { worker.Start(); }
            catch
            {
                worker.Dispose();
                throw;
            }

            process = worker;
            input = new StreamWriter(worker.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true };
            worker.BeginErrorReadLine();
            worker.BeginOutputReadLine();
        }
    }
}
