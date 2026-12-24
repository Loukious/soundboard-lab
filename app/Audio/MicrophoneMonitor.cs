using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace SoundboardLab.Audio;

// Keeps the selected microphones open so their effects graph can mix playback.
// Opening an endpoint can take hundreds of milliseconds and closing one joins its
// capture thread, so both run on a worker. The gate preserves request order: a
// stop issued while a device is opening closes it afterwards.
internal sealed class MicrophoneMonitor
{
    internal delegate IReadOnlyList<IDisposable> OpenCaptures(string? device, string[] additional, Action<float> peak);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly OpenCaptures open;
    private IReadOnlyList<IDisposable>? captures;
    private string? openDevice;
    private float peak;
    internal float Peak => Volatile.Read(ref peak);
    internal MicrophoneMonitor(OpenCaptures? open = null) => this.open = open ?? OpenWasapi;

    // Returns whether a device was opened, rather than already being active.
    internal async Task<bool> EnsureAsync(string? device, string[] additional)
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try {
            if (captures is not null && openDevice == device) return false;
            await Task.Run(() => { Close(); captures = open(device, additional, value => Volatile.Write(ref peak, value)); openDevice = device; }).ConfigureAwait(false);
            return true;
        } finally { gate.Release(); }
    }
    internal async Task StopAsync()
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try { if (captures is not null) await Task.Run(Close).ConfigureAwait(false); }
        finally { gate.Release(); }
    }
    private void Close()
    {
        var closing = captures; captures = null; openDevice = null;
        try { foreach (var capture in closing ?? []) capture.Dispose(); }
        finally { Volatile.Write(ref peak, 0); }
    }
    private static IReadOnlyList<IDisposable> OpenWasapi(string? id, string[] additional, Action<float> peak)
    {
        var opened = new List<IDisposable>();
        try {
            using var enumerator = new MMDeviceEnumerator();
            using var device = id is null ? enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications) : enumerator.GetDevice(id);
            var primary = new WasapiCapture(device, true, 30); opened.Add(primary);
            if (primary.WaveFormat.Encoding is WaveFormatEncoding.IeeeFloat or WaveFormatEncoding.Extensible && primary.WaveFormat.BitsPerSample == 32)
                primary.DataAvailable += (_, data) => {
                    float level = 0;
                    for (int i = 0; i + 4 <= data.BytesRecorded; i += 4) level = Math.Max(level, Math.Abs(BitConverter.ToSingle(data.Buffer, i)));
                    peak(level);
                };
            primary.StartRecording();
            foreach (string other in additional.Where(x => x != device.ID).Distinct()) {
                using var extraDevice = enumerator.GetDevice(other);
                var extra = new WasapiCapture(extraDevice, true, 30); opened.Add(extra); extra.StartRecording();
            }
            return opened;
        } catch { foreach (var capture in opened) capture.Dispose(); throw; }
    }
}
