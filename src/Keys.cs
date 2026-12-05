using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using WF = System.Windows.Forms;

namespace G710Remap
{
    /// <summary>A key plus modifiers, as Windows virtual-key codes.</summary>
    internal sealed class KeyCombo
    {
        public readonly List<ushort> Modifiers = new List<ushort>();
        public ushort Key;

        public override string ToString() { return KeyNames.Format(this); }
    }

    internal sealed class MacroStep
    {
        public KeyCombo Combo;   // null when this is a wait
        public int WaitMs;
    }

    internal static class KeyNames
    {
        private static readonly Dictionary<string, ushort> byName =
            new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<ushort, string> display = new Dictionary<ushort, string>();
        private static readonly HashSet<ushort> modifierVks = new HashSet<ushort>
        {
            0x10, 0x11, 0x12, 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C
        };

        private static void Add(string name, ushort vk, bool primary)
        {
            byName[name] = vk;
            if (primary && !display.ContainsKey(vk)) display[vk] = name;
        }

        private static void Add(string name, WF.Keys key) { Add(name, (ushort)key, true); }
        private static void Alias(string name, WF.Keys key) { Add(name, (ushort)key, false); }

        static KeyNames()
        {
            // Modifiers (left-hand versions by default)
            Add("Ctrl", WF.Keys.LControlKey); Alias("Control", WF.Keys.LControlKey); Alias("LCtrl", WF.Keys.LControlKey);
            Add("RCtrl", WF.Keys.RControlKey);
            Add("Shift", WF.Keys.LShiftKey); Alias("LShift", WF.Keys.LShiftKey);
            Add("RShift", WF.Keys.RShiftKey);
            Add("Alt", WF.Keys.LMenu); Alias("LAlt", WF.Keys.LMenu);
            Add("RAlt", WF.Keys.RMenu); Alias("AltGr", WF.Keys.RMenu);
            Add("Win", WF.Keys.LWin); Alias("Windows", WF.Keys.LWin); Alias("LWin", WF.Keys.LWin); Alias("Super", WF.Keys.LWin);
            Add("RWin", WF.Keys.RWin);

            // Common keys with friendlier names than the Keys enum
            Add("Esc", WF.Keys.Escape); Alias("Escape", WF.Keys.Escape);
            Add("Enter", WF.Keys.Enter); Alias("Return", WF.Keys.Enter);
            Add("Space", WF.Keys.Space);
            Add("Tab", WF.Keys.Tab);
            Add("Backspace", WF.Keys.Back); Alias("Back", WF.Keys.Back); Alias("BkSp", WF.Keys.Back);
            Add("Delete", WF.Keys.Delete); Alias("Del", WF.Keys.Delete);
            Add("Insert", WF.Keys.Insert); Alias("Ins", WF.Keys.Insert);
            Add("Home", WF.Keys.Home);
            Add("End", WF.Keys.End);
            Add("PgUp", WF.Keys.PageUp); Alias("PageUp", WF.Keys.PageUp); Alias("Prior", WF.Keys.PageUp);
            Add("PgDn", WF.Keys.PageDown); Alias("PageDown", WF.Keys.PageDown); Alias("Next", WF.Keys.PageDown);
            Add("Up", WF.Keys.Up); Add("Down", WF.Keys.Down); Add("Left", WF.Keys.Left); Add("Right", WF.Keys.Right);
            Add("PrintScreen", WF.Keys.PrintScreen); Alias("PrtSc", WF.Keys.PrintScreen); Alias("Snapshot", WF.Keys.PrintScreen);
            Add("Pause", WF.Keys.Pause); Alias("Break", WF.Keys.Pause);
            Add("CapsLock", WF.Keys.CapsLock); Alias("Capital", WF.Keys.CapsLock);
            Add("NumLock", WF.Keys.NumLock);
            Add("ScrollLock", WF.Keys.Scroll); Alias("Scroll", WF.Keys.Scroll);
            Add("Menu", WF.Keys.Apps); Alias("Apps", WF.Keys.Apps); Alias("ContextMenu", WF.Keys.Apps);

            // Punctuation (named, because + and , are separators)
            Add("Plus", WF.Keys.Oemplus); Alias("Equals", WF.Keys.Oemplus);
            Add("Minus", WF.Keys.OemMinus);
            Add("Comma", WF.Keys.Oemcomma);
            Add("Period", WF.Keys.OemPeriod); Alias("Dot", WF.Keys.OemPeriod);
            Add("Slash", WF.Keys.OemQuestion);
            Add("Semicolon", WF.Keys.OemSemicolon);
            Add("Quote", WF.Keys.OemQuotes); Alias("Apostrophe", WF.Keys.OemQuotes);
            Add("LBracket", WF.Keys.OemOpenBrackets);
            Add("RBracket", WF.Keys.OemCloseBrackets);
            Add("Backslash", WF.Keys.OemPipe);
            Add("Backtick", WF.Keys.Oemtilde); Alias("Grave", WF.Keys.Oemtilde); Alias("Tilde", WF.Keys.Oemtilde);

            // Numpad
            for (int i = 0; i <= 9; i++) Add("Num" + i, WF.Keys.NumPad0 + i);
            Add("NumMultiply", WF.Keys.Multiply); Alias("NumStar", WF.Keys.Multiply);
            Add("NumAdd", WF.Keys.Add); Alias("NumPlus", WF.Keys.Add);
            Add("NumSubtract", WF.Keys.Subtract); Alias("NumMinus", WF.Keys.Subtract);
            Add("NumDecimal", WF.Keys.Decimal); Alias("NumDot", WF.Keys.Decimal);
            Add("NumDivide", WF.Keys.Divide); Alias("NumSlash", WF.Keys.Divide);

            // Media / volume
            Add("VolumeUp", WF.Keys.VolumeUp); Alias("VolUp", WF.Keys.VolumeUp);
            Add("VolumeDown", WF.Keys.VolumeDown); Alias("VolDown", WF.Keys.VolumeDown);
            Add("VolumeMute", WF.Keys.VolumeMute); Alias("Mute", WF.Keys.VolumeMute);
            Add("MediaPlayPause", WF.Keys.MediaPlayPause); Alias("PlayPause", WF.Keys.MediaPlayPause);
            Add("MediaNext", WF.Keys.MediaNextTrack); Alias("NextTrack", WF.Keys.MediaNextTrack);
            Add("MediaPrev", WF.Keys.MediaPreviousTrack); Alias("PrevTrack", WF.Keys.MediaPreviousTrack);
            Add("MediaStop", WF.Keys.MediaStop);

            for (int i = 1; i <= 24; i++) Add("F" + i, (ushort)(0x70 + i - 1), true);
        }

