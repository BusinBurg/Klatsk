using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Avalonia.Input;
using SkiaSharp;

namespace Screenshoter
{
    // Всё, что можно сделать на экране выбора области.
    // Номера хранятся в настройках, поэтому новое добавляется только в конец.
    enum Act
    {
        None, Full, Copy, Save, SaveAs, Close, Undo, Redo,
        Area, Pen, Marker, Line, Arrow, Rect, Ellipse, Text, Blur,
        Reset,   // сбросить выделение (только для мыши)
        Window   // выделить окно под курсором
    }

    enum StartMode { Area, Full, Window }

    class ActInfo
    {
        public Act Act;
        public string Name => L.T("act." + Act);
        public Combo Default;
        ActInfo(Act a, Combo d) { Act = a; Default = d; }

        static Combo P(Key k, Mods extra = Mods.None) { return new Combo(k, Combo.Primary | extra); }

        public static readonly ActInfo[] Actions = {
            new ActInfo(Act.Full, P(Key.A)),
            new ActInfo(Act.Window, new Combo(Key.W)),
            new ActInfo(Act.Copy, P(Key.C)),
            new ActInfo(Act.Save, P(Key.S)),
            new ActInfo(Act.SaveAs, P(Key.S, Mods.Shift)),
            new ActInfo(Act.Undo, P(Key.Z)),
            new ActInfo(Act.Redo, Os.IsMac ? P(Key.Z, Mods.Shift) : P(Key.Y)),
            new ActInfo(Act.Close, new Combo(Key.Escape))
        };
        public static readonly ActInfo[] Tools = {
            new ActInfo(Act.Area, new Combo(Key.V)),
            new ActInfo(Act.Pen, new Combo(Key.P)),
            new ActInfo(Act.Marker, new Combo(Key.M)),
            new ActInfo(Act.Line, new Combo(Key.L)),
            new ActInfo(Act.Arrow, new Combo(Key.A)),
            new ActInfo(Act.Rect, new Combo(Key.R)),
            new ActInfo(Act.Ellipse, new Combo(Key.O)),
            new ActInfo(Act.Text, new Combo(Key.T)),
            new ActInfo(Act.Blur, new Combo(Key.B))
        };
        public static IEnumerable<ActInfo> All
        {
            get
            {
                foreach (ActInfo a in Actions) yield return a;
                foreach (ActInfo a in Tools) yield return a;
            }
        }
        public static ActInfo Of(Act a)
        {
            foreach (ActInfo i in All) if (i.Act == a) return i;
            return null;
        }
        public static bool IsTool(Act a) { return a >= Act.Area && a <= Act.Blur; }
    }

    class Settings
    {
        // Print Screen на Linux обычно занят системным скриншотером, а на Mac его нет
        public static readonly Combo DefaultArea = new Combo(Key.D1, Mods.Ctrl | Mods.Shift);
        public static readonly Combo DefaultFull = new Combo(Key.D2, Mods.Ctrl | Mods.Shift);
        public static readonly Combo DefaultWindow = new Combo(Key.D3, Mods.Ctrl | Mods.Shift);

        public Combo AreaKey = DefaultArea;
        public Combo FullKey = DefaultFull;
        public Combo WindowKey = DefaultWindow;
        public Dictionary<Act, Combo> Keymap = new Dictionary<Act, Combo>();
        public Act RightClick = Act.Reset;
        public Act DoubleClick = Act.Copy;
        public SKColor Color = new SKColor(232, 38, 38);
        public int Level = 1;            // толщина: 0, 1, 2
        public string Folder = "";       // пусто = «Загрузки»
        public string LastSaveAs = "";
        public string Language = "";     // пусто = как в системе
        public bool Notify = true;
        public bool Animations = true;
        public bool FirstRun = true;
        public string File { get; private set; }

        public Settings()
        {
            foreach (ActInfo a in ActInfo.All) Keymap[a.Act] = a.Default;
        }

        public static string DefaultFile => Path.Combine(Os.ConfigDir, "settings.ini");

        public string SaveFolder => Folder.Length > 0 ? Folder : Os.Downloads;

        public Act ActFor(Combo k)
        {
            if (k.IsNone) return Act.None;
            foreach (KeyValuePair<Act, Combo> p in Keymap) if (p.Value == k) return p.Key;
            return Act.None;
        }

        public static Settings Load(string file)
        {
            Settings s = new Settings();
            s.File = file;
            if (!System.IO.File.Exists(file)) return s;
            s.FirstRun = false;
            try
            {
                foreach (string line in System.IO.File.ReadAllLines(file, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i).Trim().TrimStart('﻿'), v = line.Substring(i + 1).Trim();
                    int n;
                    bool num = int.TryParse(v, out n);
                    if (k == "folder") s.Folder = v;
                    else if (k == "lastSaveAs") s.LastSaveAs = v;
                    else if (k == "lang") s.Language = v;
                    else if (k == "area") s.AreaKey = Combo.Parse(v);
                    else if (k == "full") s.FullKey = Combo.Parse(v);
                    else if (k == "window") s.WindowKey = Combo.Parse(v);
                    else if (k.StartsWith("key."))
                    {
                        foreach (ActInfo a in ActInfo.All)
                            if (k == "key." + a.Act) s.Keymap[a.Act] = Combo.Parse(v);
                    }
                    else if (!num) continue;
                    else if (k == "notify") s.Notify = n != 0;
                    else if (k == "animations") s.Animations = n != 0;
                    else if (k == "color") s.Color = new SKColor((uint)n).WithAlpha(255);
                    else if (k == "level") s.Level = Math.Max(0, Math.Min(2, n));
                    else if (k == "rightClick" && Enum.IsDefined(typeof(Act), n)) s.RightClick = (Act)n;
                    else if (k == "doubleClick" && Enum.IsDefined(typeof(Act), n)) s.DoubleClick = (Act)n;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(File)));
                List<string> l = new List<string>();
                l.Add("area=" + AreaKey);
                l.Add("full=" + FullKey);
                l.Add("window=" + WindowKey);
                l.Add("folder=" + Folder);
                l.Add("lastSaveAs=" + LastSaveAs);
                l.Add("lang=" + Language);
                l.Add("notify=" + (Notify ? 1 : 0));
                l.Add("animations=" + (Animations ? 1 : 0));
                l.Add("color=" + (int)(uint)Color);
                l.Add("level=" + Level);
                l.Add("rightClick=" + (int)RightClick);
                l.Add("doubleClick=" + (int)DoubleClick);
                foreach (KeyValuePair<Act, Combo> p in Keymap) l.Add("key." + p.Key + "=" + p.Value);
                System.IO.File.WriteAllLines(File, l.ToArray(), new UTF8Encoding(false));
                FirstRun = false;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
