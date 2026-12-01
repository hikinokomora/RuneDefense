using System.Collections.Generic;

namespace RuneDefense.UI
{
    /// <summary>Cached decimal strings so HUD updates never format numbers at runtime.</summary>
    public static class NumberText
    {
        private const int Cached = 1000;
        private static readonly string[] s_values = Build();

        public static string Get(int value)
        {
            return value >= 0 && value < Cached ? s_values[value] : value.ToString();
        }

        private static string[] Build()
        {
            var values = new string[Cached];
            for (var i = 0; i < Cached; i++) values[i] = i.ToString();
            return values;
        }

        /// <summary>"prefix N suffix" strings, built once per distinct N.</summary>
        public sealed class Template
        {
            private readonly string _prefix;
            private readonly string _suffix;
            private readonly Dictionary<int, string> _cache = new Dictionary<int, string>(64);

            public Template(string prefix, string suffix = "")
            {
                _prefix = prefix;
                _suffix = suffix;
            }

            public string Get(int value)
            {
                if (_cache.TryGetValue(value, out var text)) return text;
                text = _prefix + NumberText.Get(value) + _suffix;
                _cache[value] = text;
                return text;
            }
        }
    }
}