        public static bool IsModifier(ushort vk) { return modifierVks.Contains(vk); }

        public static string Name(ushort vk)
        {
            string n;
            if (display.TryGetValue(vk, out n)) return n;
            if ((vk >= 'A' && vk <= 'Z') || (vk >= '0' && vk <= '9')) return ((char)vk).ToString();
            return ((WF.Keys)vk).ToString();
        }

        public static string Format(KeyCombo c)
        {
            var sb = new StringBuilder();
            foreach (ushort m in c.Modifiers) sb.Append(Name(m)).Append('+');
            sb.Append(Name(c.Key));
            return sb.ToString();
        }

        /// <summary>Parses one key name (no '+').</summary>
        public static bool TryParseKey(string token, out ushort vk, out bool needsShift)
        {
            vk = 0;
            needsShift = false;
            token = token.Trim();
            if (token.Length == 0) return false;

            if (byName.TryGetValue(token, out vk)) return true;

            if (token.Length == 1)
            {
                char ch = char.ToUpperInvariant(token[0]);
                if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) { vk = ch; return true; }
                // Other single characters: ask the current keyboard layout.
                try
                {
                    short r = Native.VkKeyScan(token[0]);
                    if (r != -1 && (r & 0xFF) != 0xFF)
                    {
                        vk = (ushort)(r & 0xFF);
                        needsShift = (r & 0x100) != 0;
                        return true;
                    }
                }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
                return false;
            }

