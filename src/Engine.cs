using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace G710Remap
{
    /// <summary>Injects keyboard input with SendInput.</summary>
    internal static class InputSender
    {
        private static readonly IntPtr Marker = new IntPtr(0x47373130); // "G710", tags our own injected events

        private static bool UseVirtualKeyOnly(ushort vk)
        {
            // Media/volume/browser keys, Pause, PrintScreen and NumLock behave correctly only as VK events.
            return (vk >= 0xA6 && vk <= 0xB7) || vk == 0x13 || vk == 0x2C || vk == 0x90;
        }

        private static bool IsExtendedVk(ushort vk)
        {
            switch (vk)
            {
                case 0x21: case 0x22: case 0x23: case 0x24:          // PgUp PgDn End Home
                case 0x25: case 0x26: case 0x27: case 0x28:          // arrows
                case 0x2C: case 0x2D: case 0x2E:                     // PrintScreen Insert Delete
                case 0x5B: case 0x5C: case 0x5D:                     // Win keys, Apps
                case 0x6F: case 0x90:                                // NumDivide NumLock
                case 0xA3: case 0xA5:                                // RCtrl RAlt
                    return true;
            }
            return vk >= 0xA6 && vk <= 0xB7;
        }

        private static Native.INPUT Make(ushort vk, bool up)
        {
            uint flags = up ? Native.KEYEVENTF_KEYUP : 0;
            ushort scan = 0;

            if (!UseVirtualKeyOnly(vk))
            {
                uint ex = Native.MapVirtualKey(vk, Native.MAPVK_VK_TO_VSC_EX);
                scan = (ushort)(ex & 0xFF);
                if (scan != 0)
                {
                    // Scan codes: games that read raw/DirectInput see these as real key presses.
                    flags |= Native.KEYEVENTF_SCANCODE;
                    uint prefix = ex & 0xFF00;
                    if (prefix == 0xE000 || prefix == 0xE100) flags |= Native.KEYEVENTF_EXTENDEDKEY;
                }
            }
            if ((flags & Native.KEYEVENTF_SCANCODE) == 0 && IsExtendedVk(vk)) flags |= Native.KEYEVENTF_EXTENDEDKEY;

            var input = new Native.INPUT { type = Native.INPUT_KEYBOARD };
            input.U.ki = new Native.KEYBDINPUT
            {
                wVk = vk,
                wScan = scan,
                dwFlags = flags,
                time = 0,
                dwExtraInfo = Marker
            };
            return input;
        }

        private static void Send(List<Native.INPUT> inputs)
        {
            if (inputs.Count == 0) return;
            Native.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(Native.INPUT)));
        }

        public static void Press(KeyCombo c)
        {
            var list = new List<Native.INPUT>();
            foreach (ushort m in c.Modifiers) list.Add(Make(m, false));
            list.Add(Make(c.Key, false));
            Send(list);
        }

        public static void Release(KeyCombo c)
        {
            var list = new List<Native.INPUT> { Make(c.Key, true) };
            for (int i = c.Modifiers.Count - 1; i >= 0; i--) list.Add(Make(c.Modifiers[i], true));
            Send(list);
        }

        public static void Tap(KeyCombo c)
        {
            Press(c);
            Thread.Sleep(15);
            Release(c);
        }

        public static void TypeText(string text)
        {
            foreach (char ch in text)
            {
                var list = new List<Native.INPUT>();
                if (ch == '\n')
                {
                    list.Add(Make(0x0D, false));
                    list.Add(Make(0x0D, true));
                }
                else if (ch == '\t')
                {
                    list.Add(Make(0x09, false));
                    list.Add(Make(0x09, true));
                }
                else if (ch == '\r')
                {
                    continue;
                }
                else
                {
                    var down = new Native.INPUT { type = Native.INPUT_KEYBOARD };
                    down.U.ki = new Native.KEYBDINPUT { wVk = 0, wScan = ch, dwFlags = Native.KEYEVENTF_UNICODE, dwExtraInfo = Marker };
                    var up = down;
                    up.U.ki.dwFlags = Native.KEYEVENTF_UNICODE | Native.KEYEVENTF_KEYUP;
                    list.Add(down);
                    list.Add(up);
                }
                Send(list);
                Thread.Sleep(2);
            }
        }
    }

    /// <summary>Turns G710+ key-state changes into actions.</summary>
    internal sealed class ActionEngine
    {
        // Index 0-5 = G1-G6, 6 = M1, 7 = M2, 8 = M3, 9 = MR. Bit positions in the 16-bit state word.
        public static readonly string[] KeyLabels = { "G1", "G2", "G3", "G4", "G5", "G6", "M1", "M2", "M3", "MR" };
        private static readonly int[] Bits = { 8, 9, 10, 11, 12, 13, 4, 5, 6, 7 };

        public event Action<int> BankChanged;
        public event Action<string> KeyEvent;
        public event Action<string> Error;

        public G710Device Device;

        private volatile Config config;
        private readonly object sync = new object();
        private readonly KeyCombo[] held = new KeyCombo[10];
        private readonly int[] busy = new int[10];
        private ushort lastState;
        private int bank;
        private bool mrDown;

        public ActionEngine(Config cfg) { config = cfg; }

        public int Bank { get { return bank; } }

        public void SetConfig(Config cfg) { config = cfg; }

        public void SetBank(int b)
        {
            if (b < 0 || b >= Config.BankCount) return;
            bool changed;
            lock (sync)
            {
                changed = bank != b;
                bank = b;
            }
            UpdateLeds();
            if (changed && BankChanged != null) BankChanged(b);
        }

        public void UpdateLeds()
        {
            byte mask = (byte)((0x10 << bank) | (mrDown ? 0x80 : 0));
            if (Device != null) Device.SetLeds(mask);
        }

        /// <summary>Called on the HID thread whenever report 3 changes.</summary>
        public void OnState(ushort state)
        {
            lock (sync)
            {
                ushort changed = (ushort)(state ^ lastState);
                lastState = state;
                for (int i = 0; i < 10; i++)
                {
                    int bit = Bits[i];
                    if (((changed >> bit) & 1) == 0) continue;
                    if (((state >> bit) & 1) != 0) Press(i);
                    else Release(i);
                }
            }
        }

        public void ReleaseAll()
        {
            lock (sync)
            {
                for (int i = 0; i < 10; i++) Release(i);
                lastState = 0;
            }
        }

        private KeyAction ActionFor(int i)
        {
            Config c = config;
            return i < 6 ? c.G[bank, i] : c.M[i - 6];
        }

        private void Press(int i)
        {
            if (i == 9) { mrDown = true; UpdateLeds(); }

            KeyAction a = ActionFor(i);
            string where = i < 6 ? " (bank " + (bank + 1) + ")" : "";
            Notify(KeyLabels[i] + where + " → " + Describe(a));

            KeyCombo combo;
            List<MacroStep> steps;
            string err;
            switch (a.Type)
            {
                case ActionType.Keys:
                    if (KeyNames.TryParseCombo(a.Value, out combo, out err))
                    {
                        InputSender.Press(combo);
                        held[i] = combo;
                    }
                    else Fail(KeyLabels[i] + ": " + err);
                    break;

                case ActionType.Macro:
                    if (!KeyNames.TryParseMacro(a.Value, out steps, out err)) { Fail(KeyLabels[i] + ": " + err); break; }
                    RunOnce(i, () =>
                    {
                        foreach (MacroStep s in steps)
                        {
                            if (s.Combo == null) Thread.Sleep(s.WaitMs);
                            else { InputSender.Tap(s.Combo); Thread.Sleep(15); }
                        }
                    });
                    break;

                case ActionType.Text:
                    string text = KeyNames.Unescape(a.Value ?? "");
                    RunOnce(i, () => InputSender.TypeText(text));
                    break;

                case ActionType.Run:
                    string cmd = a.Value;
                    string label = KeyLabels[i];
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try { Launch(cmd); }
                        catch (Exception ex) { Fail(label + ": couldn't run \"" + cmd + "\" — " + ex.Message); }
                    });
                    break;

                case ActionType.Bank1: SetBankInternal(0); break;
                case ActionType.Bank2: SetBankInternal(1); break;
                case ActionType.Bank3: SetBankInternal(2); break;
            }
        }

        private void SetBankInternal(int b)
        {
            bool changed = bank != b;
            bank = b;
            UpdateLeds();
            if (changed && BankChanged != null) BankChanged(b);
        }

        private void Release(int i)
        {
            if (i == 9 && mrDown) { mrDown = false; UpdateLeds(); }
            KeyCombo c = held[i];
            if (c != null)
            {
                held[i] = null;
                InputSender.Release(c);
            }
        }

        /// <summary>Runs a macro/text action in the background; ignores re-presses while it is still running.</summary>
        private void RunOnce(int i, Action work)
        {
            if (Interlocked.CompareExchange(ref busy[i], 1, 0) != 0) return;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { work(); }
                catch (Exception ex) { Fail(KeyLabels[i] + ": " + ex.Message); }
                finally { Interlocked.Exchange(ref busy[i], 0); }
            });
        }

        private void Notify(string s) { var h = KeyEvent; if (h != null) h(s); }
        private void Fail(string s) { var h = Error; if (h != null) h(s); }

        public static string Describe(KeyAction a)
        {
            switch (a.Type)
            {
                case ActionType.None: return "nothing";
                case ActionType.Keys: return a.Value;
                case ActionType.Macro: return "macro: " + a.Value;
                case ActionType.Text: return "type \"" + a.Value + "\"";
                case ActionType.Run: return "run " + a.Value;
                case ActionType.Bank1: return "bank 1";
                case ActionType.Bank2: return "bank 2";
                case ActionType.Bank3: return "bank 3";
            }
            return a.Type.ToString();
        }

        /// <summary>Starts a program, file, folder or URL. Accepts "C:\path\app.exe" arguments.</summary>
        public static void Launch(string command)
        {
            string file, args;
            SplitCommand(command, out file, out args);
            var psi = new ProcessStartInfo(file) { UseShellExecute = true };
            if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
            try
            {
                string dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) psi.WorkingDirectory = dir;
            }
            catch (ArgumentException) { /* URLs etc. */ }
            Process.Start(psi);
        }

        public static void SplitCommand(string command, out string file, out string args)
        {
            string s = (command ?? "").Trim();
            args = "";
            if (s.StartsWith("\"", StringComparison.Ordinal))
            {
                int close = s.IndexOf('"', 1);
                if (close > 0)
                {
                    file = s.Substring(1, close - 1);
                    args = s.Substring(close + 1).Trim();
                    return;
                }
                file = s.Trim('"');
                return;
            }
            // Whole string is an existing path or a URL -> no arguments (handles unquoted paths with spaces).
            if (s.Contains("://") || File.Exists(s) || Directory.Exists(s)) { file = s; return; }
            int space = s.IndexOf(' ');
            if (space > 0) { file = s.Substring(0, space); args = s.Substring(space + 1).Trim(); return; }
            file = s;
        }
    }
}
