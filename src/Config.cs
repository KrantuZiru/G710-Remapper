using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace G710Remap
{
    internal enum ActionType
    {
        None,
        Keys,
        Macro,
        Text,
        Run,
        Bank1,
        Bank2,
        Bank3
    }

    internal sealed class KeyAction
    {
        public ActionType Type;
        public string Value = "";

        public KeyAction() { }
        public KeyAction(ActionType type, string value) { Type = type; Value = value ?? ""; }
        public KeyAction Clone() { return new KeyAction(Type, Value); }
    }

    internal static class UiFont
    {
        /// <summary>Microsoft Sans Serif is the scalable version of Windows 9x's own MS Sans Serif.</summary>
        public static System.Drawing.Font Make(bool segoe, float size, System.Drawing.FontStyle style)
        {
            return new System.Drawing.Font(segoe ? "Segoe UI" : "Microsoft Sans Serif", size, style);
        }
    }

    internal sealed class Config
    {
        public const int BankCount = 3;
        public static readonly string[] GKeys = { "G1", "G2", "G3", "G4", "G5", "G6" };
        public static readonly string[] MKeys = { "M1", "M2", "M3", "MR" };

        /// <summary>[bank, 0..5] = G1..G6 per bank.</summary>
        public KeyAction[,] G = new KeyAction[BankCount, 6];
        /// <summary>M1, M2, M3, MR — shared by all banks.</summary>
        public KeyAction[] M = new KeyAction[4];
        /// <summary>Segoe UI instead of the classic Windows font.</summary>
        public bool SegoeFont;
        /// <summary>Plain Windows colours instead of the Windows ME look.</summary>
        public bool OldLook;

        public static string Folder
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "G710Remap");
            }
        }

        public static string FilePath { get { return Path.Combine(Folder, "config.ini"); } }

        public static Config Default()
        {
            var c = new Config();
            for (int b = 0; b < BankCount; b++)
                for (int i = 0; i < 6; i++)
                    c.G[b, i] = new KeyAction();
            // Bank 1 ships as F13-F18: keys no physical keyboard has, so they never clash in games.
            for (int i = 0; i < 6; i++) c.G[0, i] = new KeyAction(ActionType.Keys, "F" + (13 + i));
            c.M[0] = new KeyAction(ActionType.Bank1, "");
            c.M[1] = new KeyAction(ActionType.Bank2, "");
            c.M[2] = new KeyAction(ActionType.Bank3, "");
            c.M[3] = new KeyAction();
            return c;
        }

        public Config Clone()
        {
            var c = new Config();
            for (int b = 0; b < BankCount; b++)
                for (int i = 0; i < 6; i++)
                    c.G[b, i] = G[b, i].Clone();
            for (int i = 0; i < 4; i++) c.M[i] = M[i].Clone();
            c.SegoeFont = SegoeFont;
            c.OldLook = OldLook;
            return c;
        }

        public static Config Load()
        {
            Config c = Default();
            try
            {
                if (!File.Exists(FilePath)) return c;
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.TrimEnd('\r');
                    if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string rest = line.Substring(eq + 1);
                    if (key.Equals("Font", StringComparison.OrdinalIgnoreCase))
                    {
                        c.SegoeFont = rest.Trim().Equals("Segoe", StringComparison.OrdinalIgnoreCase);
                        continue;
                    }
                    if (key.Equals("Look", StringComparison.OrdinalIgnoreCase))
                    {
                        c.OldLook = rest.Trim().Equals("Old", StringComparison.OrdinalIgnoreCase);
                        continue;
                    }
                    int tab = rest.IndexOf('\t');
                    string typeName = tab >= 0 ? rest.Substring(0, tab) : rest;
                    string value = tab >= 0 ? rest.Substring(tab + 1) : "";

                    ActionType type;
                    if (!Enum.TryParse(typeName.Trim(), true, out type) || !Enum.IsDefined(typeof(ActionType), type)) continue;
                    var action = new KeyAction(type, value);

                    // Keys look like "Bank1.G3" or "M2"
                    if (key.StartsWith("Bank", StringComparison.OrdinalIgnoreCase))
                    {
                        int dot = key.IndexOf('.');
                        int bank;
                        if (dot < 0 || !int.TryParse(key.Substring(4, dot - 4), out bank)) continue;
                        int gi = Array.IndexOf(GKeys, key.Substring(dot + 1).ToUpperInvariant());
                        if (bank < 1 || bank > BankCount || gi < 0) continue;
                        c.G[bank - 1, gi] = action;
                    }
                    else
                    {
                        int mi = Array.IndexOf(MKeys, key.ToUpperInvariant());
                        if (mi >= 0) c.M[mi] = action;
                    }
                }
            }
            catch
            {
                // Unreadable config: fall back to defaults rather than refusing to start.
            }
            return c;
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# G710+ Remapper settings. Format: Key=Type<TAB>Value");
            for (int b = 0; b < BankCount; b++)
                for (int i = 0; i < 6; i++)
                    Append(sb, "Bank" + (b + 1) + "." + GKeys[i], G[b, i]);
            for (int i = 0; i < 4; i++) Append(sb, MKeys[i], M[i]);
            sb.AppendLine("Font=" + (SegoeFont ? "Segoe" : "Classic"));
            sb.AppendLine("Look=" + (OldLook ? "Old" : "WindowsME"));

            Directory.CreateDirectory(Folder);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }

        private static void Append(StringBuilder sb, string key, KeyAction a)
        {
            string v = (a.Value ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            sb.Append(key).Append('=').Append(a.Type.ToString()).Append('\t').Append(v).AppendLine();
        }
    }
}
