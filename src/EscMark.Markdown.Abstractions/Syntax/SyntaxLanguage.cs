namespace EscMark.Markdown.Abstractions.Syntax;

/// <summary>
/// Programming and markup languages supported by EscMark syntax highlighting.
/// </summary>
public enum SyntaxLanguage : byte
{
    /// <summary>Unstyled plain text.</summary>
    PlainText = 0,

    /// <summary>C# source code.</summary>
    CSharp = 1,

    /// <summary>Rust source code.</summary>
    Rust = 2,

    /// <summary>Go source code.</summary>
    Go = 3,

    /// <summary>Python source code.</summary>
    Python = 4,

    /// <summary>JavaScript source code.</summary>
    JavaScript = 5,

    /// <summary>TypeScript source code.</summary>
    TypeScript = 6,

    /// <summary>JSON documents.</summary>
    Json = 7,

    /// <summary>YAML documents.</summary>
    Yaml = 8,

    /// <summary>TOML documents.</summary>
    Toml = 9,

    /// <summary>SQL queries.</summary>
    Sql = 10,

    /// <summary>POSIX / Bash shell scripts.</summary>
    Bash = 11,

    /// <summary>Markdown source.</summary>
    Markdown = 12,

    /// <summary>HTML markup.</summary>
    Html = 13,

    /// <summary>CSS stylesheets.</summary>
    Css = 14,

    /// <summary>XML documents.</summary>
    Xml = 15,

    /// <summary>Unified diff patches.</summary>
    Diff = 16,
}
