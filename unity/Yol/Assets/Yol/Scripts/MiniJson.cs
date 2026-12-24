using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Yol.Game
{
    // Just enough JSON to read a glTF header: objects -> Dictionary, arrays -> List, numbers -> double.
    public static class MiniJson
    {
        public static object Parse(string s)
        {
            int i = 0;
            return Value(s, ref i);
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i); i++;                       // ':'
                    d[k] = Value(s, ref i);
                    Ws(s, ref i);
                    if (s[i++] == '}') return d;             // else ','
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (s[i++] == ']') return l;
                }
            }
            if (c == '"') return Str(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;                                             // opening quote
            while (s[i] != '"')
            {
                char c = s[i++];
                if (c != '\\') { sb.Append(c); continue; }
                c = s[i++];
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u': sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: sb.Append(c); break;
                }
            }
            i++;
            return sb.ToString();
        }

        // Convenience accessors.
        public static Dictionary<string, object> Obj(object o) => (Dictionary<string, object>)o;
        public static List<object> Arr(object o) => (List<object>)o;
        public static List<object> Arr(Dictionary<string, object> d, string k) => d.TryGetValue(k, out object v) && v != null ? (List<object>)v : new List<object>();
        public static int Int(Dictionary<string, object> d, string k, int def = -1) => d.TryGetValue(k, out object v) && v != null ? (int)(double)v : def;
        public static string Str(Dictionary<string, object> d, string k, string def = "") => d.TryGetValue(k, out object v) && v != null ? (string)v : def;
        public static float Num(Dictionary<string, object> d, string k, float def) => d.TryGetValue(k, out object v) && v is double x ? (float)x : def;
        public static float[] Floats(Dictionary<string, object> d, string k, float[] def)
        {
            if (!d.TryGetValue(k, out object v) || v == null) return def;
            var l = (List<object>)v;
            var f = new float[l.Count];
            for (int i = 0; i < f.Length; i++) f[i] = (float)(double)l[i];
            return f;
        }
    }
}
