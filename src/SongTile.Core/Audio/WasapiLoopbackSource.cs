using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using SongTile.Core.Protocol;

namespace SongTile.Core.Audio;

/// <summary>What the default output device is playing. No microphone is used.</summary>
public sealed class WasapiLoopbackSource : IPcmSource
{
    public IPcmReader Open(CancellationToken stopToken)
    {
        try
        {
            return new LoopbackReader(stopToken);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            throw new RecognitionException(RecognitionError.NoOutputDevice, "No usable output device.", ex);
        }
    }

    private sealed class LoopbackReader : IPcmReader
    {
        private readonly BlockingProvider _captured;
        private readonly WasapiRecorder _recorder;
        private readonly MediaFoundationResampler _resampler;

        public LoopbackReader(CancellationToken stop)
        {
            _recorder = new WasapiRecorderBuilder().WithLoopbackCapture().Build();
            try
            {
                _captured = new BlockingProvider(_recorder.WaveFormat, stop);
                _resampler = new MediaFoundationResampler(
                    _captured,
                    new WaveFormat(AudioConstants.SampleRate, AudioConstants.BitsPerSample, AudioConstants.Channels));
                _recorder.DataAvailable += OnData;
                _recorder.RecordingStopped += OnStopped;
                _recorder.StartRecording();
            }
            catch
            {
                _resampler?.Dispose();
                _captured?.Dispose();
                _recorder.Dispose();
                throw;
            }
        }

        public int Read(byte[] buffer)
        {
            var count = _resampler.Read(buffer.AsSpan());
            if (count == 0 && _captured.Failure is { } failure)
                throw new RecognitionException(RecognitionError.NoOutputDevice, "Capture stopped.", failure);
            return count;
        }

        public void Dispose()
        {
            _recorder.DataAvailable -= OnData;
            _recorder.RecordingStopped -= OnStopped;
            _recorder.Dispose();
            _resampler.Dispose();
            _captured.Dispose();
        }

        private void OnData(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition) =>
            _captured.Add(buffer.ToArray());

        private void OnStopped(object? sender, StoppedEventArgs e)
        {
            if (e.Exception is { } failure) _captured.Fail(failure);
        }
    }

    /// <summary>
    /// The resampler drains itself when its source returns nothing, so this blocks until there is audio.
    /// </summary>
    private sealed class BlockingProvider(WaveFormat format, CancellationToken stop) : IWaveProvider, IDisposable
    {
        private readonly BlockingCollection<byte[]> _blocks = [];
        private byte[] _current = [];
        private int _offset;

        public WaveFormat WaveFormat => format;

        public Exception? Failure { get; private set; }

        public void Add(byte[] block)
        {
            if (!_blocks.IsAddingCompleted && block.Length > 0) _blocks.Add(block, CancellationToken.None);
        }

        public void Fail(Exception failure)
        {
            Failure = failure;
            _blocks.CompleteAdding();
        }

        public int Read(Span<byte> buffer)
        {
            if (stop.IsCancellationRequested) return 0;
            if (_offset == _current.Length)
            {
                try
                {
                    if (!_blocks.TryTake(out var next, Timeout.Infinite, stop)) return 0;
                    (_current, _offset) = (next, 0);
                }
                catch (OperationCanceledException)
                {
                    return 0;
                }
            }

            var count = Math.Min(buffer.Length, _current.Length - _offset);
            _current.AsSpan(_offset, count).CopyTo(buffer);
            _offset += count;
            return count;
        }

        public void Dispose() => _blocks.Dispose();
    }
}