            // Anything else: a Windows Keys enum name (e.g. BrowserBack, LaunchMail, OemBackslash).
            bool allDigits = true;
            foreach (char ch in token) if (!char.IsDigit(ch)) { allDigits = false; break; }
            if (allDigits) return false;

            WF.Keys k;
            if (Enum.TryParse(token, true, out k))
            {
                int v = (int)k;
                if (v <= 0 || v > 0xFE || (k & WF.Keys.Modifiers) != 0) return false;
                if (v == 1 || v == 2 || v == 4 || v == 5 || v == 6) return false; // mouse buttons
                vk = (ushort)v;
                return true;
            }
            return false;
        }

        public static bool TryParseCombo(string text, out KeyCombo combo, out string error)
        {
            combo = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "Enter a key, e.g. F13 or Ctrl+Shift+K"; return false; }

            string[] parts = text.Split('+');
            var result = new KeyCombo();
            for (int i = 0; i < parts.Length; i++)
            {
                string token = parts[i].Trim();
                if (token.Length == 0)
                {
                    error = "Empty key in \"" + text.Trim() + "\" (write Plus for the + key)";
                    return false;
                }
                ushort vk;
                bool shift;
                if (!TryParseKey(token, out vk, out shift))
                {
                    error = "Unknown key \"" + token + "\"";
                    return false;
                }
                bool last = i == parts.Length - 1;
                if (!last)
                {
                    if (!IsModifier(vk)) { error = "\"" + token + "\" isn't a modifier (Ctrl, Shift, Alt, Win)"; return false; }
                    if (!result.Modifiers.Contains(vk)) result.Modifiers.Add(vk);
                }
                else
                {
                    if (shift && !result.Modifiers.Contains(0xA0) && !result.Modifiers.Contains(0xA1))
                        result.Modifiers.Add(0xA0);
                    result.Key = vk;
                }
            }
            combo = result;
            return true;
        }

        public static bool TryParseMacro(string text, out List<MacroStep> steps, out string error)
        {
            steps = new List<MacroStep>();
            error = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "Enter steps, e.g. Ctrl+C, wait 100, Ctrl+V"; return false; }

            foreach (string raw in text.Split(','))
            {
                string s = raw.Trim();
                if (s.Length == 0) { error = "Empty step (write Comma for the , key)"; return false; }

                string lower = s.ToLowerInvariant();
                string num = null;
                foreach (string w in new[] { "wait ", "delay ", "sleep " })
                    if (lower.StartsWith(w, StringComparison.Ordinal)) num = s.Substring(w.Length).Trim();
                if (num != null)
                {
                    if (num.EndsWith("ms", StringComparison.OrdinalIgnoreCase)) num = num.Substring(0, num.Length - 2).Trim();
                    int ms;
                    if (!int.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out ms) || ms < 0 || ms > 60000)
                    {
                        error = "\"" + s + "\": wait must be 0–60000 ms";
                        return false;
                    }
                    steps.Add(new MacroStep { WaitMs = ms });
                    continue;
                }

                KeyCombo c;
                string e;
                if (!TryParseCombo(s, out c, out e)) { error = e; return false; }
                steps.Add(new MacroStep { Combo = c });
            }
            return true;
        }

        /// <summary>Returns null if the action is valid, otherwise a short error.</summary>
        public static string Validate(KeyAction a)
        {
            KeyCombo c;
            List<MacroStep> steps;
            string err;
            switch (a.Type)
            {
                case ActionType.Keys:
                    return TryParseCombo(a.Value, out c, out err) ? null : err;
                case ActionType.Macro:
                    return TryParseMacro(a.Value, out steps, out err) ? null : err;
                case ActionType.Text:
                    return string.IsNullOrEmpty(a.Value) ? "Enter the text to type" : null;
                case ActionType.Run:
                    return string.IsNullOrWhiteSpace(a.Value) ? "Enter a program, file, folder or URL" : null;
                default:
                    return null;
            }
        }

        /// <summary>Turns \n, \t and \\ escapes into real characters for the Type-text action.</summary>
        public static string Unescape(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == 't') { sb.Append('\t'); i++; continue; }
                    if (n == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }
}
