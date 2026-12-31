namespace EscMark.Diagrams.Math;

internal sealed class MathSymbolTable
{
    private readonly Dictionary<string, (string Symbol, bool IsBigOp, bool IsSpacing)> _commands = new(StringComparer.Ordinal)
    {
        // Lowercase Greek
        ["alpha"] = ("\u03B1", false, false),
        ["beta"] = ("\u03B2", false, false),
        ["gamma"] = ("\u03B3", false, false),
        ["delta"] = ("\u03B4", false, false),
        ["epsilon"] = ("\u03B5", false, false),
        ["varepsilon"] = ("\u03B5", false, false),
        ["zeta"] = ("\u03B6", false, false),
        ["eta"] = ("\u03B7", false, false),
        ["theta"] = ("\u03B8", false, false),
        ["vartheta"] = ("\u03D1", false, false),
        ["iota"] = ("\u03B9", false, false),
        ["kappa"] = ("\u03BA", false, false),
        ["lambda"] = ("\u03BB", false, false),
        ["mu"] = ("\u03BC", false, false),
        ["nu"] = ("\u03BD", false, false),
        ["xi"] = ("\u03BE", false, false),
        ["omicron"] = ("\u03BF", false, false),
        ["pi"] = ("\u03C0", false, false),
        ["varpi"] = ("\u03D6", false, false),
        ["rho"] = ("\u03C1", false, false),
        ["varrho"] = ("\u03F1", false, false),
        ["sigma"] = ("\u03C3", false, false),
        ["varsigma"] = ("\u03C2", false, false),
        ["tau"] = ("\u03C4", false, false),
        ["upsilon"] = ("\u03C5", false, false),
        ["phi"] = ("\u03C6", false, false),
        ["varphi"] = ("\u03D5", false, false),
        ["chi"] = ("\u03C7", false, false),
        ["psi"] = ("\u03C8", false, false),
        ["omega"] = ("\u03C9", false, false),

        // Uppercase Greek
        ["Gamma"] = ("\u0393", false, false),
        ["Delta"] = ("\u0394", false, false),
        ["Theta"] = ("\u0398", false, false),
        ["Lambda"] = ("\u039B", false, false),
        ["Xi"] = ("\u039E", false, false),
        ["Pi"] = ("\u03A0", false, false),
        ["Sigma"] = ("\u03A3", false, false),
        ["Upsilon"] = ("\u03A5", false, false),
        ["Phi"] = ("\u03A6", false, false),
        ["Psi"] = ("\u03A8", false, false),
        ["Omega"] = ("\u03A9", false, false),

        // Big operators
        ["sum"] = ("\u2211", true, false),
        ["prod"] = ("\u220F", true, false),
        ["coprod"] = ("\u2210", true, false),
        ["int"] = ("\u222B", true, false),
        ["iint"] = ("\u222C", true, false),
        ["iiint"] = ("\u222D", true, false),
        ["oint"] = ("\u222E", true, false),
        ["bigcup"] = ("\u22C3", true, false),
        ["bigcap"] = ("\u22C2", true, false),
        ["bigvee"] = ("\u22C1", true, false),
        ["bigwedge"] = ("\u22C0", true, false),
        ["lim"] = ("lim", true, false),
        ["max"] = ("max", true, false),
        ["min"] = ("min", true, false),
        ["sup"] = ("sup", true, false),
        ["inf"] = ("inf", true, false),

        // Standard functions
        ["sin"] = ("sin", false, false),
        ["cos"] = ("cos", false, false),
        ["tan"] = ("tan", false, false),
        ["cot"] = ("cot", false, false),
        ["sec"] = ("sec", false, false),
        ["csc"] = ("csc", false, false),
        ["arcsin"] = ("arcsin", false, false),
        ["arccos"] = ("arccos", false, false),
        ["arctan"] = ("arctan", false, false),
        ["sinh"] = ("sinh", false, false),
        ["cosh"] = ("cosh", false, false),
        ["tanh"] = ("tanh", false, false),
        ["log"] = ("log", false, false),
        ["ln"] = ("ln", false, false),
        ["exp"] = ("exp", false, false),
        ["det"] = ("det", false, false),
        ["gcd"] = ("gcd", false, false),
        ["deg"] = ("deg", false, false),
        ["dim"] = ("dim", false, false),
        ["ker"] = ("ker", false, false),

        // Binary operators & relations
        ["pm"] = ("\u00B1", false, true),
        ["mp"] = ("\u2213", false, true),
        ["times"] = ("\u00D7", false, true),
        ["div"] = ("\u00F7", false, true),
        ["cdot"] = ("\u22C5", false, true),
        ["ast"] = ("\u2217", false, true),
        ["star"] = ("\u22C6", false, true),
        ["circ"] = ("\u2218", false, true),
        ["oplus"] = ("\u2295", false, true),
        ["otimes"] = ("\u2297", false, true),
        ["leq"] = ("\u2264", false, true),
        ["le"] = ("\u2264", false, true),
        ["geq"] = ("\u2265", false, true),
        ["ge"] = ("\u2265", false, true),
        ["neq"] = ("\u2260", false, true),
        ["ne"] = ("\u2260", false, true),
        ["approx"] = ("\u2248", false, true),
        ["equiv"] = ("\u2261", false, true),
        ["sim"] = ("\u223C", false, true),
        ["simeq"] = ("\u2243", false, true),
        ["cong"] = ("\u2245", false, true),
        ["propto"] = ("\u221D", false, true),
        ["ll"] = ("\u226A", false, true),
        ["gg"] = ("\u226B", false, true),

        // Set & logic
        ["in"] = ("\u2208", false, true),
        ["notin"] = ("\u2209", false, true),
        ["ni"] = ("\u220B", false, true),
        ["subset"] = ("\u2282", false, true),
        ["subseteq"] = ("\u2286", false, true),
        ["supset"] = ("\u2283", false, true),
        ["supseteq"] = ("\u2287", false, true),
        ["cup"] = ("\u222A", false, true),
        ["cap"] = ("\u2229", false, true),
        ["setminus"] = ("\u2216", false, true),
        ["emptyset"] = ("\u2205", false, false),
        ["varnothing"] = ("\u2205", false, false),
        ["forall"] = ("\u2200", false, false),
        ["exists"] = ("\u2203", false, false),
        ["nexists"] = ("\u2204", false, false),
        ["neg"] = ("\u00AC", false, false),
        ["land"] = ("\u2227", false, true),
        ["lor"] = ("\u2228", false, true),

        // Arrows
        ["to"] = ("\u2192", false, true),
        ["rightarrow"] = ("\u2192", false, true),
        ["leftarrow"] = ("\u2190", false, true),
        ["gets"] = ("\u2190", false, true),
        ["leftrightarrow"] = ("\u2194", false, true),
        ["Rightarrow"] = ("\u21D2", false, true),
        ["Leftarrow"] = ("\u21D0", false, true),
        ["Leftrightarrow"] = ("\u21D4", false, true),
        ["iff"] = ("\u21D4", false, true),
        ["implies"] = ("\u21D2", false, true),
        ["mapsto"] = ("\u21A6", false, true),
        ["uparrow"] = ("\u2191", false, false),
        ["downarrow"] = ("\u2193", false, false),

        // Miscellaneous
        ["infty"] = ("\u221E", false, false),
        ["partial"] = ("\u2202", false, false),
        ["nabla"] = ("\u2207", false, false),
        ["ell"] = ("\u2113", false, false),
        ["hbar"] = ("\u210F", false, false),
        ["Re"] = ("\u211C", false, false),
        ["Im"] = ("\u2111", false, false),
        ["aleph"] = ("\u2135", false, false),
        ["dots"] = ("\u2026", false, false),
        ["ldots"] = ("\u2026", false, false),
        ["cdots"] = ("\u22EF", false, false),
        ["vdots"] = ("\u22EE", false, false),
        ["ddots"] = ("\u22F1", false, false),
        ["prime"] = ("\u2032", false, false),
        ["angle"] = ("\u2220", false, false),
        ["perp"] = ("\u22A5", false, true),
        ["parallel"] = ("\u2225", false, true),
        ["therefore"] = ("\u2234", false, true),
        ["because"] = ("\u2235", false, true),
        ["langle"] = ("\u27E8", false, false),
        ["rangle"] = ("\u27E9", false, false),
        ["lceil"] = ("\u2308", false, false),
        ["rceil"] = ("\u2309", false, false),
        ["lfloor"] = ("\u230A", false, false),
        ["rfloor"] = ("\u230B", false, false),
        ["{"] = ("{", false, false),
        ["}"] = ("}", false, false),
        ["%"] = ("%", false, false),
        ["$"] = ("$", false, false),
        ["&"] = ("&", false, false),
        ["_"] = ("_", false, false)
    };

    private readonly Dictionary<char, string> _blackboard = new()
    {
        ['R'] = "\u211D",
        ['N'] = "\u2115",
        ['Z'] = "\u2124",
        ['Q'] = "\u211A",
        ['C'] = "\u2102",
        ['P'] = "\u2119",
        ['E'] = "\U0001D53C",
        ['H'] = "\u210D"
    };

    public bool TryLookup(string command, out string symbol, out bool isBigOperator, out bool isSpacing)
    {
        if (_commands.TryGetValue(command, out var entry))
        {
            symbol = entry.Symbol;
            isBigOperator = entry.IsBigOp;
            isSpacing = entry.IsSpacing;
            return true;
        }

        symbol = string.Empty;
        isBigOperator = false;
        isSpacing = false;
        return false;
    }

    public string ToBlackboard(string text)
    {
        if (text.Length == 1 && _blackboard.TryGetValue(text[0], out var mapped))
        {
            return mapped;
        }

        return text;
    }
}
