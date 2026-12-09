using System;
using System.Collections.Generic;
using System.IO;

namespace ZapretControlCenter
{
    public sealed class AppConfig
    {
        private readonly string _path;
        private readonly Dictionary<string, string> _values;

        public AppConfig()
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ZapretControlCenter");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, "config.ini");
            _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Load();
        }

        public string ZapretPath
        {
            get
            {
                string value;
                return _values.TryGetValue("ZapretPath", out value) ? value : null;
            }
        }

        public string LogPath
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ZapretControlCenter");
                return Path.Combine(dir, "control-center.log");
            }
        }

        public string Theme
        {
            get
            {
                string value;
                return _values.TryGetValue("Theme", out value) ? value : "dark";
            }
        }

        public string Effect
        {
            get
            {
                string value;
                return _values.TryGetValue("Effect", out value) ? value : "none";
            }
        }

        public string ThemeBackground
        {
            get { return Get("ThemeBackground"); }
        }

        public string ThemeCard
        {
            get { return Get("ThemeCard"); }
        }

        public string ThemeAccent
        {
            get { return Get("ThemeAccent"); }
        }

        public string ThemeText
        {
            get { return Get("ThemeText"); }
        }

        public string LogoStart
        {
            get { return Get("LogoStart"); }
        }

        public string LogoEnd
        {
            get { return Get("LogoEnd"); }
        }

        private string Get(string key)
        {
            string value;
            return _values.TryGetValue(key, out value) ? value : null;
        }

        public void SetZapretPath(string path)
        {
            _values["ZapretPath"] = path;
            Save();
        }

        public void SetTheme(string theme)
        {
            _values["Theme"] = theme;
            Save();
        }

        public void SetEffect(string effect)
        {
            _values["Effect"] = effect;
            Save();
        }

        public void SetLogoColors(string start, string end)
        {
            if (String.IsNullOrWhiteSpace(start))
                _values.Remove("LogoStart");
            else
                _values["LogoStart"] = start;

            if (String.IsNullOrWhiteSpace(end))
                _values.Remove("LogoEnd");
            else
                _values["LogoEnd"] = end;
            Save();
        }

        public void SetTheme(string theme, string background, string card, string accent, string text)
        {
            _values["Theme"] = theme;
            _values["ThemeBackground"] = background;
            _values["ThemeCard"] = card;
            _values["ThemeAccent"] = accent;
            _values["ThemeText"] = text;
            Save();
        }

        private void Load()
        {
            try
            {
                if (!File.Exists(_path))
                    return;

                foreach (string raw in File.ReadAllLines(_path))
                {
                    string line = raw.Trim();
                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                        continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key.Length > 0)
                        _values[key] = value;
                }
            }
            catch
            {
                // Config is optional.
            }
        }

        private void Save()
        {
            try
            {
                var lines = new List<string>();
                foreach (var pair in _values)
                    lines.Add(pair.Key + "=" + pair.Value);
                File.WriteAllLines(_path, lines.ToArray());
            }
            catch
            {
                // Config is optional.
            }
        }
    }
}
