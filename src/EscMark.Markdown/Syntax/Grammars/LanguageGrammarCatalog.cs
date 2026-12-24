using EscMark.Markdown.Abstractions.Syntax;

namespace EscMark.Markdown.Syntax;

/// <summary>
/// Built-in catalog of declarative <see cref="LanguageGrammar"/> definitions.
/// </summary>
internal static class LanguageGrammarCatalog
{
    public static LanguageGrammar CSharp { get; } = new(
        ["abstract", "and", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "dynamic", "else", "enum", "event", "explicit", "extension", "extern", "false", "field", "file", "finally", "fixed", "float", "for", "foreach", "get", "global", "goto", "if", "implicit", "in", "init", "int", "interface", "internal", "is", "lock", "long", "nameof", "namespace", "new", "nint", "not", "nuint", "null", "object", "operator", "or", "out", "override", "params", "partial", "private", "protected", "public", "readonly", "record", "ref", "required", "return", "sbyte", "scoped", "sealed", "set", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "value", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield"],
        ["ReadOnlySpan", "Span", "Memory", "ReadOnlyMemory", "Task", "ValueTask", "CancellationToken", "Guid", "DateTime", "DateTimeOffset", "TimeSpan", "StringBuilder", "List", "Dictionary", "HashSet", "FrozenSet", "FrozenDictionary", "Exception", "ArgumentException", "ArgumentNullException", "ArgumentOutOfRangeException", "InvalidOperationException", "Console", "Math", "MathF", "Environment", "Path", "File", "Directory"],
        "//",
        LexicalFeatures.SlashStarBlockComments | LexicalFeatures.SingleQuoteStrings);

    public static LanguageGrammar JavaScript { get; } = new(
        ["async", "await", "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete", "do", "else", "export", "extends", "finally", "for", "from", "function", "if", "import", "in", "instanceof", "let", "new", "of", "return", "static", "super", "switch", "this", "throw", "try", "typeof", "var", "void", "while", "with", "yield"],
        ["Array", "BigInt", "Boolean", "Date", "Error", "false", "Map", "Math", "NaN", "null", "Number", "Object", "Promise", "RegExp", "Set", "String", "Symbol", "true", "undefined"],
        "//",
        LexicalFeatures.SlashStarBlockComments | LexicalFeatures.SingleQuoteStrings | LexicalFeatures.BacktickStrings,
        isTypeScript: false);

    public static LanguageGrammar TypeScript { get; } = new(
        ["abstract", "as", "asserts", "async", "await", "break", "case", "catch", "class", "const", "continue", "declare", "default", "delete", "do", "else", "enum", "export", "extends", "false", "finally", "for", "from", "function", "get", "if", "implements", "import", "in", "infer", "instanceof", "interface", "is", "keyof", "let", "namespace", "new", "null", "of", "override", "private", "protected", "public", "readonly", "return", "satisfies", "set", "static", "super", "switch", "this", "throw", "true", "try", "type", "typeof", "undefined", "using", "var", "while", "yield"],
        ["any", "bigint", "boolean", "never", "number", "object", "string", "symbol", "unknown", "void"],
        "//",
        LexicalFeatures.SlashStarBlockComments | LexicalFeatures.SingleQuoteStrings | LexicalFeatures.BacktickStrings,
        isTypeScript: true);

    public static LanguageGrammar Rust { get; } = new(
        ["as", "async", "await", "break", "const", "continue", "crate", "dyn", "else", "enum", "extern", "fn", "for", "if", "impl", "in", "let", "loop", "match", "mod", "move", "mut", "pub", "ref", "return", "self", "Self", "static", "struct", "super", "trait", "type", "unsafe", "use", "where", "while"],
        ["bool", "char", "f32", "f64", "false", "i8", "i16", "i32", "i64", "i128", "isize", "None", "Ok", "Err", "Option", "Result", "Some", "str", "String", "true", "u8", "u16", "u32", "u64", "u128", "usize", "Vec"],
        "//",
        LexicalFeatures.SlashStarBlockComments);

    public static LanguageGrammar Go { get; } = new(
        ["break", "case", "chan", "const", "continue", "default", "defer", "else", "fallthrough", "for", "func", "go", "goto", "if", "import", "interface", "map", "package", "range", "return", "select", "struct", "switch", "type", "var"],
        ["any", "bool", "byte", "comparable", "error", "false", "float32", "float64", "int", "int8", "int16", "int32", "int64", "iota", "nil", "rune", "string", "true", "uint", "uint8", "uint16", "uint32", "uint64", "uintptr"],
        "//",
        LexicalFeatures.SlashStarBlockComments | LexicalFeatures.SingleQuoteStrings | LexicalFeatures.BacktickStrings);

    public static LanguageGrammar Python { get; } = new(
        ["and", "as", "assert", "async", "await", "break", "case", "class", "continue", "def", "del", "elif", "else", "except", "finally", "for", "from", "global", "if", "import", "in", "is", "lambda", "match", "nonlocal", "not", "or", "pass", "raise", "return", "try", "while", "with", "yield"],
        ["bool", "bytes", "dict", "False", "float", "int", "list", "None", "object", "set", "str", "True", "tuple"],
        "#",
        LexicalFeatures.SingleQuoteStrings);

    public static LanguageGrammar Sql { get; } = new(
        ["add", "all", "alter", "and", "as", "asc", "between", "by", "case", "check", "constraint", "create", "default", "delete", "desc", "distinct", "drop", "else", "end", "exists", "foreign", "from", "full", "group", "having", "in", "index", "inner", "insert", "into", "is", "join", "key", "left", "like", "limit", "not", "null", "offset", "on", "or", "order", "outer", "primary", "references", "returning", "right", "select", "set", "table", "then", "union", "unique", "update", "values", "view", "when", "where", "with"],
        ["bigint", "boolean", "char", "date", "decimal", "float", "int", "integer", "json", "jsonb", "numeric", "real", "serial", "smallint", "text", "timestamp", "uuid", "varchar"],
        "--",
        LexicalFeatures.SlashStarBlockComments | LexicalFeatures.SingleQuoteStrings | LexicalFeatures.CaseInsensitiveKeywords);

    public static LanguageGrammar Bash { get; } = new(
        ["case", "do", "done", "elif", "else", "esac", "export", "fi", "for", "function", "if", "in", "local", "readonly", "return", "set", "shift", "then", "unset", "until", "while"],
        ["cd", "echo", "eval", "exec", "exit", "false", "grep", "printf", "pwd", "read", "rg", "sed", "test", "true"],
        "#",
        LexicalFeatures.SingleQuoteStrings | LexicalFeatures.BacktickStrings);

    public static LanguageGrammar Css { get; } = new(
        ["@import", "@keyframes", "@layer", "@media", "@supports", "and", "from", "important", "not", "only", "to"],
        ["auto", "block", "flex", "grid", "inherit", "initial", "inline", "none", "relative", "absolute", "fixed", "sticky", "solid", "transparent"],
        null,
        LexicalFeatures.SlashStarBlockComments | LexicalFeatures.SingleQuoteStrings | LexicalFeatures.CaseInsensitiveKeywords);

    public static LanguageGrammar? For(SyntaxLanguage language) => language switch
    {
        SyntaxLanguage.CSharp => CSharp,
        SyntaxLanguage.Rust => Rust,
        SyntaxLanguage.Go => Go,
        SyntaxLanguage.Python => Python,
        SyntaxLanguage.JavaScript => JavaScript,
        SyntaxLanguage.TypeScript => TypeScript,
        SyntaxLanguage.Sql => Sql,
        SyntaxLanguage.Bash => Bash,
        SyntaxLanguage.Css => Css,
        _ => null,
    };
}
