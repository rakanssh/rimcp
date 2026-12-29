using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// Reads JSON the way .NET Framework's JavaScriptSerializer did for these checks, which .NET 10 lacks:
// objects as Dictionary<string, object>, arrays as ArrayList, whole numbers as int (or long, when
// larger), other numbers as decimal, and true, false and null as themselves.
internal sealed class MiniJson
{
    public T Deserialize<T>(string json)
    {
        int at = 0;
        object value = Value(json, ref at);
        Space(json, ref at);
        if (at != json.Length)
        {
            throw new FormatException("Unexpected text after JSON at " + at);
        }
        return (T)value;
    }

    private static object Value(string s, ref int at)
    {
        Space(s, ref at);
        if (at >= s.Length)
        {
            throw new FormatException("Unexpected end of JSON");
        }
        char c = s[at];
        if (c == '{')
        {
            Dictionary<string, object> obj = new Dictionary<string, object>();
            at++;
            Space(s, ref at);
            if (s[at] == '}')
            {
                at++;
                return obj;
            }
            while (true)
            {
                Space(s, ref at);
                string key = Text(s, ref at);
                Space(s, ref at);
                Expect(s, ref at, ':');
                obj[key] = Value(s, ref at);
                Space(s, ref at);
                if (s[at] == ',')
                {
                    at++;
                    continue;
                }
                Expect(s, ref at, '}');
                return obj;
            }
        }
        if (c == '[')
        {
            ArrayList list = new ArrayList();
            at++;
            Space(s, ref at);
            if (s[at] == ']')
            {
                at++;
                return list;
            }
            while (true)
            {
                list.Add(Value(s, ref at));
                Space(s, ref at);
                if (s[at] == ',')
                {
                    at++;
                    continue;
                }
                Expect(s, ref at, ']');
                return list;
            }
        }
        if (c == '"')
        {
            return Text(s, ref at);
        }
        if (Word(s, ref at, "true"))
        {
            return true;
        }
        if (Word(s, ref at, "false"))
        {
            return false;
        }
        if (Word(s, ref at, "null"))
        {
            return null;
        }
        int start = at;
        while (at < s.Length && "+-0123456789.eE".IndexOf(s[at]) >= 0)
        {
            at++;
        }
        string number = s.Substring(start, at - start);
        if (number.Length == 0)
        {
            throw new FormatException("Unexpected '" + c + "' in JSON at " + start);
        }
        int whole;
        if (int.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out whole))
        {
            return whole;
        }
        long big;
        if (long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out big))
        {
            return big;
        }
        return decimal.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private static string Text(string s, ref int at)
    {
        Expect(s, ref at, '"');
        StringBuilder text = new StringBuilder();
        while (s[at] != '"')
        {
            char c = s[at++];
            if (c != '\\')
            {
                text.Append(c);
                continue;
            }
            char e = s[at++];
            switch (e)
            {
                case 'b': text.Append('\b'); break;
                case 'f': text.Append('\f'); break;
                case 'n': text.Append('\n'); break;
                case 'r': text.Append('\r'); break;
                case 't': text.Append('\t'); break;
                case 'u':
                    text.Append((char)int.Parse(s.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    at += 4;
                    break;
                default: text.Append(e); break;
            }
        }
        at++;
        return text.ToString();
    }

    private static bool Word(string s, ref int at, string word)
    {
        if (string.CompareOrdinal(s, at, word, 0, word.Length) != 0)
        {
            return false;
        }
        at += word.Length;
        return true;
    }

    private static void Expect(string s, ref int at, char c)
    {
        if (at >= s.Length || s[at] != c)
        {
            throw new FormatException("Expected '" + c + "' in JSON at " + at);
        }
        at++;
    }

    private static void Space(string s, ref int at)
    {
        while (at < s.Length && char.IsWhiteSpace(s[at]))
        {
            at++;
        }
    }
}
