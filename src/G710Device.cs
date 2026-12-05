using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace G710Remap
{
    /// <summary>
    /// Talks to the Logitech G710+ (046D:C24D) vendor-defined HID collection (usage page 0xFF00).
    /// Protocol (from the Linux driver Wattos/logitech-g710-linux-driver and the macOS tools halo/g710plus,
    /// jk8978/logitech-g710-macos):
    ///   Feature report 9, 12 zero bytes  -> stops the G-keys mirroring the number row 1-6
    ///   Input report 3: byte1 bits0-5 = G1-G6, byte2 bits4-7 = M1, M2, M3, MR
    ///   Feature report 6, 1 byte         -> M-key LEDs (0x10 M1, 0x20 M2, 0x40 M3, 0x80 MR)
    /// </summary>
    internal sealed class G710Device : IDisposable
    {
        private const string VidPid = "vid_046d&pid_c24d";
        private const ushort VendorUsagePage = 0xFF00;

        /// <summary>Raw 16-bit key state: (byte1 &lt;&lt; 8) | byte2 of input report 3.</summary>
        public event Action<ushort> KeyStateChanged;
        /// <summary>Status text and whether the keyboard is connected.</summary>
        public event Action<string, bool> StatusChanged;

        private readonly object handleLock = new object();
        private readonly object featureLock = new object();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private Thread worker;
        private volatile bool stopping;
        private SafeFileHandle readHandle;
        private SafeFileHandle featureHandle;
        private int inputLength;
        private int featureLength;
        private byte ledMask;

        public bool Connected { get; private set; }

        public void Start()
        {
            worker = new Thread(Loop) { IsBackground = true, Name = "G710+ HID" };
            worker.Start();
        }

        public void Stop()
        {
            stopping = true;
            wake.Set();
            lock (handleLock)
            {
                if (readHandle != null && !readHandle.IsInvalid)
                {
                    try { Native.CancelIoEx(readHandle, IntPtr.Zero); } catch { }
                }
            }
            if (worker != null) worker.Join(1500);
            CloseHandles();
        }

        public void Dispose()
        {
            Stop();
        }

        /// <summary>Re-sends the setup command (e.g. after sleep, or if the G-keys start typing 1-6 again).</summary>
        public void Reinitialize()
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                if (!Connected) { wake.Set(); return; }
                bool ok = Initialize();
                Report(ok ? "Connected — keyboard re-initialized" : "Connected, but re-initialize failed", true);
            });
        }

        public void ReinitializeAfter(int milliseconds)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(milliseconds);
                Reinitialize();
            });
        }

        /// <summary>Sets the M1/M2/M3/MR LEDs. Remembered and re-applied on reconnect.</summary>
        public void SetLeds(byte mask)
        {
            ledMask = mask;
            if (Connected) SetFeature(6, new byte[] { mask });
        }

        // ------------------------------------------------------------------

        private void Loop()
        {
            while (!stopping)
            {
                string error;
                string path = null;
                try
                {
                    path = FindVendorInterface(out error);
                    if (path != null && !Open(path, out error)) path = null;
                }
                catch (Exception ex)
                {
                    error = "Device error: " + ex.Message;
                    path = null;
                }

                if (path == null)
                {
                    Report(error, false);
                    wake.WaitOne(2000);
                    continue;
                }

                Connected = true;
                bool ok = Initialize();
                Report(ok ? "Connected" : "Connected, but the keyboard rejected the setup command (G-keys may still type 1-6)", true);

                ReadLoop();

                Connected = false;
                CloseHandles();
                if (!stopping)
                {
                    Report("Keyboard disconnected — waiting for it…", false);
                    wake.WaitOne(1000);
                }
            }
        }

        private void ReadLoop()
        {
            byte[] buffer = new byte[Math.Max(inputLength, 4)];
            ushort last = 0;
            SafeFileHandle h;
            lock (handleLock) h = readHandle;

            while (!stopping)
            {
                int read;
                bool ok;
                try { ok = Native.ReadFile(h, buffer, buffer.Length, out read, IntPtr.Zero); }
                catch (ObjectDisposedException) { break; }
                if (!ok) break;

                if (read >= 3 && buffer[0] == 3)
                {
                    ushort state = (ushort)((buffer[1] << 8) | buffer[2]);
                    if (state != last)
                    {
                        last = state;
                        Raise(state);
                    }
                }
            }

            // Release anything still held when the device goes away.
            if (last != 0) Raise(0);
        }

        private void Raise(ushort state)
        {
            var handler = KeyStateChanged;
            if (handler == null) return;
            try { handler(state); } catch { /* never let a mapping error kill the reader */ }
        }

        private string lastReported;

        private void Report(string text, bool connected)
        {
            string key = (connected ? "1" : "0") + text;
            if (key == lastReported) return;
            lastReported = key;
            var handler = StatusChanged;
            if (handler != null) handler(text, connected);
        }

        private bool Initialize()
        {
            bool ok = SetFeature(9, new byte[12]);
            Thread.Sleep(20);
            SetFeature(6, new byte[] { ledMask });
            return ok;
        }

        /// <summary>
        /// Sends a feature report. Tries the exact report length first, then padded to the
        /// collection's FeatureReportByteLength (Windows drivers differ on which they accept).
        /// </summary>
        private bool SetFeature(byte reportId, byte[] payload)
        {
            lock (featureLock)
            {
                SafeFileHandle h;
                lock (handleLock) h = featureHandle;
                if (h == null || h.IsInvalid || h.IsClosed) return false;

                byte[] exact = new byte[payload.Length + 1];
                exact[0] = reportId;
                Buffer.BlockCopy(payload, 0, exact, 1, payload.Length);
                try
                {
                    if (Native.HidD_SetFeature(h, exact, exact.Length)) return true;
                    if (featureLength > exact.Length)
                    {
                        byte[] padded = new byte[featureLength];
                        Buffer.BlockCopy(exact, 0, padded, 0, exact.Length);
                        return Native.HidD_SetFeature(h, padded, padded.Length);
                    }
                }
                catch (ObjectDisposedException) { }
                return false;
            }
        }

        private bool Open(string path, out string error)
        {
            error = null;
            const uint share = Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE;

            // Two handles: synchronous I/O on one handle is serialized, so a pending ReadFile
            // would otherwise block the LED/feature writes.
            SafeFileHandle r = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, share,
                IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (r.IsInvalid)
            {
                r = Native.CreateFile(path, Native.GENERIC_READ, share, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            }
            if (r.IsInvalid)
            {
                int code = Marshal.GetLastWin32Error();
                error = "Found the G710+ but couldn't open its G-key interface (Windows error " + code + ")";
                return false;
            }

            SafeFileHandle f = Native.CreateFile(path, Native.GENERIC_READ | Native.GENERIC_WRITE, share,
                IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (f.IsInvalid)
            {
                f = Native.CreateFile(path, 0, share, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            }

            lock (handleLock)
            {
                readHandle = r;
                featureHandle = f;
            }
            return true;
        }

        private void CloseHandles()
        {
            lock (handleLock)
            {
                if (readHandle != null) { readHandle.Dispose(); readHandle = null; }
                if (featureHandle != null) { featureHandle.Dispose(); featureHandle = null; }
            }
        }

        private string FindVendorInterface(out string error)
        {
            bool sawKeyboard = false;
            string best = null;
            int bestFeature = -1;

            foreach (string path in EnumerateHidPaths())
            {
                if (path.ToLowerInvariant().IndexOf(VidPid, StringComparison.Ordinal) < 0) continue;
                sawKeyboard = true;

                Native.HIDP_CAPS caps;
                if (!TryGetCaps(path, out caps)) continue;
                if (caps.UsagePage != VendorUsagePage || caps.InputReportByteLength < 3) continue;

                if (caps.FeatureReportByteLength > bestFeature)
                {
                    best = path;
                    bestFeature = caps.FeatureReportByteLength;
                    inputLength = caps.InputReportByteLength;
                    featureLength = caps.FeatureReportByteLength;
                }
            }

            if (best != null) { error = null; return best; }
            error = sawKeyboard
                ? "Found the G710+ but not its G-key interface"
                : "G710+ not found — is it plugged in (both USB plugs)?";
            return null;
        }

        private static bool TryGetCaps(string path, out Native.HIDP_CAPS caps)
        {
            caps = default(Native.HIDP_CAPS);
            // Access 0 works even for collections Windows holds exclusively.
            using (SafeFileHandle h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                       IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return false;
                IntPtr pp;
                if (!Native.HidD_GetPreparsedData(h, out pp)) return false;
                try { return Native.HidP_GetCaps(pp, out caps) == Native.HIDP_STATUS_SUCCESS; }
                finally { Native.HidD_FreePreparsedData(pp); }
            }
        }

        private static List<string> EnumerateHidPaths()
        {
            var list = new List<string>();
            Guid hidGuid;
            Native.HidD_GetHidGuid(out hidGuid);
            IntPtr set = Native.SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero,
                Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
            if (set == Native.INVALID_HANDLE_VALUE || set == IntPtr.Zero) return list;

            try
            {
                var data = new Native.SP_DEVICE_INTERFACE_DATA();
                data.cbSize = Marshal.SizeOf(typeof(Native.SP_DEVICE_INTERFACE_DATA));
                for (int i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref data); i++)
                {
                    int required;
                    Native.SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out required, IntPtr.Zero);
                    if (required <= 0) continue;

                    IntPtr detail = Marshal.AllocHGlobal(required);
                    try
                    {
                        // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 on 64-bit, 6 on 32-bit.
                        Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                        if (Native.SetupDiGetDeviceInterfaceDetail(set, ref data, detail, required, out required, IntPtr.Zero))
                        {
                            string p = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
                            if (!string.IsNullOrEmpty(p)) list.Add(p);
                        }
                    }
                    finally { Marshal.FreeHGlobal(detail); }
                }
            }
            finally { Native.SetupDiDestroyDeviceInfoList(set); }
            return list;
        }
    }
}
