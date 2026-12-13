using System.Collections.Generic;
using UnityEngine;

namespace FactoryZones
{
    /// <summary>The one connection to the data feed and the history received over it, shared by all zones.</summary>
    internal sealed class TelemetryFeed : System.IDisposable
    {
        /// <summary>Set this environment variable to read from another simulator.</summary>
        private const string UrlVariable = "FACTORY_FEED_URL";
        private const string DefaultUrl = "ws://127.0.0.1:8765";
        private const float SilenceSeconds = 5f;

        private readonly TelemetrySocket socket =
            new TelemetrySocket(System.Environment.GetEnvironmentVariable(UrlVariable) ?? DefaultUrl);
        private readonly List<TelemetryFrame> frames = new List<TelemetryFrame>();
        private float silence;
        private bool warnedOutdated;

        public IReadOnlyList<TelemetryFrame> Frames => frames;
        public LinkState Link { get; private set; } = LinkState.Waiting;

        /// <summary>Raised when the simulator has worked a scenario out.</summary>
        public event System.Action<WhatIfAnswer> Answered;

        /// <summary>Asks the simulator to work a scenario out. Lost if there is no connection.</summary>
        public void Ask(WhatIfRequest request) => socket.Send(JsonUtility.ToJson(request));

        /// <summary>Takes in new messages. Returns true when the data or the link state has changed.</summary>
        public bool Pump(float seconds)
        {
            bool received = false;
            while (socket.TryReceive(out string json))
            {
                TelemetryMessage message = JsonUtility.FromJson<TelemetryMessage>(json);
                if (message?.type == "whatif")
                {
                    Answered?.Invoke(message.whatif);
                    continue;
                }

                if (message?.frames == null || message.frames.Length == 0) continue;
                if (!Complete(message.frames[0]))
                {
                    if (!warnedOutdated)
                        Debug.LogWarning("The running simulator is older than this project. Restart it.");
                    warnedOutdated = true;
                    continue;
                }

                if (message.type == "history") frames.Clear();
                frames.AddRange(message.frames);
                received = true;
            }

            if (received)
            {
                silence = 0f;
                Link = LinkState.Live;
                return true;
            }

            silence += seconds;
            if (Link != LinkState.Live || silence < SilenceSeconds) return false;
            Link = LinkState.NoSignal;
            return true;
        }

        // JsonUtility leaves sections an older simulator does not send empty.
        private static bool Complete(TelemetryFrame frame) =>
            frame.assembly?.cells is { Length: > 0 } && frame.quality?.cmm?.features is { Length: > 0 }
            && frame.packaging?.tables is { Length: > 0 }
            && frame.warehouse?.forklifts is { Length: > 0 }
            && !string.IsNullOrEmpty(frame.dispatch?.truck?.state)
            && frame.utilities?.panels is { Length: > 0 }
            && frame.office?.desks is { Length: > 0 };

        public void Dispose() => socket.Dispose();
    }
}
