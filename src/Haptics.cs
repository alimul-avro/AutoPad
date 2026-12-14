using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AutoPad
{
    public static class WaveformEvaluator
    {
        public static readonly string[] AvailableWaveforms = new string[]
        {
            "Flat",
            "SharpKick",
            "DoubleTap",
            "SniperRecoil",
            "Heartbeat",
            "RampUp"
        };

        /// <summary>
        /// Returns a multiplier in [0.0, 1.0] for the given waveform at progress [0, 1] and elapsed ms.
        /// </summary>
        public static double Evaluate(string waveform, double progress01, double elapsedMs)
        {
            if (progress01 < 0.0) progress01 = 0.0;
            if (progress01 > 1.0) progress01 = 1.0;

            if (string.IsNullOrEmpty(waveform) || string.Equals(waveform, "Flat", StringComparison.OrdinalIgnoreCase))
            {
                return 1.0;
            }
            if (string.Equals(waveform, "SharpKick", StringComparison.OrdinalIgnoreCase))
            {
                if (progress01 < 0.25) return 1.0;
                double t = (progress01 - 0.25) / 0.75;
                return Math.Max(0.18, Math.Exp(-2.2 * t));
            }
            if (string.Equals(waveform, "DoubleTap", StringComparison.OrdinalIgnoreCase))
            {
                if (progress01 < 0.34) return 1.0;
                if (progress01 < 0.54) return 0.0;
                if (progress01 < 0.88) return 1.0;
                return 0.3;
            }
            if (string.Equals(waveform, "SniperRecoil", StringComparison.OrdinalIgnoreCase))
            {
                if (progress01 < 0.22) return 1.0;
                if (progress01 < 0.45) return 0.35;
                if (progress01 < 0.65) return 0.75;
                double t = (progress01 - 0.65) / 0.35;
                return Math.Max(0.15, 0.75 * (1.0 - t));
            }
            if (string.Equals(waveform, "Heartbeat", StringComparison.OrdinalIgnoreCase))
            {
                double cycle = (elapsedMs % 680.0) / 680.0;
                if (cycle < 0.16) return 1.0;
                if (cycle < 0.28) return 0.08;
                if (cycle < 0.44) return 0.72;
                return 0.0;
            }
            if (string.Equals(waveform, "RampUp", StringComparison.OrdinalIgnoreCase))
            {
                return 0.25 + 0.75 * progress01;
            }
            return 1.0;
        }
    }

    public sealed class BiquadLowPassFilter
    {
        private double _a0, _a1, _a2, _b1, _b2;
        private double _z1, _z2;

        public BiquadLowPassFilter(double sampleRate, double cutoffHz)
        {
            Configure(sampleRate, cutoffHz);
        }

        public void Configure(double sampleRate, double cutoffHz)
        {
            if (sampleRate < 8000) sampleRate = 48000;
            if (cutoffHz < 30) cutoffHz = 30;
            if (cutoffHz > sampleRate * 0.45) cutoffHz = sampleRate * 0.45;

            double w0 = 2.0 * Math.PI * cutoffHz / sampleRate;
            double cosW0 = Math.Cos(w0);
            double sinW0 = Math.Sin(w0);
            double q = 0.70710678; // Butterworth Q
            double alpha = sinW0 / (2.0 * q);

            double b0 = (1.0 - cosW0) * 0.5;
            double b1 = 1.0 - cosW0;
            double b2 = (1.0 - cosW0) * 0.5;
            double a0 = 1.0 + alpha;
            double a1 = -2.0 * cosW0;
            double a2 = 1.0 - alpha;

            _a0 = b0 / a0;
            _a1 = b1 / a0;
            _a2 = b2 / a0;
            _b1 = a1 / a0;
            _b2 = a2 / a0;
            _z1 = 0.0;
            _z2 = 0.0;
        }

        public double Process(double input)
        {
            double output = input * _a0 + _z1;
            _z1 = input * _a1 + _z2 - _b1 * output;
            _z2 = input * _a2 - _b2 * output;
            return output;
        }
    }

    internal sealed class AudioRumbleEngine : IDisposable
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IMMDeviceEnumerator  = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6");
        private static readonly Guid IID_IAudioClient         = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        private static readonly Guid IID_IAudioCaptureClient  = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
        private static readonly Guid SUBTYPE_IEEE_FLOAT       = new Guid("00000003-0000-0010-8000-00aa00389b71");

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            int Initialize(int shareMode, uint streamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr audioSessionGuid);
            int GetBufferSize(out uint pNumBufferFrames);
            int GetStreamLatency(out long phnsLatency);
            int GetCurrentPadding(out uint pNumPaddingFrames);
            int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
            int GetMixFormat(out IntPtr ppDeviceFormat);
            int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
            int Start();
            int Stop();
            int Reset();
            int SetEventHandle(IntPtr eventHandle);
            int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
            int ReleaseBuffer(uint numFramesRead);
            int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }

        private readonly object _lock = new object();
        private volatile bool _enabled;
        private volatile bool _stopRequested;
        private Thread _thread;

        private double _threshold = 0.08;
        private double _gain = 4.0;
        private int _cutoffHz = 140;
        private volatile int _currentLevel;
        private string _statusText = "Off";

        public event Action<byte> LevelChanged;

        public byte CurrentLevel { get { return (byte)_currentLevel; } }
        public bool IsEnabled { get { return _enabled; } }
        public string StatusText { get { lock (_lock) { return _statusText; } } }

        public void Configure(bool enabled, double threshold, double gain, int cutoffHz)
        {
            bool changedEnable = (_enabled != enabled);
            lock (_lock)
            {
                _threshold = Math.Max(0.005, Math.Min(0.8, threshold));
                _gain = Math.Max(0.5, Math.Min(20.0, gain));
                _cutoffHz = Math.Max(40, Math.Min(400, cutoffHz));
            }
            if (changedEnable)
            {
                if (enabled) Start();
                else Stop();
            }
        }

        private void Start()
        {
            Stop();
            _stopRequested = false;
            _enabled = true;
            _thread = new Thread(CaptureLoop);
            _thread.IsBackground = true;
            _thread.Name = "AudioToRumbleThread";
            _thread.SetApartmentState(ApartmentState.MTA);
            _thread.Start();
        }

        private void Stop()
        {
            _enabled = false;
            _stopRequested = true;
            if (_thread != null && _thread.IsAlive)
            {
                _thread.Join(400);
            }
            _thread = null;
            UpdateLevel(0, "Off");
        }

        private void UpdateLevel(byte lvl, string status)
        {
            int prev = _currentLevel;
            _currentLevel = lvl;
            lock (_lock) { _statusText = status; }
            if (prev != lvl)
            {
                Action<byte> cb = LevelChanged;
                if (cb != null) cb(lvl);
            }
        }

        private void CaptureLoop()
        {
            while (!_stopRequested && _enabled)
            {
                IMMDeviceEnumerator enumerator = null;
                IMMDevice device = null;
                IAudioClient client = null;
                IAudioCaptureClient capture = null;
                IntPtr mixFmt = IntPtr.Zero;

                try
                {
                    Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                    enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                    int hr = enumerator.GetDefaultAudioEndpoint(0, 0, out device);
                    if (hr != 0 || device == null)
                    {
                        UpdateLevel(0, "No audio endpoint");
                        Thread.Sleep(1000);
                        continue;
                    }

                    Guid iidClient = IID_IAudioClient;
                    object objClient;
                    hr = device.Activate(ref iidClient, 23, IntPtr.Zero, out objClient);
                    if (hr != 0 || objClient == null)
                    {
                        UpdateLevel(0, "AudioClient activate failed");
                        Thread.Sleep(1000);
                        continue;
                    }
                    client = (IAudioClient)objClient;

                    hr = client.GetMixFormat(out mixFmt);
                    if (hr != 0 || mixFmt == IntPtr.Zero)
                    {
                        UpdateLevel(0, "GetMixFormat failed");
                        Thread.Sleep(1000);
                        continue;
                    }

                    ushort formatTag = (ushort)Marshal.ReadInt16(mixFmt, 0);
                    ushort channels = (ushort)Marshal.ReadInt16(mixFmt, 2);
                    uint sampleRate = (uint)Marshal.ReadInt32(mixFmt, 4);
                    ushort bitsPerSample = (ushort)Marshal.ReadInt16(mixFmt, 14);
                    bool isFloat = (formatTag == 3) || (formatTag == 0xFFFE && bitsPerSample == 32);

                    // AUDCLNT_SHAREMODE_SHARED = 0, AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000
                    hr = client.Initialize(0, 0x00020000u, 200000, 0, mixFmt, IntPtr.Zero);
                    if (hr != 0)
                    {
                        UpdateLevel(0, string.Format("WASAPI init hr=0x{0:X8}", hr));
                        Thread.Sleep(1000);
                        continue;
                    }

                    Guid iidCap = IID_IAudioCaptureClient;
                    object objCap;
                    hr = client.GetService(ref iidCap, out objCap);
                    if (hr != 0 || objCap == null)
                    {
                        UpdateLevel(0, "CaptureClient unavailable");
                        Thread.Sleep(1000);
                        continue;
                    }
                    capture = (IAudioCaptureClient)objCap;

                    hr = client.Start();
                    if (hr != 0)
                    {
                        UpdateLevel(0, "Audio start failed");
                        Thread.Sleep(1000);
                        continue;
                    }

                    int curCutoff;
                    lock (_lock) { curCutoff = _cutoffHz; }
                    var lp = new BiquadLowPassFilter(sampleRate, curCutoff);
                    UpdateLevel(0, string.Format("Listening ({0}Hz, {1}ch)", sampleRate, channels));

                    while (!_stopRequested && _enabled)
                    {
                        int desiredCut;
                        double thresh, gain;
                        lock (_lock)
                        {
                            desiredCut = _cutoffHz;
                            thresh = _threshold;
                            gain = _gain;
                        }
                        if (desiredCut != curCutoff)
                        {
                            curCutoff = desiredCut;
                            lp.Configure(sampleRate, curCutoff);
                        }

                        uint packetFrames = 0;
                        hr = capture.GetNextPacketSize(out packetFrames);
                        if (hr != 0) break;

                        if (packetFrames == 0)
                        {
                            Thread.Sleep(8);
                            continue;
                        }

                        double sumSq = 0.0;
                        int totalCount = 0;

                        while (packetFrames > 0 && !_stopRequested && _enabled)
                        {
                            IntPtr dataPtr;
                            uint frames;
                            uint flags;
                            ulong devPos, qpcPos;
                            hr = capture.GetBuffer(out dataPtr, out frames, out flags, out devPos, out qpcPos);
                            if (hr != 0) break;

                            bool silent = (flags & 0x2) != 0;
                            if (!silent && frames > 0 && channels > 0)
                            {
                                int chCount = channels;
                                int stride = chCount * (bitsPerSample / 8);
                                for (uint f = 0; f < frames; f++)
                                {
                                    double mono = 0.0;
                                    int baseOff = (int)(f * stride);
                                    if (isFloat)
                                    {
                                        for (int c = 0; c < chCount; c++)
                                        {
                                            int bits = Marshal.ReadInt32(dataPtr, baseOff + c * 4);
                                            float s = BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
                                            mono += s;
                                        }
                                    }
                                    else if (bitsPerSample == 16)
                                    {
                                        for (int c = 0; c < chCount; c++)
                                        {
                                            short s = Marshal.ReadInt16(dataPtr, baseOff + c * 2);
                                            mono += s / 32768.0;
                                        }
                                    }
                                    mono /= chCount;
                                    double bass = lp.Process(mono);
                                    sumSq += bass * bass;
                                    totalCount++;
                                }
                            }

                            capture.ReleaseBuffer(frames);
                            hr = capture.GetNextPacketSize(out packetFrames);
                            if (hr != 0) break;
                        }

                        if (totalCount > 0)
                        {
                            double rms = Math.Sqrt(sumSq / totalCount);
                            byte lvl = 0;
                            if (rms > thresh)
                            {
                                double norm = (rms - thresh) * gain;
                                if (norm > 1.0) norm = 1.0;
                                lvl = (byte)Math.Round(norm * 255.0);
                            }
                            UpdateLevel(lvl, string.Format("Active ({0}Hz)", sampleRate));
                        }
                    }
                }
                catch (Exception ex)
                {
                    UpdateLevel(0, "Audio error: " + ex.Message);
                    Thread.Sleep(1000);
                }
                finally
                {
                    if (mixFmt != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFmt);
                    try { if (client != null) client.Stop(); } catch { }
                    if (capture != null) Marshal.FinalReleaseComObject(capture);
                    if (client != null) Marshal.FinalReleaseComObject(client);
                    if (device != null) Marshal.FinalReleaseComObject(device);
                    if (enumerator != null) Marshal.FinalReleaseComObject(enumerator);
                }
            }
        }

        public static bool SelfTestWasapiAndFilter(out string detail)
        {
            // 1. Test BiquadLowPassFilter: 60Hz bass must pass strongly, 4000Hz treble must attenuate heavily
            double sr = 48000.0;
            var fBass = new BiquadLowPassFilter(sr, 140.0);
            var fTreb = new BiquadLowPassFilter(sr, 140.0);
            double bassSum = 0.0, trebSum = 0.0;
            for (int i = 0; i < 4800; i++)
            {
                double b = fBass.Process(Math.Sin(2.0 * Math.PI * 60.0 * i / sr));
                double t = fTreb.Process(Math.Sin(2.0 * Math.PI * 4000.0 * i / sr));
                if (i >= 2400)
                {
                    bassSum += b * b;
                    trebSum += t * t;
                }
            }
            double bassRms = Math.Sqrt(bassSum / 2400.0);
            double trebRms = Math.Sqrt(trebSum / 2400.0);
            if (bassRms < 0.6 || trebRms > 0.05)
            {
                detail = string.Format("Filter failed: bassRms={0:0.000}, trebRms={1:0.000}", bassRms, trebRms);
                return false;
            }

            // 2. Test WASAPI loopback COM initialization on default render device
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioClient client = null;
            IntPtr mixFmt = IntPtr.Zero;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                int hr = enumerator.GetDefaultAudioEndpoint(0, 0, out device);
                if (hr != 0 || device == null)
                {
                    detail = string.Format("No render endpoint (hr=0x{0:X8}); filter OK (bass={1:0.00}, treb={2:0.000})", hr, bassRms, trebRms);
                    return true; // headless without audio output is still non-fatal for filter
                }
                Guid iid = IID_IAudioClient;
                object objClient;
                hr = device.Activate(ref iid, 23, IntPtr.Zero, out objClient);
                client = (IAudioClient)objClient;
                hr = client.GetMixFormat(out mixFmt);
                uint srActual = (uint)Marshal.ReadInt32(mixFmt, 4);
                hr = client.Initialize(0, 0x00020000u, 200000, 0, mixFmt, IntPtr.Zero);
                if (hr != 0)
                {
                    detail = string.Format("WASAPI loopback init failed hr=0x{0:X8}", hr);
                    return false;
                }
                detail = string.Format("Filter(60Hz={0:0.00}, 4kHz={1:0.000}) + WASAPI Loopback({2}Hz) OK", bassRms, trebRms, srActual);
                return true;
            }
            catch (Exception ex)
            {
                detail = "WASAPI exception: " + ex.Message;
                return false;
            }
            finally
            {
                if (mixFmt != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFmt);
                if (client != null) Marshal.FinalReleaseComObject(client);
                if (device != null) Marshal.FinalReleaseComObject(device);
                if (enumerator != null) Marshal.FinalReleaseComObject(enumerator);
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
