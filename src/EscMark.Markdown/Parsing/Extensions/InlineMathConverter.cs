using System.Text;

namespace EscMark.Markdown.Parsing.Extensions;

/// <summary>
/// Converts common inline LaTeX math expressions into readable Unicode text without external rendering dependencies.
/// </summary>
internal sealed class InlineMathConverter
{
    private static readonly Dictionary<string, string> Commands = new(StringComparer.Ordinal)
    {
        ["alpha"] = "\u03B1",
        ["beta"] = "\u03B2",
        ["gamma"] = "\u03B3",
        ["delta"] = "\u03B4",
        ["epsilon"] = "\u03B5",
        ["varepsilon"] = "\u03B5",
        ["zeta"] = "\u03B6",
        ["eta"] = "\u03B7",
        ["theta"] = "\u03B8",
        ["iota"] = "\u03B9",
        ["kappa"] = "\u03BA",
        ["lambda"] = "\u03BB",
        ["mu"] = "\u03BC",
        ["nu"] = "\u03BD",
        ["xi"] = "\u03BE",
        ["pi"] = "\u03C0",
        ["rho"] = "\u03C1",
        ["sigma"] = "\u03C3",
        ["tau"] = "\u03C4",
        ["upsilon"] = "\u03C5",
        ["phi"] = "\u03C6",
        ["varphi"] = "\u03C6",
        ["chi"] = "\u03C7",
        ["psi"] = "\u03C8",
        ["omega"] = "\u03C9",
        ["Gamma"] = "\u0393",
        ["Delta"] = "\u0394",
        ["Theta"] = "\u0398",
        ["Lambda"] = "\u039B",
        ["Xi"] = "\u039E",
        ["Pi"] = "\u03A0",
        ["Sigma"] = "\u03A3",
        ["Upsilon"] = "\u03A5",
        ["Phi"] = "\u03A6",
        ["Psi"] = "\u03A8",
        ["Omega"] = "\u03A9",
        ["pm"] = "\u00B1",
        ["times"] = "\u00D7",
        ["div"] = "\u00F7",
        ["cdot"] = "\u00B7",
        ["leq"] = "\u2264",
        ["le"] = "\u2264",
        ["geq"] = "\u2265",
        ["ge"] = "\u2265",
        ["neq"] = "\u2260",
        ["ne"] = "\u2260",
        ["approx"] = "\u2248",
        ["equiv"] = "\u2261",
        ["infty"] = "\u221E",
        ["partial"] = "\u2202",
        ["nabla"] = "\u2207",
        ["in"] = "\u2208",
        ["notin"] = "\u2209",
        ["subset"] = "\u2282",
        ["cup"] = "\u222A",
        ["cap"] = "\u2229",
        ["forall"] = "\u2200",
        ["exists"] = "\u2203",
        ["to"] = "\u2192",
        ["rightarrow"] = "\u2192",
        ["Rightarrow"] = "\u21D2",
        ["leftrightarrow"] = "\u2194",
        ["sqrt"] = "\u221A",
        ["sum"] = "\u2211",
        ["prod"] = "\u220F",
        ["int"] = "\u222B",
    };

    internal string ConvertToUnicode(ReadOnlySpan<char> tex)
    {
        if (tex.IsEmpty)
        {
            return string.Empty;
        }

        StringBuilder sb = new(tex.Length);
        int i = 0;
        while (i < tex.Length)
        {
            char ch = tex[i];
            if (ch == '\\' && i + 1 < tex.Length)
            {
                if (char.IsAsciiLetter(tex[i + 1]))
                {
                    int start = i + 1;
                    int end = start;
                    while (end < tex.Length && char.IsAsciiLetter(tex[end]))
                    {
                        end++;
                    }

                    string cmd = tex[start..end].ToString();
                    if (Commands.TryGetValue(cmd, out string? glyph))
                    {
                        sb.Append(glyph);
                    }
                    else
                    {
                        sb.Append('\\');
                        sb.Append(cmd);
                    }

                    i = end;
                    continue;
                }

                sb.Append(tex[i + 1]);
                i += 2;
                continue;
            }

            if (ch == '^' && i + 1 < tex.Length)
            {
                if (tex[i + 1] == '{')
                {
                    int close = tex[(i + 2)..].IndexOf('}');
                    if (close >= 0)
                    {
                        AppendSuperscript(sb, tex.Slice(i + 2, close));
                        i += close + 3;
                        continue;
                    }
                }
                else
                {
                    AppendSuperscript(sb, tex.Slice(i + 1, 1));
                    i += 2;
                    continue;
                }
            }

            if (ch == '_' && i + 1 < tex.Length)
            {
                if (tex[i + 1] == '{')
                {
                    int close = tex[(i + 2)..].IndexOf('}');
                    if (close >= 0)
                    {
                        AppendSubscript(sb, tex.Slice(i + 2, close));
                        i += close + 3;
                        continue;
                    }
                }
                else
                {
                    AppendSubscript(sb, tex.Slice(i + 1, 1));
                    i += 2;
                    continue;
                }
            }

            if (ch is not ('{' or '}'))
            {
                sb.Append(ch);
            }

            i++;
        }

        return sb.ToString();
    }

    private static void AppendSuperscript(StringBuilder sb, ReadOnlySpan<char> chars)
    {
        for (int i = 0; i < chars.Length; i++)
        {
            char mapped = chars[i] switch
            {
                '0' => '\u2070',
                '1' => '\u00B9',
                '2' => '\u00B2',
                '3' => '\u00B3',
                '4' => '\u2074',
                '5' => '\u2075',
                '6' => '\u2076',
                '7' => '\u2077',
                '8' => '\u2078',
                '9' => '\u2079',
                'n' => '\u207F',
                'i' => '\u2071',
                '+' => '\u207A',
                '-' => '\u207B',
                _ => '\0',
            };
            if (mapped != '\0')
            {
                sb.Append(mapped);
            }
            else
            {
                sb.Append('^');
                sb.Append(chars[i]);
            }
        }
    }

    private static void AppendSubscript(StringBuilder sb, ReadOnlySpan<char> chars)
    {
        for (int i = 0; i < chars.Length; i++)
        {
            char mapped = chars[i] switch
            {
                '0' => '\u2080',
                '1' => '\u2081',
                '2' => '\u2082',
                '3' => '\u2083',
                '4' => '\u2084',
                '5' => '\u2085',
                '6' => '\u2086',
                '7' => '\u2087',
                '8' => '\u2088',
                '9' => '\u2089',
                'i' => '\u1D62',
                'n' => '\u2099',
                '+' => '\u208A',
                '-' => '\u208B',
                _ => '\0',
            };
            if (mapped != '\0')
            {
                sb.Append(mapped);
            }
            else
            {
                sb.Append('_');
                sb.Append(chars[i]);
            }
        }
    }
}
